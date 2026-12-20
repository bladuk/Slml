using System;
using System.Collections.Generic;
using System.Globalization;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using Slml.Components;
using Slml.DisplayKit.Runtime;
using Slml.Examples.TestLab.Models;

namespace Slml.Examples.TestLab.Features;

// LabAPI commands and events use this session on the game thread.
internal sealed class TestSession(TestTemplates templates) : IDisposable
{
    private const string PersonalHelp =
        "slmltest open [embedded|absent|disk], close, status, capture, step, stage <0|1|2>, root, notice, layout, "
        + "width <wide|narrow|pixels|hold>, progress <number>, list <add|remove|move|replace|edit|clear|swap|old>, "
        + "observe <on|off>, refresh, fault <getter|prop|clear>, toast [position [position]]";
    private const string GlobalHelp =
        "slmltestglobal show, hide, status, count, root, notice, refresh, reset, toast [position [position]]";

    private readonly ViewInstanceManager _views = new();
    private readonly ToastManager _toasts = new();
    private readonly Dictionary<uint, PersonalHud> _personal = new();
    private GlobalHudModel _globalModel = new();
    private SlmlView? _global;

    public void Start()
    {
        PlayerEvents.Left += OnPlayerLeft;
        ServerEvents.RoundRestarted += Reset;
    }

    public (bool Success, string Message) ExecutePersonal(Player player, ArraySegment<string> args)
    {
        var command = Argument(args, 0) ?? "help";
        var value = Argument(args, 1);
        if (command == "toast")
            return QueueToasts(player, args);
        if (command == "help")
            return (true, PersonalHelp);
        if (command == "open" && args.Count <= 2 && value is (null or "embedded" or "absent" or "disk"))
        {
            Open(player, value);
            return (true, $"Opened {value ?? "embedded"} personal HUD with observation enabled.");
        }

        if (!_personal.TryGetValue(player.NetworkId, out var hud))
            return (false, "Use slmltest open first. " + PersonalHelp);

        var model = hud.Model;
        switch (command)
        {
            case "close" when args.Count == 1:
                _personal.Remove(player.NetworkId);
                hud.Dispose();
                return (true, "Closed the personal HUD.");
            case "status" when args.Count == 1:
                return (true, hud.Status(_views));
            case "capture" when args.Count == 1:
                return hud.Capture() ? (true, "Captured the counter element.") : (false, "Counter is absent.");
            case "step" when args.Count == 1:
                model.Advance();
                return (true, $"Local counter is {model.Counter}.");
            case "stage" when args.Count == 2 && value is "0" or "1" or "2":
                model.Stage = value[0] - '0';
                return (true, $"Stage is {model.Stage}.");
            case "root" when args.Count == 1:
                model.Visible = !model.Visible;
                return (true, $"Personal canvas requested visible={model.Visible}.");
            case "notice" when args.Count == 1:
                model.ShowNotice = !model.ShowNotice;
                return (true, $"Inline toast requested visible={model.ShowNotice}.");
            case "layout" when args.Count == 1:
                model.ToggleLayout();
                return (true, $"Layout probe uses Display.Display={model.Layout}.");
            case "width" when args.Count == 2:
                return ChangeWidth(model, value);
            case "progress" when args.Count == 2 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var progress)
                && progress is >= -1000 and <= 1000:
                model.SetProgress(progress);
                return (true, FormattableString.Invariant($"Progress is {progress} on the range 10 to 110."));
            case "list" when args.Count == 2 && value is "add" or "remove" or "move" or "replace" or "edit" or "clear" or "swap" or "old":
                return (true, model.ChangeRows(value));
            case "observe" when args.Count == 2 && value is "on" or "off":
                hud.Observe(value == "on");
                return (true, $"Observation {value}.");
            case "refresh" when args.Count == 1:
                hud.View.Refresh();
                return (true, "Refreshed the personal HUD.");
            case "fault" when args.Count == 2 && value is "getter" or "prop" or "clear":
                model.SetFault(getter: value == "getter", prop: value == "prop");
                return (true, $"Set diagnostic mode to {value}.");
            default:
                return (false, PersonalHelp);
        }
    }

    public (bool Success, string Message) ExecuteGlobal(ArraySegment<string> args)
    {
        var command = Argument(args, 0) ?? "help";
        if (command == "toast")
            return QueueToasts(null, args);
        if (args.Count > 1)
            return (false, GlobalHelp);

        switch (command)
        {
            case "help":
                return (true, GlobalHelp);
            case "show":
                ShowGlobal();
                return (true, "Opened or restored the shared HUD.");
            case "hide":
                var previous = _global;
                _global = null;
                previous?.Dispose();
                return (true, "Closed the shared HUD.");
            case "status":
                return (true, $"Shared view exists={_global is not null}, "
                    + $"canvas mounted={_global?.FindElement("GlobalCounter") is not null}, personal views={_personal.Count}.");
            case "count":
                _globalModel.Counter++;
                return (true, $"Shared counter is {_globalModel.Counter}.");
            case "root" when _global is not null:
                _globalModel.Visible = !_globalModel.Visible;
                return (true, $"Shared canvas requested visible={_globalModel.Visible}.");
            case "notice" when _global is not null:
                _globalModel.ShowNotice = !_globalModel.ShowNotice;
                return (true, $"Shared notice requested visible={_globalModel.ShowNotice}.");
            case "refresh" when _global is not null:
                _global.Refresh();
                return (true, "Refreshed the shared HUD.");
            case "reset":
                Reset();
                return (true, "Cleared all test views, toast queues and model state.");
            default:
                return (false, GlobalHelp);
        }
    }

    public void Dispose()
    {
        ServerEvents.RoundRestarted -= Reset;
        PlayerEvents.Left -= OnPlayerLeft;
        _personal.Clear();
        _global = null;
        try
        {
            _toasts.Dispose();
        }
        finally
        {
            _views.Dispose();
        }
    }

    private void Open(Player player, string? mode)
    {
        var template = mode == "disk" ? templates.LoadDisk() : templates.Personal;
        var model = new PersonalHudModel { Visible = mode != "absent" };
        var view = _views.SpawnFor(template.Blueprint, player, _globalModel, model);
        PersonalHud hud;
        try
        {
            hud = new PersonalHud(model, view);
        }
        catch
        {
            view.Dispose();
            throw;
        }

        _personal.TryGetValue(player.NetworkId, out var previous);
        _personal[player.NetworkId] = hud;
        previous?.Dispose();
    }

    private void ShowGlobal()
    {
        _globalModel.Visible = true;
        if (_global is not null)
            return;

        var view = _views.SpawnGlobal(templates.Global.Blueprint, _globalModel);
        try
        {
            view.Subscribe();
            _global = view;
        }
        catch
        {
            view.Dispose();
            throw;
        }
    }

    private void Reset()
    {
        _personal.Clear();
        _global = null;
        _globalModel = new GlobalHudModel();
        try
        {
            _toasts.Clear();
        }
        finally
        {
            _views.Clear();
        }
    }

    private void OnPlayerLeft(PlayerLeftEventArgs args)
    {
        var networkId = args.Player.NetworkId;
        _personal.Remove(networkId);
        try
        {
            _toasts.DestroyFor(networkId);
        }
        finally
        {
            _views.DestroyFor(networkId);
        }
    }

    private (bool Success, string Message) QueueToasts(Player? player, ArraySegment<string> args)
    {
        var first = player is null ? ToastPosition.TopCenter : ToastPosition.BottomRight;
        var second = first;
        if (args.Count > 3 || (args.Count >= 2 && !TryReadPosition(Argument(args, 1), out first))
            || (args.Count == 3 && !TryReadPosition(Argument(args, 2), out second)))
            return (false, "Toast positions: " + string.Join(", ", Enum.GetNames(typeof(ToastPosition))) + ".");

        // A single position queues both messages there. With no arguments use the API defaults.
        if (args.Count == 2)
            second = first;

        if (player is null)
        {
            if (args.Count == 1)
                _toasts.ShowGlobal("First shared toast.", "SLML global");
            else
                _toasts.ShowGlobal("First shared toast.", "SLML global", position: first);

            _toasts.ShowGlobal("Second shared toast.", "SLML global", AlertTone.Warning, position: second);
        }
        else
        {
            if (args.Count == 1)
                _toasts.ShowFor(player, "First personal toast.", "SLML personal");
            else
                _toasts.ShowFor(player, "First personal toast.", "SLML personal", position: first);

            _toasts.ShowFor(player, "Second personal toast.", "SLML personal", AlertTone.Success, position: second);
        }

        return (true, $"Submitted toasts at {first} and {second}.");
    }

    private static (bool Success, string Message) ChangeWidth(PersonalHudModel model, string? value)
    {
        switch (value)
        {
            case "wide":
                model.SetSwatch("90%", "#F879ACFF");
                break;
            case "narrow":
                model.SetSwatch("28%", "#68D5FFFF");
                break;
            case "pixels":
                model.SetSwatch("120px", "#61E3A0D0");
                break;
            case "hold":
                model.SetSwatch(null, model.Color);
                break;
            default:
                return (false, "Use width wide, narrow, pixels or hold.");
        }

        return (true, $"Swatch width binding is {model.Width ?? "null"}.");
    }

    private static bool TryReadPosition(string? name, out ToastPosition position) =>
        Enum.TryParse(name, ignoreCase: true, out position)
        && string.Equals(name, position.ToString(), StringComparison.OrdinalIgnoreCase);

    private static string? Argument(ArraySegment<string> args, int index) =>
        index < args.Count ? args.Array?[args.Offset + index].ToLowerInvariant() : null;
}
