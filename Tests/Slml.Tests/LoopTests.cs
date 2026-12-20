using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using Slml.Core.Binding;
using Slml.Core.Compilation;
using Slml.Core.Parsing;
using Slml.DisplayKit.Runtime;
using static Slml.Tests.Program;

namespace Slml.Tests;

internal static class LoopTests
{
    public static void DirectiveDiagnostics()
    {
        foreach (var value in new[]
        {
            "", "row of Global.Items", "row in", "row in Global", "row in row.Items", "row in Unknown.Items",
            "row in Global.Items[0]", "row in Global.Items:F2", "row in {Global.Items}", "2row in Global.Items",
            "row, index in Global.Items", "(row) in Global.Items", "(row, row) in Global.Items", "(row, index in Global.Items",
            "Global in Global.Items", "(row, Local) in Global.Items", "Player in Global.Items", "true in Global.Items",
        })
        {
            var error = Throws<SlmlParseException>(() => Compile($"<Canvas>\n<Text sl-for=\"{value}\" />\n</Canvas>"));
            Equal("test.slml", error.SourceName);
            Equal(2, error.Line);
            True(error.Column > 0 && error.Message.Contains("sl-for"));
        }

        foreach (var markup in new[]
        {
            """<Canvas sl-for="row in Global.Items" />""",
            """<Canvas><Text sl-for="row in Global.Items" sl-if="true" /><Text sl-else="" /></Canvas>""",
            """<Canvas><Text sl-if="true" /><Text sl-for="row in Global.Items" sl-if-else="false" /></Canvas>""",
            """<Canvas><Text sl-if="true" /><Text sl-for="row in Global.Items" sl-else="" /></Canvas>""",
            """<Canvas><Element sl-for="row in Global.Items" /><Text Content="Row: {row.Text}" /></Canvas>""",
            """<Canvas><Element sl-for="row in Global.Items" /><Text sl-if="row.Enabled" /></Canvas>""",
            """<Canvas><Text sl-for="row in Global.Items" Content="{Row.Text}" /></Canvas>""",
            """<Canvas><Text sl-for="row in Global.Items" Content="{index}" /></Canvas>""",
            """<Canvas><Text sl-for="row in Global.Items" Id="duplicate" /><Text Id="duplicate" /></Canvas>""",
            """<Canvas><Text Content="prefix {Global.Text" /></Canvas>""",
            """<Canvas><Text Content="prefix {{global.Text}" /></Canvas>""",
            """<Canvas><Text Text.FontSize="{Global.Number} px" /></Canvas>""",
            """<Canvas><Text Text.FontSize="{Global.Number:F2}" /></Canvas>""",
            """<Canvas SortOrder="{Global.Number}" />""",
        })
            Throws<SlmlParseException>(() => Compile(markup));

        var blueprint = Compile("""
            <Canvas sl-if="false">
                <Element sl-for=" ( player , index )  in  Local.Players ">
                    <Text sl-for="child in player.Items" Content="{index}: {child.Nickname}" />
                </Element>
            </Canvas>
            """);
        True(blueprint.HasLoops && blueprint.HasConditions);
        Equal(3, blueprint.Nodes.Count);
        Equal("player", blueprint.FirstPlayerLoop?.ItemAlias);
        Equal("index", blueprint.FirstPlayerLoop?.IndexAlias);
        Equal("Local.Players", blueprint.FirstPlayerLoop?.Source.Path);
        True(blueprint.Nodes[2].Loop?.Source.RequiresPlayer == true);
        True(blueprint.Nodes[2].Styles[0].ContentTemplate?.RequiresPlayer == true);
        Throws<InvalidOperationException>(() => blueprint.EvaluateConditions(new BindingContext()));

        using var manager = new ViewInstanceManager();
        var failure = Throws<InvalidOperationException>(() => manager.SpawnGlobal(blueprint));
        True(failure.Message.Contains("sl-for") && failure.Message.Contains("SpawnFor"));
        var withPlayerSource = Compile("""<Canvas><Text sl-for="row in Player.Children" /></Canvas>""");
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(withPlayerSource));
    }

    public static void MarkupAndLookup()
    {
        using var manager = new ViewInstanceManager();
        using var otherManager = new ViewInstanceManager();
        var model = new TestModel
        {
            Players = new TestModel?[] { new() { Text = "Ada" }, null, new() { Text = "Lin" } },
        };
        using var view = manager.SpawnFor(Compile("""
            <Canvas Id="root">
                <Text Content="before" />
                <Text Id="names" sl-for="player in Local.Players" Content="{player.Nickname}" />
                <Text Id="indexed" sl-for="(player, index) in Local.Players" Content="{index}. {player.Nickname}" Text.FontSize="{index}" />
                <Text Id="body">{player.Nickname}</Text>
                <Text Content="{}use {Global.Text}" />
                <Text Content="after" />
            </Canvas>
            """), MakePlayer(1, 42), localContext: model);

        var root = GetCanvas(view);
        Equal(42, root.Recipient);
        CheckContents(root.Children, "before", "Ada", null, "Lin", "0. Ada", "1. ", "2. Lin", "{player.Nickname}", "use {Global.Text}", "after");
        var names = view.FindElements("names");
        CheckContents(names, "Ada", null, "Lin");
        CheckContents(manager.FindElements(view, "indexed"), "0. Ada", "1. ", "2. Lin");
        Equal(2f, view.FindElements("indexed")[2].Values["Text.FontSize"]);
        True(ReferenceEquals(names[0], view.FindElement("names")));
        True(ReferenceEquals(names[0], manager.FindElement(view, "names")));
        Equal(0, otherManager.FindElements(view, "names").Count);
        Equal(0, view.FindElements("Names").Count);
        Throws<NotSupportedException>(() => ((IList<IDisplayElement>)names).RemoveAt(0));

        model.Players = null;
        view.Refresh();
        True(root.Destroyed);
        Equal(0, view.FindElements("names").Count);
        True(view.FindElement("names") is null);
        CheckContents(names, "Ada", null, "Lin");
        CheckContents(GetCanvas(view).Children, "before", "{player.Nickname}", "use {Global.Text}", "after");
        view.Dispose();
        Equal(0, manager.FindElements(view, "root").Count);
    }

    public static void NestedScopesAndConditions()
    {
        using var manager = new ViewInstanceManager();
        var alpha = new TestModel { Text = "Ada", FontSize = 9 };
        var beta = new TestModel { Text = "Lin", FontSize = 11, Enabled = false };
        var first = new TestModel { Items = new TestCollection(alpha, beta), FontSize = 20 };
        var second = new TestModel { Items = new[] { beta, alpha }, FontSize = 30 };
        var model = new TestModel { Players = new[] { first, null, second }, Items = new[] { new[] { 4, 5 }, new[] { 6 } } };
        using var markup = new MemoryStream(Encoding.UTF8.GetBytes("""
            <Canvas Id="root">
                <Stylesheet Source="styles.slss" />
                <Element Id="group" sl-for="(player, outerIndex) in Global.Players"
                    sl-if="player != null &amp;&amp; player.Enabled" Text.FontSize="{player.FontSize}">
                    <Element Id="bucket" sl-for="(player, innerIndex) in player.Items">
                        <Text Id="active" sl-if="{player.Enabled}" Content="{outerIndex}.{innerIndex}: {Binding player.Nickname}" />
                        <Text Id="special" sl-if-else="innerIndex == 0" Content="first disabled" />
                        <Text Id="disabled" sl-else="" Content="{{player.Nickname}} disabled" Text.FontSize="{player.FontSize}" />
                    </Element>
                </Element>
                <Element sl-for="row in Global.Items">
                    <Text Id="scalar" sl-for="value in row" Content="{value}" />
                </Element>
            </Canvas>
            """));
        var blueprint = SlmlCompiler.Compile(markup, "nested.slml", (_, name) =>
            (name, new MemoryStream(Encoding.UTF8.GetBytes("/* enable text inheritance */"))));
        using var view = manager.SpawnGlobal(blueprint, model);
        True(GetCanvas(view).IsGloballySpawned);
        Equal(2, view.FindElements("group").Count);
        Equal(4, view.FindElements("bucket").Count);
        CheckContents(view.FindElements("scalar"), "4", "5", "6");
        CheckContents(view.FindElements("active"), "0.0: Ada", "2.1: Ada");
        CheckContents(view.FindElements("special"), "first disabled");
        CheckContents(view.FindElements("disabled"), "Lin disabled");
        Equal(20f, view.FindElements("active")[0].Values["Text.FontSize"]);
        Equal(30f, view.FindElements("active")[1].Values["Text.FontSize"]);
        Equal(11f, view.FindElement("disabled")?.Values["Text.FontSize"]);

        using var subscription = view.Subscribe();
        StaticUnityMethods.Tick();
        beta.Enabled = true;
        beta.Notify(nameof(TestModel.Enabled));
        StaticUnityMethods.Tick();
        CheckContents(view.FindElements("active"), "0.0: Ada", "0.1: Lin", "2.0: Lin", "2.1: Ada");
        Equal(0, view.FindElements("disabled").Count);
        Equal(0, view.FindElements("special").Count);
    }

    public static void InterpolatedContent()
    {
        using var manager = new ViewInstanceManager();
        var model = new TestModel { Number = 1.25m, Child = null, Text = "score" };
        var blueprint = Compile("""
            <Canvas Id="root">
                <Text Id="value" Content="{Global.Text}: {Global.Number:F2} / {{global.Number:F1}}{Binding Global.Child.Text}" />
                <Text Id="raw" Content="{Global.Child.Text}" />
                <Text Id="cleared" Content="{Global.Child.Text}{Global.Child.Text}" />
            </Canvas>
            """);
        var mixed = blueprint.Nodes[1].Styles[0];
        True(mixed.Binding is null && mixed.ContentTemplate is not null);
        Equal("Global.Child.Text", blueprint.Nodes[2].Styles[0].Binding?.Path);
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            using var view = manager.SpawnGlobal(blueprint, model);
            var root = GetCanvas(view);
            CheckContents(root.Children, "score: 1.25 / 1.3", null, null);
            using var subscription = view.Subscribe();
            StaticUnityMethods.Tick();
            model.Number = 3m;
            model.Notify(nameof(TestModel.Number));
            StaticUnityMethods.Tick();
            True(ReferenceEquals(root, GetCanvas(view)));
            CheckContents(view.FindElements("value"), "score: 3.00 / 3.0");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        var personal = Compile("""<Canvas sl-if="false"><Text Content="Name: {Local.Text}" /></Canvas>""");
        True(personal.FirstPlayerContentTemplate is not null);
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(personal));
    }

    public static void CollectionUpdates()
    {
        using var manager = new ViewInstanceManager();
        var alpha = new TestModel { Text = "A" };
        var beta = new TestModel { Text = "B" };
        var items = new TestCollection(alpha, beta, alpha);
        var model = new TestModel { Items = items };
        using var view = manager.SpawnGlobal(Compile("""
            <Canvas Id="root">
                <Text Id="value" sl-for="(item, index) in Global.Items" Content="{index}: {item.Text}" />
                <Text sl-for="item in Global.Items" Content="{item.Text}" />
            </Canvas>
            """), model);
        using var subscription = view.Subscribe();
        Equal(1, items.Enumerations);
        StaticUnityMethods.Tick();
        Equal(2, items.Enumerations);
        Equal(1, items.Listeners);
        Equal(1, alpha.Listeners);

        var initialCanvas = GetCanvas(view);
        Task.Run(() =>
        {
            items.Move(0, 1);
            items.Add(beta);
            alpha.Text = "A*";
            alpha.Notify(nameof(TestModel.Text));
        }).GetAwaiter().GetResult();
        Equal(2, items.Enumerations);
        CheckContents(view.FindElements("value"), "0: A", "1: B", "2: A");
        StaticUnityMethods.Tick();
        True(initialCanvas.Destroyed);
        Equal(3, items.Enumerations);
        CheckContents(view.FindElements("value"), "0: B", "1: A*", "2: A*", "3: B");

        var updatedCanvas = GetCanvas(view);
        var updatedRow = view.FindElement("value");
        alpha.Text = "A**";
        alpha.Notify(nameof(TestModel.Text));
        StaticUnityMethods.Tick();
        True(ReferenceEquals(updatedCanvas, GetCanvas(view)) && ReferenceEquals(updatedRow, view.FindElement("value")));
        CheckContents(view.FindElements("value"), "0: B", "1: A**", "2: A**", "3: B");

        items.RemoveAt(3);
        items[0] = alpha;
        StaticUnityMethods.Tick();
        CheckContents(view.FindElements("value"), "0: A**", "1: A**", "2: A**");
        Equal(0, beta.Listeners);
        Equal(1, alpha.Listeners);
        var sameItems = new TestCollection(alpha, alpha, alpha);
        var survivingCanvas = GetCanvas(view);
        model.Items = sameItems;
        model.Notify(nameof(TestModel.Items));
        StaticUnityMethods.Tick();
        True(ReferenceEquals(survivingCanvas, GetCanvas(view)));
        Equal(1, sameItems.Listeners);
        Equal(0, items.Listeners);
        items.NotifyReset();
        StaticUnityMethods.Tick();
        Equal(1, sameItems.Enumerations);
        sameItems.Clear();
        StaticUnityMethods.Tick();
        Equal(0, alpha.Listeners);
        Equal(0, view.FindElements("value").Count);
        subscription.Dispose();
        Equal(0, sameItems.Listeners);
        Equal(0, model.Listeners);
        sameItems.Add(beta);
        StaticUnityMethods.Tick();
        Equal(0, view.FindElements("value").Count);
        view.Refresh();
        CheckContents(view.FindElements("value"), "0: B");
    }

    public static void InstanceIdentity()
    {
        using var manager = new ViewInstanceManager();
        var alpha = new TestModel { FontSize = 10 };
        var beta = new TestModel { FontSize = 20 };
        var model = new TestModel { Items = new[] { alpha, beta }, Players = new[] { 4, 5 } };
        using var view = manager.SpawnGlobal(Compile("""
            <Canvas Id="root">
                <Text Id="row" sl-for="item in Global.Items" Text.FontSize="{item.FontSize}" />
                <Text sl-for="item in Global.Players" Content="{item}" />
            </Canvas>
            """), model);
        var initial = GetCanvas(view);
        alpha.FontSize = null;
        model.Players = new[] { 4, 5 };
        view.Refresh();
        True(ReferenceEquals(initial, GetCanvas(view)));

        var gamma = new TestModel { FontSize = null };
        model.Items = new[] { alpha, gamma };
        view.Refresh();
        True(initial.Destroyed);
        var rows = view.FindElements("row");
        Equal(10f, rows[0].Values["Text.FontSize"]);
        True(!rows[1].Values.ContainsKey("Text.FontSize"));
        var replacement = GetCanvas(view);
        model.Items = new[] { gamma, alpha };
        view.Refresh();
        True(replacement.Destroyed);
        True(view.FindElements("row").All(row => !row.Values.ContainsKey("Text.FontSize")));

        var equalReference = GetCanvas(view);
        model.Players = new[] { new string('a', 1) };
        view.Refresh();
        True(equalReference.Destroyed);
        equalReference = GetCanvas(view);
        model.Players = new[] { new string('a', 1) };
        view.Refresh();
        True(equalReference.Destroyed);
    }

    public static void ListFailureRecovery()
    {
        using var manager = new ViewInstanceManager();
        var alpha = new TestModel { Text = "A" };
        var good = new TestCollection(alpha);
        var model = new TestModel { Items = good };
        var blueprint = Compile("""
            <Canvas Id="root" sl-if="Global.Enabled">
                <Text Id="value" sl-for="item in Global.Items" Content="{item.Text}" Text.FontSize="{item.FontSize}" />
            </Canvas>
            """);
        using var view = manager.SpawnGlobal(blueprint, model);
        using var subscription = view.Subscribe();
        StaticUnityMethods.Tick();
        var original = GetCanvas(view);
        var attempted = new TestCollection(new TestModel { Text = "B" }) { ThrowOnEnumeration = true };
        model.Items = attempted;
        model.Notify(nameof(TestModel.Items));
        var errors = Logger.Errors.Count;
        StaticUnityMethods.Tick();
        Equal(errors + 1, Logger.Errors.Count);
        True(Logger.Errors.Last().Contains("test.slml, line 2") && Logger.Errors.Last().Contains("sl-for"));
        True(ReferenceEquals(original, GetCanvas(view)));
        Equal(1, good.Listeners);
        Equal(1, attempted.Listeners);

        var recovered = new TestModel { Text = "C", FontSize = "invalid" };
        var next = new TestCollection(recovered) { ThrowOnEnumeration = true };
        model.Items = next;
        model.Notify(nameof(TestModel.Items));
        StaticUnityMethods.Tick();
        Equal(0, attempted.Listeners);
        Equal(1, next.Listeners);
        next.ThrowOnEnumeration = false;
        next.NotifyReset();
        StaticUnityMethods.Tick();
        Equal(1, recovered.Listeners);
        Equal(1, good.Listeners);
        CheckContents(view.FindElements("value"), "A");
        recovered.FontSize = 12;
        recovered.Notify(nameof(TestModel.FontSize));
        DisplayCanvas.FailNextSpawn = true;
        StaticUnityMethods.Tick();
        Equal(1, DisplayCanvas.Live.Count);
        True(ReferenceEquals(original, GetCanvas(view)));
        recovered.Notify(nameof(TestModel.FontSize));
        StaticUnityMethods.Tick();
        True(original.Destroyed);
        CheckContents(view.FindElements("value"), "C");
        Equal(0, alpha.Listeners);
        Equal(0, good.Listeners);

        model.Enabled = false;
        model.Items = "invalid source that must not be read while inactive";
        model.Notify(null);
        StaticUnityMethods.Tick();
        Equal(0, DisplayCanvas.Live.Count);
        Equal(0, recovered.Listeners);
        Equal(0, next.Listeners);
        foreach (var invalid in new object[] { "not a collection", 17, new TestCollection() { ThrowOnEnumeration = true } })
        {
            var failure = Throws<InvalidOperationException>(() => manager.SpawnGlobal(blueprint, new TestModel { Items = invalid }));
            True(failure.Message.Contains("sl-for") && failure.Message.Contains("Global.Items"));
            Equal(0, DisplayCanvas.Live.Count);
        }
    }

    public static void DisposalAndRecipients()
    {
        using var manager = new ViewInstanceManager();
        var alpha = new TestModel { Text = "A" };
        var beta = new TestModel { Text = "B" };
        var left = new TestCollection(alpha);
        var right = new TestCollection(beta);
        var leftModel = new TestModel { Players = left };
        var rightModel = new TestModel { Players = right };
        var blueprint = Compile("""
            <Canvas Id="root">
                <Text Id="value" sl-for="player in Local.Players" Content="{player.Text}" />
            </Canvas>
            """);
        using var leftView = manager.SpawnFor(blueprint, MakePlayer(1, 42), localContext: leftModel);
        using var rightView = manager.SpawnFor(blueprint, MakePlayer(2, 43), localContext: rightModel);
        using var leftSubscription = leftView.Subscribe();
        using var rightSubscription = rightView.Subscribe();
        StaticUnityMethods.Tick();
        var rightCanvas = GetCanvas(rightView);
        left.Add(beta);
        StaticUnityMethods.Tick();
        CheckContents(leftView.FindElements("value"), "A", "B");
        CheckContents(rightView.FindElements("value"), "B");
        Equal(42, GetCanvas(leftView).Recipient);
        Equal(43, rightCanvas.Recipient);
        True(ReferenceEquals(rightCanvas, GetCanvas(rightView)));

        left.OnEnumerate = () => manager.DestroyFor(1);
        left.NotifyReset();
        StaticUnityMethods.Tick();
        leftView.Dispose();
        Equal(0, leftView.FindElements("root").Count);
        Equal(0, left.Listeners);
        Equal(0, leftModel.Listeners);
        Equal(0, alpha.Listeners);
        Equal(1, beta.Listeners);
        Equal(1, DisplayCanvas.Live.Count);

        var duringAttach = new TestCollection(alpha) { OnAttach = rightView.Dispose };
        rightModel.Players = duringAttach;
        rightModel.Notify(nameof(TestModel.Players));
        StaticUnityMethods.Tick();
        Equal(0, duringAttach.Listeners);
        Equal(0, right.Listeners);
        Equal(0, rightModel.Listeners);
        Equal(0, beta.Listeners);
        Equal(0, DisplayCanvas.Live.Count);

        var rows = new TestCollection(alpha);
        using var reentrantView = manager.SpawnFor(blueprint, MakePlayer(1, 42), localContext: new TestModel { Players = rows });
        using var reentrantSubscription = reentrantView.Subscribe();
        alpha.OnAttach = reentrantView.Dispose;
        StaticUnityMethods.Tick();
        Equal(0, alpha.Listeners);
        Equal(0, rows.Listeners);
        Equal(0, DisplayCanvas.Live.Count);
    }

    internal static Player MakePlayer(uint networkId, int connectionId) =>
        new() { NetworkId = networkId, ConnectionToClient = new TestConnection { connectionId = connectionId } };

    private static DisplayCanvas GetCanvas(SlmlView view) =>
        view.FindElement("root") as DisplayCanvas ?? throw new InvalidOperationException("Expected an active root canvas.");

    private static void CheckContents(IReadOnlyList<IDisplayElement> elements, params string?[] expected)
    {
        Equal(expected.Length, elements.Count);
        for (var index = 0; index < elements.Count; index++)
            Equal(expected[index], elements[index].Values["Content"]);
    }
}
