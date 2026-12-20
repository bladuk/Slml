using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DisplayKit.Elements;
using LabApi.Features.Wrappers;
using Slml.Core.Binding;
using Slml.Core.Compilation;
using Slml.Core.Models;
using Slml.Core.Parsing;
using Slml.DisplayKit;
using Slml.DisplayKit.Runtime;
using static Slml.Tests.Program;

namespace Slml.Tests;

internal static class ComponentTests
{
    public static void ResourceLoading()
    {
        var options = new SlmlCompilationOptions
        {
            StylesheetSources = new[] { "override.slss" },
            IncludeDeclaredStylesheets = false,
        };
        var disk = SlmlTemplate.LoadFile(options, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fixtures", "Hud.slml"));
        var embedded = SlmlTemplate.Load(typeof(ComponentTests).Assembly, "SlmlTests/Fixtures/Hud.slml");
        var exact = SlmlTemplate.Load(typeof(ComponentTests).Assembly, "SlmlTests.Exact.slml");
        using var diskView = disk.SpawnGlobal();
        using var embeddedView = embedded.SpawnGlobal();
        using var exactView = exact.SpawnGlobal();
        Equal("component", Content(diskView, "label"));
        Equal("component", Content(embeddedView, "label"));
        Equal("component", Content(exactView, "label"));
        Equal(32f, diskView.FindElement("label")?.Values["Text.FontSize"]);
        Equal(24f, embeddedView.FindElement("label")?.Values["Text.FontSize"]);
        Equal(21f, exactView.FindElement("label")?.Values["Text.FontSize"]);

        using var canvas = ToStream("""
            <Canvas><Component Name="A" Source="a"/><Component Name="B" Source="a"/>
                <Component Name="C" Source="./a"/><A/><B Value="9"/><C/>
            </Canvas>
            """);
        var streams = new List<Stream>();
        var aliases = new Dictionary<string, Type> { ["Number"] = typeof(int) };
        var blueprint = SlmlCompiler.Compile(new SlmlCompilationOptions { ComponentPropTypes = aliases }, canvas, "canvas.slml",
            (caller, reference) =>
            {
                Equal("canvas.slml", caller);
                True(reference is "a" or "./a");
                // Snapshot aliases before the resolver can change them.
                aliases.Clear();
                var stream = ToStream("""<Component><Prop Name="Value" Type="Number" Default="7"/><Text Id="value" Content="{Props.Value}"/></Component>""");
                streams.Add(stream);
                return ("a", stream);
            });
        Equal(2, streams.Count);
        True(streams.All(stream => !stream.CanRead));
        True(canvas.CanRead);
        Equal(3, blueprint.Nodes.Count(node => node.Type == SlmlElementType.Component));
        using var manager = new ViewInstanceManager();
        using var aliasesView = manager.SpawnGlobal(blueprint);
        Equal("7,9,7", string.Join(",", aliasesView.FindElements("value").Select(element => element.Values["Content"])));
    }

    public static void Diagnostics()
    {
        var files = new Dictionary<string, string>
        {
            ["a"] = """<Component><Prop Name="Value" Type="int" /><Element /></Component>""",
            ["b"] = """<Component><Component Name="C" Source="c" /><Element /></Component>""",
            ["c"] = """<Component><Component Name="B" Source="b" /><Element /></Component>""",
        };
        const string import = """<Component Name="Card" Source="a" />""";
        foreach (var body in new[]
        {
            """<Component Name="Text" Source="a"/>""",
            import + import,
            import + "<Card />",
            import + """<Card Value="42.5"/>""",
            import + """<Card Value="42" Unknown="x"/>""",
            import + """<Card Value="42"><Text/></Card>""",
            """<Text Content="{Props.Title}"/>""",
            """<Element><Component Name="Card" Source="a"/></Element>""",
        })
        {
            var error = Throws<SlmlParseException>(() => Compile($"<Canvas>{body}</Canvas>", files));
            Equal("canvas.slml", error.SourceName);
            True(error.Line > 0 && error.Column > 0);
        }

        foreach (var definition in new[]
        {
            "<Canvas/>",
            "<Component/>",
            "<Component><Element/><Text/></Component>",
            "<Component><Element><Slot/><Slot/></Element></Component>",
            """<Component><Element sl-for="row in Global.Items"/></Component>""",
            """<Component><Prop Name="Option" Type="Missing"/><Text/></Component>""",
            """<Component><Prop Name="Option" Type="int" Default="{Global.Number}"/><Text/></Component>""",
            """<Component><Prop Name="Option" Type="int" Optional="yes"/><Text/></Component>""",
            """<Component><Prop Name="Option" Type="int"/><Prop Name="Option" Type="bool"/><Text/></Component>""",
            """<Component><Element><Slot><Text Content="{Props.Missing}"/></Slot></Element></Component>""",
            """<Component><Element><Text Id="duplicate"/><Text Id="duplicate"/></Element></Component>""",
            """<Component><Element><Text sl-for="Props in Global.Items" /></Element></Component>""",
        })
        {
            files["a"] = definition;
            var error = Throws<SlmlParseException>(() => Compile($"<Canvas>{import}</Canvas>", files));
            Equal("a", error.SourceName);
        }

        var failed = Throws<SlmlParseException>(() => Compile("""<Canvas><Component Name="B" Source="b"/></Canvas>""", files));
        True(failed.Message.Contains("canvas.slml -> b -> c -> b"));
        var missing = Throws<SlmlParseException>(() => Compile("""<Canvas><Component Name="D" Source="d"/></Canvas>""", files));
        True(missing.InnerException is FileNotFoundException);
        Throws<SlmlParseException>(() => Program.Compile($"<Canvas>{import}</Canvas>"));
        Throws<ArgumentException>(() => Compile("<Canvas/>", files, new() { ["Bad"] = typeof(List<>) }));

        files["a"] = "<Component><Element><Slot /></Element></Component>";
        var nested = string.Concat(Enumerable.Repeat("<Card>", 64)) + string.Concat(Enumerable.Repeat("</Card>", 64));
        True(Throws<SlmlParseException>(() => Compile($"<Canvas>{import}{nested}</Canvas>", files)).Message.Contains("128"));
    }

    public static void SlotsStylesAndIds()
    {
        var blueprint = Compile("""
            <Canvas Id="canvas" Text.FontSize="14">
                <Stylesheet Source="canvas.slss" />
                <Text Content="before" />
                <Card Id="card" Stats="{row}" Class="shared" Text.FontSize="{row.FontSize}" sl-for="row in Global.Items">
                    <Badge Id="caller" Title="{row.Text}" />
                </Card>
                <Card Id="other" Stats="{Global.Child}" />
                <Text Content="after" />
                <Component Name="Card" Source="parts/card.slml" />
                <Component Name="Badge" Source="caller-badge.slml" />
            </Canvas>
            """, new Dictionary<string, string>
        {
            ["canvas.slss"] = ".shared { font-size: 48px; width: 40%; }",
            ["parts/card.slml"] = """
                <Component>
                    <Stylesheet Source="card.slss"/>
                    <Component Name="Badge" Source="inner.slml"/>
                    <Prop Name="Stats" Type="Model"/>
                    <Prop Name="Title" Type="string" Default="default"/>
                    <Element Id="root" Class="shared" Size.Width="100%">
                        <Text Id="title" Content="{Props.Title}: {Props.Stats.Text}"/>
                        <Badge Id="badge" Title="{Props.Stats.Text}">
                            <Slot><Text Id="fallback" Content="fallback: {Props.Stats.Text}"/></Slot>
                        </Badge>
                    </Element>
                </Component>
                """,
            ["parts/card.slss"] = ".shared { font-size: 22px; }",
            ["parts/inner.slml"] = """
                <Component>
                    <Prop Name="Title" Type="string"/>
                    <Element><Text Id="title" Content="inner: {Props.Title}" /><Slot /></Element>
                </Component>
                """,
            ["caller-badge.slml"] = """<Component><Prop Name="Title" Type="string"/><Text Content="caller: {Props.Title}"/></Component>""",
        }, new() { ["Model"] = typeof(TestModel) });

        using var manager = new ViewInstanceManager();
        using var view = manager.SpawnGlobal(blueprint, new TestModel
        {
            Child = new TestModel { Text = "C" },
            Items = new[] { new TestModel { Text = "A", FontSize = 25 }, new TestModel { Text = "B", FontSize = 30 } },
        });

        True(blueprint.HasComponents && blueprint.HasLoops);
        var canvas = (DisplayCanvas)view.FindElement("canvas")!;
        Equal(5, canvas.Children.Count);
        Equal("before", canvas.Children[0].Values["Content"]);
        Equal("after", canvas.Children[4].Values["Content"]);
        Equal("default: A,default: B", string.Join(",", view.FindElements("card.title").Select(element => element.Values["Content"])));
        Equal("inner: A", Content(view, "card.badge.title"));
        Equal("caller: B", view.FindElements("caller")[1].Values["Content"]);
        Equal("fallback: C", Content(view, "other.fallback"));
        True(view.FindElement("card.fallback") is null && view.FindElement("card.root") is null);
        Equal(2, view.FindElements("card").Count);
        var badge = (DisplayElement)view.FindElement("card.badge")!;
        True(ReferenceEquals(badge.Parent, canvas.Children[1]));
        True(ReferenceEquals(badge.Children[1], view.FindElement("caller")));
        Equal(new SlmlStyle.Length(40, true), view.FindElement("card")?.Values["Size.Width"]);
        Equal(25f, view.FindElement("card.badge.title")?.Values["Text.FontSize"]);
        Equal(30f, view.FindElements("caller")[1].Values["Text.FontSize"]);
        Equal(22f, view.FindElement("other.fallback")?.Values["Text.FontSize"]);
    }

    public static void StrictTypesAndRefresh()
    {
        var blueprint = Compile("""
            <Canvas Id="canvas">
                <Component Name="Card" Source="card" />
                <Card Stats="{Local.Child}" Count="{Local.Number}" Entries="{Local.Items}" sl-if="Local.Enabled"/>
                <Text Id="off" sl-else="" Content="disabled"/>
            </Canvas>
            """, new Dictionary<string, string>
        {
            ["card"] = """
                <Component>
                    <Prop Name="Stats" Type="Model"/>
                    <Prop Name="Count" Type="int?"/>
                    <Prop Name="Entries" Type="Items"/>
                    <Prop Name="Optional" Type="bool" Optional="true"/>
                    <Prop Name="Day" Type="Weekday" Default="Monday"/>
                    <Element>
                        <Text Id="details" Content="{Props.Stats.Text}/{Props.Count}/{Props.Day}/{Props.Optional}"/>
                        <Text Id="entry" sl-for="item in Props.Entries" Content="{item.Text}"/>
                    </Element>
                </Component>
                """,
        }, new() { ["Model"] = typeof(TestModel), ["Items"] = typeof(IEnumerable<object>), ["Weekday"] = typeof(DayOfWeek) });

        var child = new TestModel { Text = "A" };
        var collection = new TestCollection(child);
        var model = new TestModel { Child = child, Number = 3, Items = collection };
        var otherModel = new TestModel { Child = null, Number = null };
        using var manager = new ViewInstanceManager();
        Throws<InvalidOperationException>(() => manager.SpawnGlobal(blueprint, model));
        using var view = manager.SpawnFor(blueprint, Recipient(42), localContext: model);
        using var other = manager.SpawnFor(blueprint, Recipient(43), localContext: otherModel);
        using var subscription = view.Subscribe();
        StaticUnityMethods.Tick();
        var canvas = (DisplayCanvas)view.FindElement("canvas")!;
        Equal(42, canvas.Recipient);
        Equal(43, ((DisplayCanvas)other.FindElement("canvas")!).Recipient);
        Equal("A/3/Monday/False", Content(view, "details"));
        Equal("//Monday/False", Content(other, "details"));
        Equal(1, child.Listeners);
        Equal(1, collection.Listeners);

        model.Number = 3L;
        var error = Throws<InvalidOperationException>(view.Refresh);
        True(error.Message.Contains("canvas.slml") && error.Message.Contains("Prop 'Count'") && error.Message.Contains("System.Int64"));
        True(ReferenceEquals(canvas, view.FindElement("canvas")));
        Equal("A/3/Monday/False", Content(view, "details"));

        var replacement = new TestModel { Text = "B" };
        model.Child = replacement;
        model.Number = null;
        model.Notify(null);
        StaticUnityMethods.Tick();
        True(ReferenceEquals(canvas, view.FindElement("canvas")));
        Equal("B//Monday/False", Content(view, "details"));
        Equal("//Monday/False", Content(other, "details"));
        collection.Add(replacement);
        StaticUnityMethods.Tick();
        True(canvas.Destroyed);
        Equal(2, view.FindElements("entry").Count);

        model.Items = new TestCollection(replacement);
        model.Notify(nameof(TestModel.Items));
        StaticUnityMethods.Tick();
        Equal(0, collection.Listeners);
        Equal(0, child.Listeners);
        replacement.Text = "B*";
        replacement.Notify(nameof(TestModel.Text));
        StaticUnityMethods.Tick();
        Equal("B*", Content(view, "entry"));
        model.Enabled = false;
        model.Number = "bad";
        model.Notify(nameof(TestModel.Enabled));
        StaticUnityMethods.Tick();
        Equal("disabled", Content(view, "off"));
        Equal(0, replacement.Listeners);
        Equal(0, ((TestCollection)model.Items).Listeners);
        view.Dispose();
        Equal(0, model.Listeners);
    }

    public static void ConditionalMetadata()
    {
        var files = new Dictionary<string, string>
        {
            ["part"] = """
                <Component>
                    <Prop Name="Visible" Type="bool"/>
                    <Text Id="label" sl-if="Props.Visible" Content="on"/>
                </Component>
                """,
        };
        var blueprint = Compile("""
            <Canvas>
                <Text Id="first" sl-if="Global.Other"/>
                <Component Name="Part" Source="part"/>
                <Part Visible="{Global.Enabled}" sl-else=""/>
            </Canvas>
            """, files);
        var model = new TestModel { Enabled = false };
        var label = blueprint.Nodes.ToList().FindIndex(node => node.Id == "label");
        True(!blueprint.EvaluateConditions(new BindingContext(model))[label]);
        model.Enabled = true;
        True(blueprint.EvaluateConditions(new BindingContext(model))[label]);
        model.Other = true;
        True(!blueprint.EvaluateConditions(new BindingContext(model))[label]);

        var personal = Compile("""
            <Canvas sl-if="false"><Component Name="Part" Source="part"/><Part Visible="{Player.IsAlive}"/></Canvas>
            """, files);
        using var manager = new ViewInstanceManager();
        True(personal.FirstPlayerPropLocation?.Contains("Visible") == true);
        True(Throws<InvalidOperationException>(() => manager.SpawnGlobal(personal)).Message.Contains("requires SpawnFor"));
    }

    private static Player Recipient(int id) => new() { NetworkId = (uint)id, ConnectionToClient = new TestConnection { connectionId = id } };

    private static string? Content(SlmlView view, string id) => (string?)view.FindElement(id)?.Values["Content"];

    private static MemoryStream ToStream(string value) => new(Encoding.UTF8.GetBytes(value));

    private static SlmlBlueprint Compile(string canvas, Dictionary<string, string> files, Dictionary<string, Type>? types = null)
    {
        using var stream = ToStream(canvas);
        var options = new SlmlCompilationOptions { ComponentPropTypes = types ?? new Dictionary<string, Type>() };
        return SlmlCompiler.Compile(options, stream, "canvas.slml", (source, reference) =>
        {
            var name = Path.Combine(Path.GetDirectoryName(source) ?? "", reference).Replace('\\', '/');
            if (!files.TryGetValue(name, out var value))
                throw new FileNotFoundException(name);

            return (name, ToStream(value));
        });
    }
}
