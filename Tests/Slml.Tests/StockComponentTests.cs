using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DisplayKit.Elements;
using Slml.Components;
using Slml.Core.Compilation;
using Slml.Core.Models;
using Slml.Core.Parsing;
using Slml.DisplayKit;
using Slml.DisplayKit.Runtime;
using static Slml.Tests.Program;

namespace Slml.Tests;

internal static class StockComponentTests
{
    public static void LazyAssemblyLoading()
    {
        True(!IsStockAssemblyLoaded());
        Program.Compile("<Canvas><Text Content=\"No dependencies\" /></Canvas>");
        True(!IsStockAssemblyLoaded());

        using var markup = new MemoryStream(Encoding.UTF8.GetBytes("""
            <Canvas>
                <Component Name="Alert" Source="assembly:Slml.Components:Controls/Alert.slml" />
                <Alert Id="alert" Message="Loaded lazily" Tone="Success" />
            </Canvas>
            """));
        var blueprint = SlmlCompiler.Compile(markup);
        True(IsStockAssemblyLoaded());
        using var manager = new ViewInstanceManager();
        using var view = manager.SpawnGlobal(blueprint);
        Equal(new SlmlStyle.Color(0x4ADE80FF), ((DisplayElement)view.FindElement("alert")!).Children[0].Values["Background.Color"]);

        using var withStylesheet = new MemoryStream(Encoding.UTF8.GetBytes("""
            <Canvas><Stylesheet Source="assembly:Slml.Components:Controls/Theme.slss" /><Text Class="badge" /></Canvas>
            """));
        True(SlmlCompiler.Compile(withStylesheet).Nodes[1].Styles.Any(style => style.Name == "Background.Color"));
    }

    public static void ThirdPartyTypeAliases()
    {
        var assembly = typeof(StockComponentTests).Assembly;
        var template = SlmlTemplate.Load(assembly, "SlmlTests/Fixtures/ThirdPartyHud.slml");
        using var view = template.SpawnGlobal();
        Equal("local", Content(view, "local"));
        Equal("explicit", Content(view, "explicit"));
        Equal(new SlmlStyle.Color(0xFBBF24FF), ((DisplayElement)view.FindElement("stock")!).Children[0].Values["Background.Color"]);

        var options = new SlmlCompilationOptions
        {
            ResourceAssemblies = new Dictionary<string, Assembly> { ["Custom"] = assembly },
            ComponentPropTypes = new Dictionary<string, Type> { ["AlertTone"] = typeof(int) },
        };
        const string source = """
            <Canvas>
                <Component Name="Custom" Source="assembly:Custom:SlmlTests/Fixtures/Shared/ThirdPartyLabel.slml" />
                <Custom Id="aliased" Label="assembly-local type wins" />
            </Canvas>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));
        var blueprint = SlmlCompiler.Compile(options, stream, "test.slml", (_, _) => throw new InvalidOperationException("Unexpected fallback."));
        using var manager = new ViewInstanceManager();
        using var aliased = manager.SpawnGlobal(blueprint);
        Equal("assembly-local type wins", Content(aliased, "aliased"));

        var missing = Throws<SlmlParseException>(() => Program.Compile("""
            <Canvas><Component Name="Missing" Source="assembly:Slml.NotInstalled.Test:Controls/Base.slml" /></Canvas>
            """));
        True(missing.Message.Contains("Could not locate assembly 'Slml.NotInstalled.Test'"));
        Equal(1, missing.Line);
        var path = Throws<SlmlParseException>(() => Program.Compile("""
            <Canvas><Component Name="Bad" Source="assembly:../Slml.Components:Controls/Card.slml" /></Canvas>
            """));
        True(path.Message.Contains("is not a simple assembly name"));
    }

    public static void StockLibraryLoading()
    {
        var assembly = typeof(StockComponentTests).Assembly;
        var options = new SlmlCompilationOptions
        {
            ResourceAssemblies = new Dictionary<string, Assembly> { ["Tests"] = assembly },
            ComponentPropTypes = new Dictionary<string, Type> { ["TestModel"] = typeof(TestModel) },
        };
        True(ReferenceEquals(options, StandardComponents.Register(options)));
        StandardComponents.Register(options);
        Equal(assembly, options.ResourceAssemblies["Tests"]);
        Equal(typeof(TestModel), options.ComponentPropTypes["TestModel"]);
        Throws<ArgumentException>(() => StandardComponents.Register(new SlmlCompilationOptions
        {
            ComponentPropTypes = new Dictionary<string, Type> { ["ProgressBarValue"] = typeof(string) },
        }));

        const string resourceName = "SlmlTests/Fixtures/StockComponents.slml";
        var template = SlmlTemplate.Load(assembly, resourceName);
        var model = new TestModel { Number = new ProgressBarValue(30, 10, 50) };
        using var view = template.SpawnGlobal(model);

        var card = (DisplayElement)view.FindElement("Mission")!;
        Equal(new SlmlStyle.Length(280, false), card.Values["Size.Width"]);
        Equal("Objective", card.Children[0].Values["Content"]);
        Equal("In progress", Content(view, "Status"));
        Equal(new SlmlStyle.Length(1, false), view.FindElement("Divider")?.Values["Size.Height"]);
        var alert = (DisplayElement)view.FindElement("Warning")!;
        Equal(new SlmlStyle.Color(0xFBBF24FF), alert.Children[0].Values["Background.Color"]);
        var alertBody = (DisplayElement)alert.Children[1];
        Equal("Time limit", alertBody.Children[0].Values["Content"]);
        Equal("Check the timer", alertBody.Children[1].Values["Content"]);
        Equal("Hurry", Content(view, "Hint"));

        foreach (var id in new[] { "Unlabeled", "UnlabeledAbove", "PercentCentered", "PercentAbove", "RangeCentered", "RangeAbove" })
            Equal(new SlmlStyle.Length(50, true), view.FindElement(id + ".Fill")?.Values["Size.Width"]);

        Equal(1, ((DisplayElement)view.FindElement("Unlabeled.Track")!).Children.Count);
        Equal(1, ((DisplayElement)view.FindElement("UnlabeledAbove")!).Children.Count);
        Equal("50%", Content(view, "PercentCentered.CenteredLabel.Percentage"));
        Equal("50%", Content(view, "PercentAbove.AboveLabel.Percentage"));
        Equal("30 (10–50)", Content(view, "RangeCentered.CenteredLabel.Range"));
        Equal("30 (10–50)", Content(view, "RangeAbove.AboveLabel.Range"));
        var centered = (DisplayElement)view.FindElement("RangeCentered.CenteredLabel")!;
        True(ReferenceEquals(centered.Parent, view.FindElement("RangeCentered.Track")));
        Equal(new SlmlStyle.EnumValue("Absolute"), centered.Values["Position.Position"]);
        var above = ((DisplayElement)view.FindElement("RangeAbove")!).Children;
        True(ReferenceEquals(above[0], view.FindElement("RangeAbove.AboveLabel")));
        True(ReferenceEquals(above[1], view.FindElement("RangeAbove.Track")));

        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fixtures", "StockComponents.slml");
        var file = SlmlTemplate.LoadFile(path);
        using var fileView = file.SpawnGlobal(model);
        Equal("50%", Content(fileView, "PercentCentered.CenteredLabel.Percentage"));

        using var subscription = view.Subscribe();
        StaticUnityMethods.Tick();
        var fill = view.FindElement("PercentCentered.Fill");
        model.Number = new ProgressBarValue(40, 10, 50);
        model.Notify(nameof(TestModel.Number));
        StaticUnityMethods.Tick();
        True(ReferenceEquals(fill, view.FindElement("PercentCentered.Fill")));
        Equal(new SlmlStyle.Length(75, true), fill?.Values["Size.Width"]);
        Equal("75%", Content(view, "PercentCentered.CenteredLabel.Percentage"));
        Equal("50%", Content(fileView, "PercentCentered.CenteredLabel.Percentage"));

        model.Number = null;
        model.Notify(nameof(TestModel.Number));
        StaticUnityMethods.Tick();
        True(view.FindElement("PercentCentered") is null);
        Equal("In progress", Content(view, "Status"));
    }

    public static void ProgressRanges()
    {
        Equal(new SlmlStyle.Length(0, true), new ProgressBarValue(-20).FillWidth);
        Equal("100%", new ProgressBarValue(150).PercentageText);
        Equal("150 (0–100)", new ProgressBarValue(150).RangeText);
        Equal(new SlmlStyle.Length(50, true), new ProgressBarValue(0, -double.MaxValue, double.MaxValue).FillWidth);
        Throws<ArgumentOutOfRangeException>(() => new ProgressBarValue(0, 10, 10));
        Throws<ArgumentOutOfRangeException>(() => new ProgressBarValue(double.NaN));
        Throws<ArgumentOutOfRangeException>(() => new ProgressBarValue(0, 0, double.PositiveInfinity));

        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Equal("0.5 (-1.5–2.5)", new ProgressBarValue(0.5, -1.5, 2.5).RangeText);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static string? Content(SlmlView view, string id) => (string?)view.FindElement(id)?.Values["Content"];

    private static bool IsStockAssemblyLoaded() => AppDomain.CurrentDomain.GetAssemblies()
        .Any(assembly => assembly.GetName().Name == "Slml.Components");
}
