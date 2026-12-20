using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using Slml.Components;
using Slml.Core.Compilation;
using Slml.DisplayKit.Runtime.Models;

namespace Slml.DisplayKit.Runtime;

/// <summary>
/// Owns stock toast queues and their canvases. Call its methods on the game thread.
/// </summary>
public sealed class ToastManager : IDisposable
{
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(3);
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly Lazy<SlmlBlueprint> Blueprint = new(() =>
        SlmlCompiler.CompileResource(typeof(AlertTone).Assembly, "Controls/ToastHost.slml"));

    private readonly Dictionary<(bool Personal, uint NetworkId), ToastLane> _lanes = new();
    private readonly ViewInstanceManager _views;
    private readonly Func<TimeSpan> _getTime;
    private bool _disposed;

    public ToastManager() : this(() => Clock.Elapsed)
    {
    }

    internal ToastManager(Func<TimeSpan> getTime)
    {
        _getTime = getTime;
        _views = new ViewInstanceManager(getTime);
    }

    /// <summary>
    /// Shows a toast to all players, or queues it behind the current global toast.
    /// </summary>
    /// <param name="duration">Time from mounting until the exit fade starts. Defaults to three seconds.</param>
    /// <param name="position">Screen position. Defaults to top center.</param>
    /// <exception cref="InvalidOperationException">The global queue already has 16 waiting toasts.</exception>
    public void ShowGlobal(string message, string? title = null, AlertTone tone = AlertTone.Info, TimeSpan? duration = null,
        ToastPosition position = ToastPosition.TopCenter) =>
        Show(player: null, message, title, tone, duration, position);

    /// <summary>Shows or queues a global toast at the default position.</summary>
    public void ShowGlobal(string message, string? title, AlertTone tone, TimeSpan? duration) =>
        ShowGlobal(message, title, tone, duration, ToastPosition.TopCenter);

    /// <summary>
    /// Shows a toast to a connected player, or queues it behind their current personal toast.
    /// </summary>
    /// <param name="duration">Time from mounting until the exit fade starts. Defaults to three seconds.</param>
    /// <param name="position">Screen position. Defaults to bottom right.</param>
    /// <exception cref="InvalidOperationException">The player's queue already has 16 waiting toasts.</exception>
    public void ShowFor(Player player, string message, string? title = null, AlertTone tone = AlertTone.Info, TimeSpan? duration = null,
        ToastPosition position = ToastPosition.BottomRight) =>
        Show(player ?? throw new ArgumentNullException(nameof(player)), message, title, tone, duration, position);

    /// <summary>
    /// Shows or queues a personal toast at the default position.
    /// </summary>
    public void ShowFor(Player player, string message, string? title, AlertTone tone, TimeSpan? duration) =>
        ShowFor(player, message, title, tone, duration, ToastPosition.BottomRight);

    /// <summary>
    /// Removes a departed player's personal toast and pending messages.
    /// </summary>
    public void DestroyFor(uint playerNetworkId) => Remove((true, playerNetworkId));

    /// <summary>
    /// Removes all toasts and pending messages while keeping the manager available.
    /// </summary>
    public void Clear()
    {
        StaticUnityMethods.OnUpdate -= OnUpdate;
        _lanes.Clear();
        _views.Clear();
    }

    /// <summary>
    /// Removes all toasts and closes the manager.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        StaticUnityMethods.OnUpdate -= OnUpdate;
        _lanes.Clear();
        _views.Dispose();
    }

    private void Show(Player? player, string message, string? title, AlertTone tone, TimeSpan? duration, ToastPosition position)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ToastManager));

        if (message is null)
            throw new ArgumentNullException(nameof(message));
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("A toast needs a message.", nameof(message));
        if (!Enum.IsDefined(typeof(AlertTone), tone))
            throw new ArgumentOutOfRangeException(nameof(tone));

        var displayDuration = duration ?? DefaultDuration;
        if (displayDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), "A toast duration must be positive.");

        var (alignment, justification) = position switch
        {
            ToastPosition.TopLeft => ("FlexStart", "FlexStart"),
            ToastPosition.TopCenter => ("Center", "FlexStart"),
            ToastPosition.TopRight => ("FlexEnd", "FlexStart"),
            ToastPosition.CenterLeft => ("FlexStart", "Center"),
            ToastPosition.Center => ("Center", "Center"),
            ToastPosition.CenterRight => ("FlexEnd", "Center"),
            ToastPosition.BottomLeft => ("FlexStart", "FlexEnd"),
            ToastPosition.BottomCenter => ("Center", "FlexEnd"),
            ToastPosition.BottomRight => ("FlexEnd", "FlexEnd"),
            _ => throw new ArgumentOutOfRangeException(nameof(position)),
        };

        var connection = player?.ConnectionToClient;
        if (player is not null && (player.IsDestroyed || connection is null))
            throw new ArgumentException("The toast recipient must be a connected player.", nameof(player));

        var key = (Personal: player is not null, NetworkId: player?.NetworkId ?? 0);
        var notification = new ToastNotification(message, title, tone, displayDuration, alignment, justification);
        if (_lanes.TryGetValue(key, out var existing))
        {
            if (existing.ConnectionId == connection?.connectionId)
            {
                existing.Enqueue(notification);
                return;
            }

            Remove(key);
        }

        var model = new ToastModel(notification);
        var blueprint = Blueprint.Value;
        var view = player is null ? _views.SpawnGlobal(blueprint, model) : _views.SpawnFor(blueprint, player, model);
        _lanes.Add(key, new ToastLane(view, model, connection?.connectionId, _getTime()));
        if (_lanes.Count == 1)
            StaticUnityMethods.OnUpdate += OnUpdate;
    }

    private void OnUpdate()
    {
        var now = _getTime();
        foreach (var entry in _lanes.ToArray())
        {
            try
            {
                if (entry.Value.Advance(now))
                    continue;
            }
            catch (Exception error)
            {
                Logger.Error($"SLML could not update a toast. {error}");
            }

            try
            {
                Remove(entry.Key);
            }
            catch (Exception error)
            {
                Logger.Error($"SLML could not remove a toast. {error}");
            }
        }
    }

    private void Remove((bool Personal, uint NetworkId) key)
    {
        if (!_lanes.TryGetValue(key, out var lane))
            return;

        _lanes.Remove(key);
        if (_lanes.Count == 0)
            StaticUnityMethods.OnUpdate -= OnUpdate;

        lane.View.Dispose();
    }
}
