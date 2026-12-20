using System;
using System.IO;
using System.Linq;
using System.Text;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using LabApi.Features.Console;
using Slml.Core.Compilation;
using Slml.Core.Models;
using Slml.Core.Parsing;
using Slml.DisplayKit.Rendering;
using Slml.DisplayKit.Runtime;
using static Slml.Tests.LoopTests;
using static Slml.Tests.Program;

namespace Slml.Tests;

internal static class TransitionTests
{
    public static void Declarations()
    {
        using var markup = Stream("""
            <Canvas>
                <Stylesheet Source="styles.slss" />
                <Component Name="Notice" Source="Notice.slml" />
                <Element Class="last first" Transition.Enter="none"><Text /></Element>
                <Element Class="last" Transition="none" />
                <Notice Transition="background 0.12s ease-out" />
            </Canvas>
            """);
        var blueprint = SlmlCompiler.Compile(markup, "transitions.slml", (_, name) => (name, Stream(name == "Notice.slml"
            ? """<Component><Element Transition="opacity 100ms" /></Component>"""
            : """
              .first { transition: opacity 100ms; }
              .last {
                  transition: all 200ms /* default ease */, border-radius 300ms linear;
                  transition-enter: 0.2s ease-in;
                  transition-exit: 75ms ease-in-out
              }
              """)));
        True(blueprint.HasTransitions);
        var panel = blueprint.Nodes[1];
        Equal(5, panel.Transitions.Count);
        Equal("all", panel.Transitions[0].Property);
        Equal(SlmlEasing.Ease, panel.Transitions[0].Timing.Easing);
        Equal(TimeSpan.FromMilliseconds(300), panel.Transitions[4].Timing.Duration);
        Equal(null, panel.EnterTransition);
        Equal(SlmlEasing.EaseInOut, panel.ExitTransition?.Easing);
        Equal(0, blueprint.Nodes[2].Transitions.Count);
        Equal(null, blueprint.Nodes[2].ExitTransition);
        Equal(0, blueprint.Nodes[3].Transitions.Count);
        Equal("Background.Color", blueprint.Nodes[5].Transitions.Single().Property);
        Equal(TimeSpan.FromMilliseconds(120), blueprint.Nodes[5].Transitions.Single().Timing.Duration);
        Equal(0, panel.Styles.Count);
        True(!Compile("""<Canvas Transition="all 0s" Transition.Enter="none" Transition.Exit="0ms" />""").HasTransitions);

        foreach (var value in new[]
        {
            "", "opacity", "opacity 3", "opacity -1s", "opacity NaNs", "opacity 999999999999999s",
            "display 100ms", "unknown 100ms", "opacity 1s steps", "none, width 1s", "width 1s,", "{Global.Text}",
        })
        {
            var error = Throws<SlmlParseException>(() => Compile($"<Canvas>\n<Element Transition=\"{value}\" />\n</Canvas>"));
            Equal(2, error.Line);
            True(error.Message.Contains("Transition"));
        }

        using var invalid = Stream("""<Canvas><Stylesheet Source="bad.slss" /></Canvas>""");
        var stylesheetError = Throws<SlmlParseException>(() => SlmlCompiler.Compile(invalid, "transitions.slml", (_, name) =>
            (name, Stream(".panel {\n transition-exit: 120ms unsupported;\n}"))));
        Equal("bad.slss", stylesheetError.SourceName);
        Equal(2, stylesheetError.Line);
        True(stylesheetError.Message.Contains("transition-exit"));
    }

    public static void StyleChanges()
    {
        Near(0.31536, TransitionEasing.Evaluate(SlmlEasing.EaseIn, 0.5));
        Near(0.68464, TransitionEasing.Evaluate(SlmlEasing.EaseOut, 0.5));
        Near(0.80240, TransitionEasing.Evaluate(SlmlEasing.Ease, 0.5));
        Near(0.5, TransitionEasing.Evaluate(SlmlEasing.EaseInOut, 0.5));
        Near(0, TransitionEasing.Evaluate(SlmlEasing.EaseInOut, 0));
        Near(1, TransitionEasing.Evaluate(SlmlEasing.EaseInOut, 1));

        var clock = new TestClock();
        using var manager = new ViewInstanceManager(clock.Read);
        var model = new TestModel { Number = "0%", Text = "#00000000", FontSize = null };
        using var view = manager.SpawnGlobal(Compile("""
            <Canvas>
                <Element Id="bar" Size.Width="{Global.Number}" Background.Color="{Global.Text}" Display.Opacity="{Global.FontSize}"
                         Transition="all 200ms linear, width 100ms linear" />
            </Canvas>
            """), model);
        var bar = view.FindElement("bar")!;
        Equal(new SlmlStyle.Length(0, true), bar.Values["Size.Width"]);
        True(!bar.Values.ContainsKey("Display.Opacity"));
        Equal(0, StaticUnityMethods.Subscribers);

        model.Number = "100%";
        model.Text = "#FF0000FF";
        model.FontSize = 0.5f;
        view.Refresh();
        Equal(0.5f, Opacity(bar));
        clock.Tick(50);
        Equal(new SlmlStyle.Length(50, true), bar.Values["Size.Width"]);
        Equal(new SlmlStyle.Color(0x40000040), bar.Values["Background.Color"]);
        clock.Tick(60);
        Equal(new SlmlStyle.Length(50, true), bar.Values["Size.Width"]);

        view.Refresh();
        clock.Tick(100);
        Equal(new SlmlStyle.Length(100, true), bar.Values["Size.Width"]);
        model.Number = "0%";
        view.Refresh();
        clock.Tick(150);
        Equal(new SlmlStyle.Length(50, true), bar.Values["Size.Width"]);
        model.Number = "90%";
        view.Refresh();
        clock.Tick(200);
        Equal(new SlmlStyle.Length(70, true), bar.Values["Size.Width"]);
        Equal(new SlmlStyle.Color(0xFF0000FF), bar.Values["Background.Color"]);

        model.Number = 30;
        model.FontSize = null;
        view.Refresh();
        Equal(new SlmlStyle.Length(30, false), bar.Values["Size.Width"]);
        Equal(0.5f, Opacity(bar));
        True(ReferenceEquals(bar, view.FindElement("bar")));
        Equal(0, StaticUnityMethods.Subscribers);
    }

    public static void ConditionalFades()
    {
        var clock = new TestClock();
        using var manager = new ViewInstanceManager(clock.Read);
        var model = new TestModel { FontSize = 0.8f };
        using var view = manager.SpawnGlobal(Compile("""
            <Canvas Id="root" sl-if="Global.Enabled" Transition.Enter="200ms linear" Transition.Exit="100ms linear">
                <Text Id="notice" sl-if="Global.Other" Display.Opacity="{Global.FontSize}"
                      Transition.Enter="100ms linear" Transition.Exit="100ms linear" />
            </Canvas>
            """), model);
        var root = (DisplayCanvas)view.FindElement("root")!;
        Equal(0f, Opacity(root));
        using var subscription = view.Subscribe();
        clock.Tick(100);
        Near(0.5, Opacity(root));
        clock.Tick(200);
        Equal(1f, Opacity(root));
        model.Other = true;
        model.Notify(nameof(TestModel.Other));
        clock.Tick(250);
        var notice = view.FindElement("notice")!;
        True(root.Destroyed);
        root = (DisplayCanvas)view.FindElement("root")!;
        Equal(1f, Opacity(root));
        Equal(0f, Opacity(notice));
        clock.Tick(300);
        Near(0.4, Opacity(notice));

        model.Other = false;
        view.Refresh();
        True(view.FindElement("notice") is null);
        True(root.Children.Contains(notice));
        clock.Tick(350);
        Near(0.2, Opacity(notice));
        model.Other = true;
        model.FontSize = "invalid";
        Throws<InvalidOperationException>(view.Refresh);
        True(view.FindElement("notice") is null);
        model.FontSize = 0.8f;
        view.Refresh();
        True(ReferenceEquals(notice, view.FindElement("notice")));
        Near(0.2, Opacity(notice));
        clock.Tick(400);
        Near(0.5, Opacity(notice));
        clock.Tick(450);
        Near(0.8, Opacity(notice));

        model.Enabled = false;
        view.Refresh();
        True(view.FindElement("root") is null && !root.Destroyed);
        clock.Tick(500);
        Near(0.5, Opacity(root));
        clock.Tick(550);
        True(root.Destroyed);
        Equal(1, StaticUnityMethods.Subscribers);
        model.Enabled = true;
        view.Refresh();
        Equal(0f, Opacity(view.FindElement("root")!));
        view.Dispose();
        Equal(0, model.Listeners);
        Equal(0, StaticUnityMethods.Subscribers);
        clock.Tick(700);
    }

    public static void ListExitsAndRecovery()
    {
        Logger.Errors.Clear();
        var clock = new TestClock();
        using var manager = new ViewInstanceManager(clock.Read);
        var first = new TestModel { Text = "first", FontSize = 0f };
        var second = new TestModel { Text = "second", FontSize = 0f };
        var third = new TestModel { Text = "third", FontSize = 0f };
        var model = new TestModel { Items = new[] { first, second, second } };
        using var view = manager.SpawnGlobal(Compile("""
            <Canvas Id="root">
                <Text Id="row" sl-for="item in Global.Items" Content="{item.Text}" Text.FontSize="{item.FontSize}"
                      Transition="font-size 200ms linear" Transition.Enter="100ms linear" Transition.Exit="100ms linear" />
            </Canvas>
            """), model);
        clock.Tick(100);
        first.FontSize = 20f;
        view.Refresh();
        clock.Tick(150);
        var rows = view.FindElements("row");
        var root = (DisplayCanvas)view.FindElement("root")!;
        Equal(5f, rows[0].Values["Text.FontSize"]);
        model.Items = new[] { second, first, second, third };
        view.Refresh();
        True(root.Destroyed);
        root = (DisplayCanvas)view.FindElement("root")!;
        rows = view.FindElements("row");
        Equal(1f, Opacity(rows[0]));
        Equal(5f, rows[1].Values["Text.FontSize"]);
        Equal(1f, Opacity(rows[2]));
        Equal(0f, Opacity(rows[3]));
        clock.Tick(200);
        Equal(10f, rows[1].Values["Text.FontSize"]);

        model.Items = new[] { second, third };
        view.Refresh();
        Equal(2, view.FindElements("row").Count);
        True(ReferenceEquals(rows[0], view.FindElements("row")[0]));
        True(!root.Destroyed);
        clock.Tick(250);
        Near(0.5, Opacity(rows[2]));
        model.Items = new[] { third, second };
        view.Refresh();
        DisplayCanvas.FailNextSpawn = true;
        clock.Tick(300);
        True(!root.Destroyed);
        Equal(4, view.FindElements("row").Count);
        Equal(1f, Opacity(rows[2]));
        True(Logger.Errors.Any(message => message.Contains("after an exit transition")));

        view.Refresh();
        clock.Tick(400);
        True(root.Destroyed);
        rows = view.FindElements("row");
        Equal("third", rows[0].Values["Content"]);
        Equal("second", rows[1].Values["Content"]);
        Equal(1f, Opacity(rows[0]));
        Equal(1f, Opacity(rows[1]));

        var fourth = new TestModel { Text = "fourth" };
        model.Items = new[] { second, fourth };
        view.Refresh();
        Equal("second", view.FindElements("row").Single().Values["Content"]);
        clock.Tick(450);
        Near(0.5, Opacity(rows[0]));
        clock.Tick(500);
        var incoming = view.FindElements("row")[1];
        Equal("fourth", incoming.Values["Content"]);
        Equal(0f, Opacity(incoming));
        clock.Tick(600);
        Equal(1f, Opacity(incoming));
    }

    public static void ShorthandTransitions()
    {
        using var markup = Stream("""
            <Canvas>
                <Component Name="Panel" Source="Panel.slml" />
                <Panel Id="panel" Border.TopWidth="2" Transition="border-width 100ms linear, border-right-width 0ms" />
            </Canvas>
            """);
        var blueprint = SlmlCompiler.Compile(markup, "transitions.slml", (_, name) =>
            (name, Stream("""<Component><Element Border.Width="{Global.FontSize}" /></Component>""")));
        var model = new TestModel { FontSize = 4f };
        var clock = new TestClock();
        using var manager = new ViewInstanceManager(clock.Read);
        using var view = manager.SpawnGlobal(blueprint, model);
        var panel = view.FindElement("panel")!;
        model.FontSize = 8f;
        view.Refresh();
        clock.Tick(50);
        Equal(2f, panel.Values["Border.TopWidth"]);
        Equal(8f, panel.Values["Border.RightWidth"]);
        Equal(6f, panel.Values["Border.BottomWidth"]);
        Equal(6f, panel.Values["Border.LeftWidth"]);
        clock.Tick(100);
        Equal(8f, panel.Values["Border.BottomWidth"]);
    }

    public static void RecipientAndAcknowledgment()
    {
        var clock = new TestClock();
        using var manager = new ViewInstanceManager(clock.Read);
        var blueprint = Compile("""
            <Canvas Id="root" Transition.Enter="100ms linear" Transition.Exit="100ms linear" sl-if="Local.Enabled" />
            """);
        var first = new TestModel();
        using var firstView = manager.SpawnFor(blueprint, MakePlayer(1, 42), localContext: first);
        using var secondView = manager.SpawnFor(blueprint, MakePlayer(2, 43), localContext: new TestModel());
        var firstCanvas = (DisplayCanvas)firstView.FindElement("root")!;
        var secondCanvas = (DisplayCanvas)secondView.FindElement("root")!;
        clock.Tick(50);
        clock.Tick(100);
        Equal(1f, Opacity(firstCanvas));
        Equal(1, firstCanvas.ConstructionListeners);
        Equal(0, StaticUnityMethods.Subscribers);
        var writes = firstCanvas.StyleWrites;
        firstCanvas.AcknowledgeConstruction(42);
        Equal(writes + 1, firstCanvas.StyleWrites);
        Equal(1f, Opacity(firstCanvas));
        Equal(0, firstCanvas.ConstructionListeners);
        Equal(1, secondCanvas.ConstructionListeners);

        first.Enabled = false;
        firstView.Refresh();
        clock.Tick(150);
        Near(0.5, Opacity(firstCanvas));
        Equal(1f, Opacity(secondCanvas));
        Equal(42, firstCanvas.Recipient);
        Equal(43, secondCanvas.Recipient);
        manager.DestroyFor(1);
        True(firstCanvas.Destroyed && !secondCanvas.Destroyed);
        Equal(0, StaticUnityMethods.Subscribers);
        secondView.Dispose();
        Equal(0, secondCanvas.ConstructionListeners);
    }

    private static MemoryStream Stream(string value) => new(Encoding.UTF8.GetBytes(value));

    private static float Opacity(IDisplayElement element) => (float)element.Values["Display.Opacity"]!;

    private static void Near(double expected, double actual) =>
        True(Math.Abs(expected - actual) < 0.0001, $"Expected approximately {expected}, got {actual}.");

    internal sealed class TestClock
    {
        private TimeSpan _now;

        public TimeSpan Read() => _now;

        public void Tick(int milliseconds)
        {
            _now = TimeSpan.FromMilliseconds(milliseconds);
            StaticUnityMethods.Tick();
        }
    }
}
