using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using DisplayKit.Elements;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using Slml.Core.Binding;
using Slml.Core.Compilation;
using Slml.Core.Parsing;
using Slml.DisplayKit.Runtime;

namespace Slml.Tests;

internal static class Program
{
    private static int _assertions;

    private static int Main()
    {
        var tests = new Action[]
        {
            StockComponentTests.LazyAssemblyLoading,
            Expressions, InvalidExpressions, Chains, AttributeValues, CompilerDiagnostics, Rendering, RootLifecycle,
            Subscriptions, NotificationTiming, FailureRecovery, FailedReplacement, PlayerContexts, UnconditionalRegression, ReentrantDisposal,
            LoopTests.DirectiveDiagnostics, LoopTests.MarkupAndLookup, LoopTests.NestedScopesAndConditions,
            LoopTests.InterpolatedContent, LoopTests.CollectionUpdates, LoopTests.InstanceIdentity,
            LoopTests.ListFailureRecovery, LoopTests.DisposalAndRecipients,
            ComponentTests.ResourceLoading, ComponentTests.Diagnostics, ComponentTests.SlotsStylesAndIds,
            ComponentTests.StrictTypesAndRefresh, ComponentTests.ConditionalMetadata,
            StockComponentTests.ThirdPartyTypeAliases, StockComponentTests.StockLibraryLoading, StockComponentTests.ProgressRanges,
            TransitionTests.Declarations, TransitionTests.StyleChanges, TransitionTests.ConditionalFades,
            TransitionTests.ListExitsAndRecovery, TransitionTests.ShorthandTransitions, TransitionTests.RecipientAndAcknowledgment,
            ToastTests.StockToast, ToastTests.ToastQueues, ToastTests.ToastPositions, ToastTests.ToastValidationAndRecovery,
        };
        foreach (var test in tests)
        {
            try
            {
                test();
                Equal(0, DisplayCanvas.Live.Count);
                Equal(0, StaticUnityMethods.Subscribers);
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"FAIL {test.Method.Name}: {error}");
                return 1;
            }
        }

        Console.WriteLine($"Passed {tests.Length} groups, {_assertions} assertions (simulated host).");
        return 0;
    }

    internal static SlmlBlueprint Compile(string markup)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(markup));
        return SlmlCompiler.Compile(stream, "test.slml");
    }

    private static SlmlBlueprint Condition(string expression) => Compile($"<Canvas sl-if=\"{SecurityElement.Escape(expression)}\" />");

    private static bool Evaluate(string expression, TestModel? model = null) =>
        Condition(expression).EvaluateConditions(new BindingContext(model ?? new TestModel()))[0];

    private static void Expressions()
    {
        foreach (var expression in new[]
        {
            "true", "!false", "true || false && false", "(true || false) && true", "!!true",
            "Global.Enabled", "global.Enabled", "{Binding Global.Enabled}", "{{global.Enabled}}",
            "Global.Number >= 10 && Global.Number < 11", "Global.Number == 10.0", "-1 < +2", "1e2 == 100",
            "Global.Text == 'hello'", "'Hello' != 'hello'", "'a\\n' == \"a\\n\"", "'it\\'s' == \"it's\"",
            "Global.Day == 'Monday'", "'Monday' == Global.Day", "Global.Day == Global.SameDay",
            "Global.Child == null", "Global.Child.Text == null", "Global.Enabled == true",
            "Global.Child == null || Global.Child.Broken == 'x'", "false && Global.Broken == 'x' || true",
        })
            True(Evaluate(expression), expression);

        True(!Evaluate("Global.Child != null && Global.Child.Broken == 'x'"));
        True(!Evaluate("Global.Day == 'monday'"));
        True(!Evaluate("false || false && true"));

        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            True(Evaluate("1.5 < 2"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        foreach (var number in new object[] { (byte)10, (sbyte)10, (short)10, (ushort)10, 10, 10u, 10L, 10UL, 10f, 10d, 10m })
            True(Evaluate("Global.Number == 10", new TestModel { Number = number }));

        var model = new TestModel { Child = new TestModel() };
        var reads = new List<string>();
        Condition("Global.Enabled && Global.Child.Enabled").EvaluateConditions(new BindingContext(model), (_, name) => reads.Add(name));
        Equal("Enabled,Child,Enabled", string.Join(",", reads));
        reads.Clear();
        model.Enabled = false;
        Condition("Global.Enabled && Global.Child.Enabled").EvaluateConditions(new BindingContext(model), (_, name) => reads.Add(name));
        Equal("Enabled", string.Join(",", reads));
    }

    private static void InvalidExpressions()
    {
        foreach (var expression in new[]
        {
            "", " ", "{{}}", "{Binding }", "Global", "Enabled", "Global..Enabled", "Global.Enabled()",
            "Global.Text[0]", "Global.Number + 1 > 0", "Global.Number:F0", "true & false", "true | false",
            "true &&", "(true", "true)", "'unterminated", "'bad\\q'", "true false", "1e", "{true}",
            new string('!', 129) + "true", string.Join(" || ", Enumerable.Repeat("false", 258)),
        })
            Throws<SlmlParseException>(() => Condition(expression));

        foreach (var expression in new[]
        {
            "1", "null", "'true'", "!1", "true && 1", "Global.Missing", "Global.enabled", "Global.Broken == 'x'",
            "'a' < 'b'", "true == 1", "Global.Day == Global.Color", "Global.Child.Enabled",
        })
        {
            var error = Throws<InvalidOperationException>(() => Evaluate(expression));
            True(error.Message.Contains("test.slml, line 1"));
            True(error.Message.Contains("sl-if"));
        }

        foreach (var number in new object[] { double.NaN, double.PositiveInfinity, double.MaxValue })
            Throws<InvalidOperationException>(() => Evaluate("Global.Number > 0", new TestModel { Number = number }));
    }

    private static void Chains()
    {
        var blueprint = Compile("""
            <Canvas>
                <Element sl-if="Global.Enabled"><Text sl-if="Global.Other" /></Element>
                <!-- adjacency survives whitespace and comments -->
                <Text sl-if-else="Global.Other" />
                <Text sl-else="" />
                <Text />
                <Element sl-if="false"><Text sl-if="Global.Broken" /></Element>
            </Canvas>
            """);
        var model = new TestModel();
        Equal("11000100", Mask(blueprint, model));
        model.Enabled = false;
        Equal("10001100", Mask(blueprint, model));
        model.Other = true;
        Equal("10010100", Mask(blueprint, model));
        model.Enabled = true;
        Equal("11100100", Mask(blueprint, model));
        Equal(1, blueprint.Nodes[3].Condition?.ChainStartIndex);
        True(blueprint.HasConditions);
        True(blueprint.FirstPlayerCondition is null);
        True(Condition("false && Player.IsAlive").FirstPlayerCondition is not null);
        True(Condition("false && local.Enabled").FirstPlayerCondition is not null);
    }

    private static string Mask(SlmlBlueprint blueprint, TestModel model) =>
        string.Concat(blueprint.EvaluateConditions(new BindingContext(model)).Select(active => active ? "1" : "0"));

    private static void AttributeValues()
    {
        var blueprint = Compile("""
            <?xml version="1.0"?>
            <?test <Text Content='a & b'/> ?>
            <Canvas>
                <!-- <Text Content='a & b'/> -->
                <Text sl-if="Global.Enabled && Global.Number <= 10" Content='R&D > 1 < 3 &amp; &#x26; &quot;ok&quot; &amp;lt;' />
                <Text sl-if-else='Global.Number < 20 &amp;&amp; Global.Text == "a && b"' />
                <Text sl-else=""><![CDATA[Literal <Text Content='a & b'/>]]></Text>
            </Canvas>
            """);
        Equal("1100", Mask(blueprint, new TestModel()));
        Equal("1010", Mask(blueprint, new TestModel { Enabled = false, Text = "a && b" }));
        Equal("1001", Mask(blueprint, new TestModel { Number = 20 }));
        Equal("R&D > 1 < 3 & & \"ok\" &lt;", blueprint.Nodes[1].Styles.Single().Literal);
        Equal("Literal <Text Content='a & b'/>", blueprint.Nodes[3].Styles.Single().Literal);

        using var canvas = new MemoryStream(Encoding.UTF8.GetBytes("""<Canvas><Component Name="Label" Source="label" /><Label /></Canvas>"""));
        const string component = """<Component><Text sl-if="true&&1<2" Content="a & b" /></Component>""";
        var composed = SlmlCompiler.Compile(canvas, "canvas.slml", (_, reference) =>
            (reference, new MemoryStream(Encoding.UTF8.GetBytes(component))));
        Equal("111", Mask(composed, new TestModel()));
        True(canvas.CanRead);

        foreach (var encoding in new[] { Encoding.Unicode, Encoding.GetEncoding("iso-8859-1") })
        {
            using var stream = new MemoryStream(encoding.GetBytes(
                $"""<?xml version="1.0" encoding="{encoding.WebName}"?><Canvas><Text Content="café & thé" /></Canvas>"""));
            var encoded = SlmlCompiler.Compile(stream);
            Equal("café & thé", encoded.Nodes[1].Styles.Single().Literal);
        }

        const string invalidAttribute = """    <Text Content='a && b < c' Unsupported='x' />""";
        var error = Throws<SlmlParseException>(() => Compile("<Canvas>\r\n" + invalidAttribute + "\r\n</Canvas>"));
        Equal(2, error.Line);
        Equal(invalidAttribute.IndexOf("Unsupported", StringComparison.Ordinal) + 1, error.Column);

        const string invalidEntity = """<Canvas><Text Content="a && b < c &unknown;" /></Canvas>""";
        error = Throws<SlmlParseException>(() => Compile(invalidEntity));
        Equal(1, error.Line);
        Equal(invalidEntity.IndexOf("unknown", StringComparison.Ordinal) + 1, error.Column);

        foreach (var invalidMarkup in new[]
        {
            """<Canvas><Text Content="a & b"/><Text>R&D</Text></Canvas>""",
            """<Canvas><Text Content="a && b &#xG;"/></Canvas>""",
            """<?xml version="1.0" encoding="unsupported"?><Canvas><Text Content="a & b"/></Canvas>""",
            """<!DOCTYPE Canvas [<!ENTITY a "custom">]><Canvas><Text Content="&a; &&"/></Canvas>""",
        })
            Throws<SlmlParseException>(() => Compile(invalidMarkup));
    }

    private static void CompilerDiagnostics()
    {
        foreach (var markup in new[]
        {
            "<Canvas sl-else=\"\" />", "<Canvas sl-if-else=\"true\" />", "<Canvas sl-if=\"true\" sl-else=\"\" />",
            "<Canvas><Text sl-else=\"\" /></Canvas>", "<Canvas><Text sl-if-else=\"true\" /></Canvas>",
            "<Canvas><Text sl-if=\"true\" /><Text /><Text sl-else=\"\" /></Canvas>",
            "<Canvas><Text sl-if=\"true\" /><Text sl-else=\"true\" /></Canvas>",
            "<Canvas><Text sl-if=\"true\" /><Text sl-else=\"\" /><Text sl-if-else=\"true\" /></Canvas>",
            "<Canvas><Text sl-if=\"false\" Id=\"x\" /><Text sl-else=\"\" Id=\"x\" /></Canvas>",
            "<Canvas sl-if=\"false\"><Text Invalid=\"value\" /></Canvas>",
            "<Canvas><Element><Text sl-if=\"true\" /></Element><Text sl-else=\"\" /></Canvas>",
        })
            Throws<SlmlParseException>(() => Compile(markup));

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<Canvas><Text sl-if=\"false\"/><Stylesheet Source=\"a.slss\"/><Text sl-else=\"\"/></Canvas>"));
        var styled = SlmlCompiler.Compile(stream, "test.slml", (_, reference) =>
            (reference, new MemoryStream(Encoding.UTF8.GetBytes("/* empty */"))));
        Equal("101", Mask(styled, new TestModel()));
    }

    private static void Rendering()
    {
        using var manager = new ViewInstanceManager();
        var model = new TestModel();
        using var view = manager.SpawnGlobal(Compile("""
            <Canvas Id="root">
                <Text Id="before" Content="before" Text.FontSize="{Binding Global.FontSize}" />
                <Text sl-if="Global.Enabled" Id="yes" Content="{Binding Global.Text}" />
                <Text sl-else="" Id="no" Content="no" />
                <Text Id="after" Content="after" />
                <Text sl-if="Global.Other" Content="{Binding Global.Broken}" />
            </Canvas>
            """), model);
        True(view.FindElement("yes") is not null);
        True(view.FindElement("no") is null);
        var before = view.FindElement("before");
        var root = view.FindElement("root");
        model.Text = "changed";
        view.Refresh();
        True(ReferenceEquals(before, view.FindElement("before")));
        Equal("changed", view.FindElement("yes")?.Values["Content"]);

        model.Enabled = false;
        model.FontSize = null;
        view.Refresh();
        True(!ReferenceEquals(before, view.FindElement("before")));
        True(((DisplayCanvas?)root)?.Destroyed == true);
        True(view.FindElement("yes") is null);
        True(view.FindElement("no") is not null);
        Equal(18f, view.FindElement("before")?.Values["Text.FontSize"]);
        Equal("before,no,after", string.Join(",", view.FindElement("root")!.Children.Select(child => child.Values["Content"])));
        model.Enabled = true;
        model.Text = null;
        view.Refresh();
        Equal(null, view.FindElement("yes")?.Values["Content"]);
        Equal(1, DisplayCanvas.Live.Count);
        var retainedRoot = view.FindElement("root");
        model.Other = true;
        var error = Throws<InvalidOperationException>(() => view.Refresh());
        True(error.Message.Contains("Binding 'Global.Broken' failed"));
        True(ReferenceEquals(retainedRoot, view.FindElement("root")));
    }

    private static void RootLifecycle()
    {
        var model = new TestModel { Enabled = false };
        using var manager = new ViewInstanceManager();
        var blueprint = Compile("<Canvas Id=\"root\" sl-if=\"Global.Enabled\"><Text Content=\"{Binding Global.Text}\" /></Canvas>");
        var view = manager.SpawnGlobal(blueprint, model);
        Equal(0, DisplayCanvas.Live.Count);
        True(view.FindElement("root") is null);
        using var subscription = view.Subscribe();
        StaticUnityMethods.Tick();
        Equal(1, model.Listeners);
        model.Enabled = true;
        model.Notify(nameof(TestModel.Enabled));
        Equal(0, DisplayCanvas.Live.Count);
        StaticUnityMethods.Tick();
        Equal(1, DisplayCanvas.Live.Count);
        model.Enabled = false;
        model.Notify(nameof(TestModel.Enabled));
        StaticUnityMethods.Tick();
        Equal(0, DisplayCanvas.Live.Count);
        view.Dispose();
        view.Dispose();
        Equal(0, model.Listeners);
        Throws<ObjectDisposedException>(() => view.Refresh());
        Throws<ObjectDisposedException>(() => view.Subscribe());
        using var next = manager.SpawnGlobal(blueprint, model);
        next.Refresh();
    }

    private static void Subscriptions()
    {
        using var manager = new ViewInstanceManager();
        var first = new TestModel { Text = "first" };
        var model = new TestModel { Child = first };
        using var view = manager.SpawnGlobal(Compile("<Canvas><Text Id=\"value\" sl-if=\"Global.Enabled &amp;&amp; Global.Child.Enabled\" Content=\"{Binding Global.Child.Text}\" /></Canvas>"), model);
        var token = view.Subscribe();
        StaticUnityMethods.Tick();
        Equal(1, first.Listeners);
        var second = new TestModel { Text = "second" };
        model.Child = second;
        model.Notify(nameof(TestModel.Child));
        StaticUnityMethods.Tick();
        Equal(0, first.Listeners);
        Equal(1, second.Listeners);
        Equal("second", view.FindElement("value")?.Values["Content"]);
        model.Enabled = false;
        model.Notify(nameof(TestModel.Enabled));
        StaticUnityMethods.Tick();
        Equal(0, second.Listeners);
        True(view.FindElement("value") is null);
        token.Dispose();
        token.Dispose();
        Equal(0, model.Listeners);
        model.Enabled = true;
        using var nextToken = view.Subscribe();
        StaticUnityMethods.Tick();
        True(view.FindElement("value") is not null);
        model.Text = "unrelated";
        model.Notify("unused");
        StaticUnityMethods.Tick();
        Equal(1, second.Listeners);
    }

    private static void FailureRecovery()
    {
        using var manager = new ViewInstanceManager();
        var oldChild = new TestModel { Text = "old" };
        var model = new TestModel { Child = oldChild };
        using var view = manager.SpawnGlobal(Compile("<Canvas><Text Id=\"value\" sl-if=\"Global.Child.Guard\" Content=\"{Binding Global.Child.Text}\" Text.FontSize=\"{Binding Global.FontSize}\" /></Canvas>"), model);
        using var token = view.Subscribe();
        StaticUnityMethods.Tick();
        var previous = view.FindElement("value");
        var abandoned = new TestModel { ThrowCondition = true };
        model.Child = abandoned;
        model.Notify(nameof(TestModel.Child));
        var errors = Logger.Errors.Count;
        StaticUnityMethods.Tick();
        Equal(errors + 1, Logger.Errors.Count);
        True(ReferenceEquals(previous, view.FindElement("value")));
        Equal(1, oldChild.Listeners);
        Equal(1, abandoned.Listeners);
        var replacement = new TestModel { ThrowCondition = true, Text = "new" };
        model.Child = replacement;
        model.Notify(nameof(TestModel.Child));
        StaticUnityMethods.Tick();
        Equal(errors + 2, Logger.Errors.Count);
        Equal(0, abandoned.Listeners);
        Equal(1, oldChild.Listeners);
        Equal(1, replacement.Listeners);
        replacement.ThrowCondition = false;
        replacement.Notify(nameof(TestModel.Guard));
        StaticUnityMethods.Tick();
        Equal("new", view.FindElement("value")?.Values["Content"]);
        Equal(0, oldChild.Listeners);

        model.FontSize = "invalid";
        replacement.Text = "not applied";
        Throws<InvalidOperationException>(() => view.Refresh());
        Equal("new", view.FindElement("value")?.Values["Content"]);
        model.FontSize = 22;
        model.Notify(null);
        StaticUnityMethods.Tick();
        Equal("not applied", view.FindElement("value")?.Values["Content"]);
    }

    private static void NotificationTiming()
    {
        using var manager = new ViewInstanceManager();
        var model = new TestModel();
        using var view = manager.SpawnGlobal(Condition("Global.Reentrant"), model);
        var token = view.Subscribe();
        var reads = model.ReentrantReads;
        var raised = false;
        model.OnRead = () =>
        {
            if (raised)
                return;

            raised = true;
            model.Notify(nameof(TestModel.Reentrant));
        };
        StaticUnityMethods.Tick();
        Equal(reads + 1, model.ReentrantReads);
        StaticUnityMethods.Tick();
        Equal(reads + 2, model.ReentrantReads);
        StaticUnityMethods.Tick();
        Equal(reads + 2, model.ReentrantReads);
        model.Notify(nameof(TestModel.Reentrant));
        model.Notify(nameof(TestModel.Reentrant));
        Equal(reads + 2, model.ReentrantReads);
        StaticUnityMethods.Tick();
        Equal(reads + 3, model.ReentrantReads);
        model.Notify("unused");
        StaticUnityMethods.Tick();
        Equal(reads + 3, model.ReentrantReads);

        model.OnRead = token.Dispose;
        model.Notify(nameof(TestModel.Reentrant));
        StaticUnityMethods.Tick();
        Equal(0, model.Listeners);
        Equal(0, StaticUnityMethods.Subscribers);
        token.Dispose();
        model.OnRead = null;
        using var nextToken = view.Subscribe();
        StaticUnityMethods.Tick();
        Equal(1, model.Listeners);

        model.OnRead = view.Refresh;
        var errors = Logger.Errors.Count;
        model.Notify(nameof(TestModel.Reentrant));
        StaticUnityMethods.Tick();
        Equal(errors + 1, Logger.Errors.Count);
        model.OnRead = null;
        model.Notify(nameof(TestModel.Reentrant));
        StaticUnityMethods.Tick();
        Equal(1, DisplayCanvas.Live.Count);
    }

    private static void FailedReplacement()
    {
        using var manager = new ViewInstanceManager();
        var model = new TestModel();
        var blueprint = Compile("<Canvas Id=\"root\"><Text Id=\"yes\" sl-if=\"Global.Enabled\" /><Text Id=\"no\" sl-else=\"\" /></Canvas>");
        using var view = manager.SpawnGlobal(blueprint, model);
        var root = view.FindElement("root");
        model.Enabled = false;
        DisplayCanvas.FailNextSpawn = true;
        Throws<InvalidOperationException>(() => view.Refresh());
        True(ReferenceEquals(root, view.FindElement("root")));
        True(view.FindElement("yes") is not null);
        Equal(1, DisplayCanvas.Live.Count);
        view.Refresh();
        True(view.FindElement("no") is not null);
        view.Dispose();
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(Compile("<Canvas sl-if=\"Global.Broken\"/>"), model));
        Equal(0, DisplayCanvas.Live.Count);
        DisplayCanvas.FailNextSpawn = true;
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(blueprint, model));
        Equal(0, DisplayCanvas.Live.Count);
    }

    private static void PlayerContexts()
    {
        using var manager = new ViewInstanceManager();
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(Condition("false && Player.IsAlive")));
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(Condition("false && Local.Enabled")));
        var player = new Player { NetworkId = 7, IsAlive = true, ConnectionToClient = new TestConnection { connectionId = 42 } };
        var model = new TestModel();
        using var view = manager.SpawnFor(Compile("<Canvas Id=\"root\" sl-if=\"Player.IsAlive &amp;&amp; Local.Enabled\" />"), player, localContext: model);
        Equal(42, ((DisplayCanvas?)view.FindElement("root"))?.Recipient);
        model.Enabled = false;
        view.Refresh();
        Equal(0, DisplayCanvas.Live.Count);
        model.Enabled = true;
        view.Refresh();
        Equal(42, ((DisplayCanvas?)view.FindElement("root"))?.Recipient);
        True(!((DisplayCanvas)view.FindElement("root")!).IsGloballySpawned);
        var otherPlayer = new Player { NetworkId = 8, IsAlive = true, ConnectionToClient = new TestConnection { connectionId = 43 } };
        using var otherView = manager.SpawnFor(Compile("<Canvas Id=\"other\" sl-if=\"Player.IsAlive\" />"), otherPlayer);
        var otherRoot = otherView.FindElement("other");
        manager.DestroyFor(7);
        True(view.FindElement("root") is null);
        True(ReferenceEquals(otherRoot, otherView.FindElement("other")));
        Equal(43, ((DisplayCanvas?)otherRoot)?.Recipient);
        otherView.Dispose();
        Equal(0, DisplayCanvas.Live.Count);
    }

    private static void UnconditionalRegression()
    {
        using var manager = new ViewInstanceManager();
        var model = new TestModel();
        using var view = manager.SpawnGlobal(Compile("<Canvas><Text Id=\"value\" Content=\"{Binding Global.Text}\" Text.FontSize=\"{Binding Global.FontSize}\" /></Canvas>"), model);
        var element = view.FindElement("value");
        using var token = view.Subscribe();
        StaticUnityMethods.Tick();
        model.FontSize = "invalid";
        model.Text = "selective";
        model.Notify(nameof(TestModel.Text));
        StaticUnityMethods.Tick();
        Equal("selective", element?.Values["Content"]);
        True(ReferenceEquals(element, view.FindElement("value")));
        model.Text = "not applied";
        Throws<InvalidOperationException>(() => view.Refresh());
        Equal("selective", element?.Values["Content"]);
    }

    private static void ReentrantDisposal()
    {
        using var manager = new ViewInstanceManager();
        var model = new TestModel();
        var view = manager.SpawnGlobal(Compile("<Canvas sl-if=\"Global.Reentrant\" Id=\"root\" />"), model);
        using var token = view.Subscribe();
        StaticUnityMethods.Tick();
        model.OnRead = view.Dispose;
        model.Notify(nameof(TestModel.Reentrant));
        StaticUnityMethods.Tick();
        True(view.FindElement("root") is null);
        Equal(0, model.Listeners);
    }

    internal static void True(bool value, string? message = null)
    {
        _assertions++;
        if (!value)
            throw new Exception(message ?? "Expected true.");
    }

    internal static void Equal(object? expected, object? actual)
    {
        _assertions++;
        if (!Equals(expected, actual))
            throw new Exception($"Expected '{expected}', received '{actual}'.");
    }

    internal static T Throws<T>(Action action) where T : Exception
    {
        _assertions++;
        try
        {
            action();
        }
        catch (T error)
        {
            return error;
        }

        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
