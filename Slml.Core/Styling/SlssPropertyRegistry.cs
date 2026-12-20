using System;
using System.Collections.Generic;
using System.Linq;

namespace Slml.Core.Styling;

internal static class SlssPropertyRegistry
{
    private static readonly Dictionary<string, IReadOnlyList<string>> BorderFields = new(StringComparer.Ordinal)
    {
        ["Border.Color"] = Array.AsReadOnly(new[] { "Border.TopColor", "Border.RightColor", "Border.BottomColor", "Border.LeftColor" }),
        ["Border.Width"] = Array.AsReadOnly(new[] { "Border.TopWidth", "Border.RightWidth", "Border.BottomWidth", "Border.LeftWidth" }),
        ["Border.Radius"] = Array.AsReadOnly(new[] { "Border.TopLeftRadius", "Border.TopRightRadius", "Border.BottomRightRadius", "Border.BottomLeftRadius" }),
    };

    private static readonly Dictionary<string, (string[] Fields, Func<string, object?> Parse)> Properties = CreateProperties();

    public static bool TryGet(string name, out (string[] Fields, Func<string, object?> Parse) property) =>
        Properties.TryGetValue(name, out property);

    public static IReadOnlyList<string>? GetBorderFields(string name) =>
        BorderFields.TryGetValue(name, out var fields) ? fields : null;

    private static Dictionary<string, (string[] Fields, Func<string, object?> Parse)> CreateProperties()
    {
        var properties = new Dictionary<string, (string[], Func<string, object?>)>(StringComparer.Ordinal);

        Add("opacity", "Display.Opacity");
        Add("display", "Display.Display");
        Add("visibility", "Display.Visibility");
        Add("overflow", "Display.Overflow");

        Add("position", "Position.Position");
        Add("top", "Position.Top");
        Add("right", "Position.Right");
        Add("bottom", "Position.Bottom");
        Add("left", "Position.Left");

        Add("flex-basis", "Flex.Basis");
        Add("flex-shrink", "Flex.Shrink");
        Add("flex-grow", "Flex.Grow");
        Add("flex-direction", "Flex.Direction");
        Add("flex-wrap", "Flex.Wrap");
        Add("align-items", "Align.AlignItems");
        Add("justify-content", "Align.JustifyContent");
        Add("align-self", "Align.AlignSelf");
        Add("align-content", "Align.AlignContent");

        Add("width", "Size.Width");
        Add("height", "Size.Height");
        Add("min-width", "Size.MinWidth");
        Add("min-height", "Size.MinHeight");
        Add("max-width", "Size.MaxWidth");
        Add("max-height", "Size.MaxHeight");

        Add("margin", "Spacing.MarginTop", "Spacing.MarginRight", "Spacing.MarginBottom", "Spacing.MarginLeft");
        Add("margin-top", "Spacing.MarginTop");
        Add("margin-right", "Spacing.MarginRight");
        Add("margin-bottom", "Spacing.MarginBottom");
        Add("margin-left", "Spacing.MarginLeft");
        Add("padding", "Spacing.PaddingTop", "Spacing.PaddingRight", "Spacing.PaddingBottom", "Spacing.PaddingLeft");
        Add("padding-top", "Spacing.PaddingTop");
        Add("padding-right", "Spacing.PaddingRight");
        Add("padding-bottom", "Spacing.PaddingBottom");
        Add("padding-left", "Spacing.PaddingLeft");

        Add("background", "Background.Color");
        Add("background-color", "Background.Color");
        Add("border-color", BorderFields["Border.Color"].ToArray());
        Add("border-top-color", "Border.TopColor");
        Add("border-right-color", "Border.RightColor");
        Add("border-bottom-color", "Border.BottomColor");
        Add("border-left-color", "Border.LeftColor");
        Add("border-width", BorderFields["Border.Width"].ToArray());
        Add("border-top-width", "Border.TopWidth");
        Add("border-right-width", "Border.RightWidth");
        Add("border-bottom-width", "Border.BottomWidth");
        Add("border-left-width", "Border.LeftWidth");
        Add("border-radius", BorderFields["Border.Radius"].ToArray());
        Add("border-top-left-radius", "Border.TopLeftRadius");
        Add("border-top-right-radius", "Border.TopRightRadius");
        Add("border-bottom-right-radius", "Border.BottomRightRadius");
        Add("border-bottom-left-radius", "Border.BottomLeftRadius");

        Add("font-family", "Text.Font");
        Add("font-style", "Text.FontStyle");
        Add("text-align", "Text.Align");
        Add("white-space", "Text.Wrap");
        Add("text-overflow", "Text.Overflow");
        Add("font-size", "Text.FontSize");
        Add("letter-spacing", "Text.LetterSpacing");
        Add("word-spacing", "Text.WordSpacing");
        Add("paragraph-spacing", "Text.ParagraphSpacing");
        Add("text-outline-width", "Text.OutlineWidth");
        Add("color", "Text.Color");
        Add("text-outline-color", "Text.OutlineColor");

        Add("transition", "Transition");
        Add("transition-enter", "Transition.Enter");
        Add("transition-exit", "Transition.Exit");

        return properties;

        void Add(string name, params string[] fields)
        {
            var parserKey = fields[0];
            properties.Add(name, (fields, value => StyleParser.ParseStylesheetLiteral(parserKey, value)));
        }
    }
}
