using System;
using System.Linq;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using Slml.Components;
using Slml.Core.Models;
using Slml.DisplayKit.Runtime;
using static Slml.Tests.LoopTests;
using static Slml.Tests.Program;

namespace Slml.Tests;

internal static class ToastTests
{
    public static void StockToast()
    {
        var blueprint = Compile("""
            <Canvas>
                <Component Name="Toast" Source="assembly:Slml.Components:Controls/Toast.slml" />
                <Toast Id="toast" Title="Reward" Message="You received XP." Tone="Success" />
            </Canvas>
            """);
        var root = blueprint.Nodes.Single(node => node.Id == "toast");
        Equal(SlmlEasing.EaseOut, root.EnterTransition?.Easing);
        Equal(SlmlEasing.EaseIn, root.ExitTransition?.Easing);

        using var views = new ViewInstanceManager();
        using var view = views.SpawnGlobal(blueprint);
        var toast = view.FindElement("toast") ?? throw new InvalidOperationException("Toast was absent.");
        Equal(0f, toast.Values["Display.Opacity"]);
        var alert = toast.Children.Single();
        Equal(new SlmlStyle.Color(0x4ADE80FF), alert.Children[0].Values["Background.Color"]);
        Equal("Reward", alert.Children[1].Children[0].Values["Content"]);
        Equal("You received XP.", alert.Children[1].Children[1].Values["Content"]);
    }

    public static void ToastQueues()
    {
        var clock = new TransitionTests.TestClock();
        using var toasts = new ToastManager(clock.Read);
        var player = MakePlayer(1, 42);
        var other = MakePlayer(2, 43);
        toasts.ShowGlobal("Round starting", "Server");
        toasts.ShowGlobal("Second global", duration: TimeSpan.FromMilliseconds(300), position: ToastPosition.CenterLeft);
        toasts.ShowFor(player, "Personal reward", tone: AlertTone.Success, duration: TimeSpan.FromSeconds(8));
        toasts.ShowFor(player, "Queued reward");
        toasts.ShowFor(other, "Other recipient", duration: TimeSpan.FromSeconds(8));
        Equal(3, DisplayCanvas.Live.Count);

        var global = DisplayCanvas.Live.Single(canvas => canvas.IsGloballySpawned);
        var personal = DisplayCanvas.Live.Single(canvas => canvas.Recipient == 42);
        var otherCanvas = DisplayCanvas.Live.Single(canvas => canvas.Recipient == 43);
        Equal("Center", global.Values["Align.AlignItems"]);
        Equal("FlexStart", global.Values["Align.JustifyContent"]);
        Equal("FlexEnd", personal.Values["Align.AlignItems"]);
        Equal("FlexEnd", personal.Values["Align.JustifyContent"]);
        Equal("Round starting", Message(global));
        Equal("Personal reward", Message(personal));
        Equal("Other recipient", Message(otherCanvas));
        Equal(0f, Opacity(global));

        clock.Tick(90);
        True(Opacity(global) is > 0.5f and < 1f);
        clock.Tick(180);
        Equal(1f, Opacity(global));
        clock.Tick(2999);
        Equal(1f, Opacity(global));
        clock.Tick(3000);
        clock.Tick(3075);
        True(Opacity(global) is > 0f and < 1f);
        Equal("Round starting", Message(global));
        clock.Tick(3150);
        True(global.Destroyed);
        clock.Tick(3200);
        var next = DisplayCanvas.Live.Single(canvas => canvas.IsGloballySpawned);
        Equal("Second global", Message(next));
        Equal("FlexStart", next.Values["Align.AlignItems"]);
        Equal("Center", next.Values["Align.JustifyContent"]);
        Equal(0f, Opacity(next));
        Equal("Personal reward", Message(personal));

        clock.Tick(3380);
        clock.Tick(3500);
        clock.Tick(3650);
        clock.Tick(3700);
        True(next.Destroyed);
        Equal(2, DisplayCanvas.Live.Count);
        toasts.DestroyFor(player.NetworkId);
        True(personal.Destroyed && !otherCanvas.Destroyed);
        Equal(0, personal.ConstructionListeners);
        toasts.Clear();
        True(otherCanvas.Destroyed);
        Equal(0, otherCanvas.ConstructionListeners);
        Equal(0, StaticUnityMethods.Subscribers);

        toasts.ShowFor(player, "New round");
        Equal("New round", Message(DisplayCanvas.Live.Single()));
        toasts.Dispose();
        Equal(0, DisplayCanvas.Live.Count);
        Throws<ObjectDisposedException>(() => toasts.ShowGlobal("Closed"));
    }

    public static void ToastPositions()
    {
        using var toasts = new ToastManager(() => TimeSpan.Zero);
        var player = MakePlayer(1, 42);
        foreach (var (position, horizontal, vertical) in new[]
        {
            (ToastPosition.TopLeft, "FlexStart", "FlexStart"),
            (ToastPosition.TopCenter, "Center", "FlexStart"),
            (ToastPosition.TopRight, "FlexEnd", "FlexStart"),
            (ToastPosition.CenterLeft, "FlexStart", "Center"),
            (ToastPosition.Center, "Center", "Center"),
            (ToastPosition.CenterRight, "FlexEnd", "Center"),
            (ToastPosition.BottomLeft, "FlexStart", "FlexEnd"),
            (ToastPosition.BottomCenter, "Center", "FlexEnd"),
            (ToastPosition.BottomRight, "FlexEnd", "FlexEnd"),
        })
        {
            toasts.ShowGlobal("Global", position: position);
            toasts.ShowFor(player, "Personal", position: position);
            var global = DisplayCanvas.Live.Single(canvas => canvas.IsGloballySpawned);
            var personal = DisplayCanvas.Live.Single(canvas => canvas.Recipient == 42);
            Equal(horizontal, global.Values["Align.AlignItems"]);
            Equal(vertical, global.Values["Align.JustifyContent"]);
            Equal(horizontal, personal.Values["Align.AlignItems"]);
            Equal(vertical, personal.Values["Align.JustifyContent"]);
            toasts.Clear();
        }
    }

    public static void ToastValidationAndRecovery()
    {
        using var toasts = new ToastManager(() => TimeSpan.Zero);
        var disconnected = MakePlayer(1, 42);
        disconnected.IsDestroyed = true;
        Throws<ArgumentException>(() => toasts.ShowFor(disconnected, "Invalid recipient"));
        Throws<ArgumentException>(() => toasts.ShowGlobal(" "));
        Throws<ArgumentOutOfRangeException>(() => toasts.ShowGlobal("Invalid tone", tone: (AlertTone)42));
        Throws<ArgumentOutOfRangeException>(() => toasts.ShowGlobal("Invalid duration", duration: TimeSpan.Zero));
        Throws<ArgumentOutOfRangeException>(() => toasts.ShowGlobal("Invalid position", position: (ToastPosition)100));
        Equal(0, DisplayCanvas.Live.Count);
        Equal(0, StaticUnityMethods.Subscribers);

        DisplayCanvas.FailNextSpawn = true;
        Throws<InvalidOperationException>(() => toasts.ShowGlobal("Simulated failure"));
        Equal(0, DisplayCanvas.Live.Count);
        Equal(0, StaticUnityMethods.Subscribers);
        toasts.ShowGlobal("Recovered", null, AlertTone.Info, null);
        Equal("Recovered", Message(DisplayCanvas.Live.Single()));
        for (var index = 0; index < 16; index++)
            toasts.ShowGlobal("Waiting");

        Throws<InvalidOperationException>(() => toasts.ShowGlobal("Queue is full"));
        Equal("Recovered", Message(DisplayCanvas.Live.Single()));

        toasts.ShowFor(MakePlayer(2, 43), "First connection", null, AlertTone.Info, null);
        toasts.ShowFor(MakePlayer(2, 43), "Old queued toast");
        var previous = DisplayCanvas.Live.Single(canvas => canvas.Recipient == 43);
        toasts.ShowFor(MakePlayer(2, 44), "Replacement connection");
        True(previous.Destroyed);
        Equal("Replacement connection", Message(DisplayCanvas.Live.Single(canvas => canvas.Recipient == 44)));
    }

    private static IDisplayElement Toast(DisplayCanvas canvas) => canvas.Children.Single();

    private static object? Message(DisplayCanvas canvas) =>
        Toast(canvas).Children.Single().Children[1].Children.Last().Values["Content"];

    private static float Opacity(DisplayCanvas canvas) => (float)Toast(canvas).Values["Display.Opacity"]!;
}
