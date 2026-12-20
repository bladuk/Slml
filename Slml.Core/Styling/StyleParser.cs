using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Slml.Core.Models;

namespace Slml.Core.Styling;

internal static class StyleParser
{
    private static readonly Dictionary<string, SlmlStyle.Color> NamedColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["aqua"] = new(0x00FFFFFF),
        ["black"] = new(0x000000FF),
        ["blue"] = new(0x0000FFFF),
        ["fuchsia"] = new(0xFF00FFFF),
        ["gray"] = new(0x808080FF),
        ["green"] = new(0x008000FF),
        ["lime"] = new(0x00FF00FF),
        ["maroon"] = new(0x800000FF),
        ["navy"] = new(0x000080FF),
        ["olive"] = new(0x808000FF),
        ["purple"] = new(0x800080FF),
        ["red"] = new(0xFF0000FF),
        ["silver"] = new(0xC0C0C0FF),
        ["teal"] = new(0x008080FF),
        ["white"] = new(0xFFFFFFFF),
        ["yellow"] = new(0xFFFF00FF),
        ["transparent"] = new(0x00000000),
    };

    private static readonly HashSet<string> InterpolableProperties = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Func<string, bool, object?>> Parsers = CreateParsers();

    public static bool IsKnown(string propertyName) => Parsers.ContainsKey(propertyName);

    public static bool IsInterpolable(string propertyName) => InterpolableProperties.Contains(propertyName);

    public static object? ParseLiteral(string propertyName, string value) => Parsers[propertyName](value, false);

    public static object? ParseStylesheetLiteral(string propertyName, string value) => Parsers[propertyName](value, true);

    private static Dictionary<string, Func<string, bool, object?>> CreateParsers()
    {
        var parsers = new Dictionary<string, Func<string, bool, object?>>(StringComparer.Ordinal)
        {
            ["Content"] = (value, _) => ValueConverters.ReadText(value),
            ["SortOrder"] = (value, _) => ValueConverters.ReadInt32(value),
            ["Transition"] = (value, _) => TransitionParser.ReadProperties(value),
            ["Transition.Enter"] = (value, _) => TransitionParser.ReadFade(value),
            ["Transition.Exit"] = (value, _) => TransitionParser.ReadFade(value),
        };

        AddInterpolable((value, _) => ValueConverters.ReadNumber(value), "Display.Opacity", "Flex.Shrink", "Flex.Grow");
        AddInterpolable((value, stylesheet) => ValueConverters.ReadNumber(stylesheet && value.EndsWith("px", StringComparison.Ordinal)
                ? value.Substring(0, value.Length - 2)
                : value),
            "Text.OutlineWidth", "Border.Width", "Border.TopWidth", "Border.BottomWidth", "Border.LeftWidth", "Border.RightWidth");
        AddInterpolable((value, _) => ValueConverters.ReadLength(value),
            "Position.Top", "Position.Bottom", "Position.Left", "Position.Right", "Flex.Basis",
            "Size.Width", "Size.Height", "Size.MinWidth", "Size.MinHeight", "Size.MaxWidth", "Size.MaxHeight",
            "Spacing.MarginTop", "Spacing.MarginBottom", "Spacing.MarginLeft", "Spacing.MarginRight",
            "Spacing.PaddingTop", "Spacing.PaddingBottom", "Spacing.PaddingLeft", "Spacing.PaddingRight",
            "Border.Radius", "Border.TopLeftRadius", "Border.TopRightRadius", "Border.BottomLeftRadius", "Border.BottomRightRadius",
            "Text.FontSize", "Text.LetterSpacing", "Text.WordSpacing", "Text.ParagraphSpacing");
        AddInterpolable((value, stylesheet) => stylesheet && NamedColors.TryGetValue(value, out var color) ? color : ValueConverters.ReadColor(value),
            "Background.Color", "Border.Color", "Border.TopColor", "Border.BottomColor", "Border.LeftColor", "Border.RightColor",
            "Text.Color", "Text.OutlineColor");

        // These are the enum names supported by the SLML dialect.
        Add(NamedValues("Hidden", "Visible"), "DefaultVisibility", "Display.Visibility", "Display.Overflow");
        Add(NamedValues("Flex", "None"), "Display.Display");
        Add(NamedValues("Relative", "Absolute"), "Position.Position");
        Add(NamedValues("Column", "ColumnReverse", "Row", "RowReverse"), "Flex.Direction");
        Add(NamedValues("NoWrap", "Wrap", "WrapReverse"), "Flex.Wrap");
        Add(NamedValues("Auto", "FlexStart", "Center", "FlexEnd", "Stretch"), "Align.AlignItems", "Align.AlignSelf", "Align.AlignContent");
        Add(NamedValues("FlexStart", "Center", "FlexEnd", "SpaceBetween", "SpaceAround", "SpaceEvenly"), "Align.JustifyContent");
        Add(NamedValues("Normal", "Bold", "Italic", "BoldAndItalic"), "Text.FontStyle");
        Add(NamedValues("UpperLeft", "UpperCenter", "UpperRight", "MiddleLeft", "MiddleCenter", "MiddleRight",
            "LowerLeft", "LowerCenter", "LowerRight"), "Text.Align");
        Add(NamedValues("Normal", "NoWrap", "Pre", "PreWrap"), "Text.Wrap");
        Add(NamedValues("Clip", "Ellipsis"), "Text.Overflow");
        Add(NamedValues(
            "Default", "LiberationSans", "RobotoRegular", "RobotoItalic", "RobotoBold", "RobotoBoldItalic",
            "RobotoLight", "RobotoLightItalic", "RobotoMedium", "RobotoMediumItalic", "RobotoThin", "RobotoThinItalic",
            "RobotoMonoRegular", "RobotoMonoItalic", "RobotoMonoBold", "RobotoMonoBoldItalic", "RobotoMonoLight",
            "RobotoMonoLightItalic", "RobotoMonoMedium", "RobotoMonoMediumItalic", "RobotoMonoThin", "RobotoMonoThinItalic"),
            "Text.Font");
        return parsers;

        void Add(Func<string, bool, object?> parser, params string[] propertyNames)
        {
            foreach (var name in propertyNames)
                parsers.Add(name, parser);
        }

        void AddInterpolable(Func<string, bool, object?> parser, params string[] propertyNames)
        {
            Add(parser, propertyNames);
            InterpolableProperties.UnionWith(propertyNames);
        }
    }

    private static Func<string, bool, object?> NamedValues(params string[] names)
    {
        var allowed = new HashSet<string>(names, StringComparer.Ordinal);
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
            aliases.Add(Regex.Replace(name, "(?<!^)[A-Z]", "-$0").ToLowerInvariant(), name);

        if (allowed.Contains("NoWrap"))
            aliases.Add("nowrap", "NoWrap");

        return (value, stylesheet) =>
        {
            var name = value.Trim();
            if (allowed.Contains(name))
                return new SlmlStyle.EnumValue(name);

            if (stylesheet && aliases.TryGetValue(name, out var canonical))
                return new SlmlStyle.EnumValue(canonical);

            throw new FormatException($"Expected one of {string.Join(", ", names)}.");
        };
    }
}
