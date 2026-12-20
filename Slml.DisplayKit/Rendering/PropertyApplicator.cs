using System;
using System.Collections.Generic;
using DisplayKit.Elements;
using DisplayKit.Enums;
using DisplayKit.Interfaces;
using Slml.Core.Models;
using Slml.Core.Styling;
using UnityEngine;
using UnityEngine.UIElements;

namespace Slml.DisplayKit.Rendering;

internal sealed class PropertyApplicator
{
    private static readonly Dictionary<string, PropertyApplicator> Properties = new(StringComparer.Ordinal)
    {
        ["Content"] = new(ValueConverters.ReadText, (element, value) => ((DisplayText)element).Content = (string?)value, acceptsNull: true),
        ["DefaultVisibility"] = Create(ReadEnum<CanvasVisibility>, (element, value) => ((DisplayCanvas)element).DefaultVisibility = value),
        ["SortOrder"] = Create(value => (int)value, (element, value) => ((DisplayCanvas)element).SortOrder = value),
        ["Display.Opacity"] = Number((element, value) => element.Display.Opacity = value),
        ["Display.Display"] = EnumStyle<DisplayStyle>((element, value) => element.Display.Display = value),
        ["Display.Visibility"] = EnumStyle<Visibility>((element, value) => element.Display.Visibility = value),
        ["Display.Overflow"] = EnumStyle<Overflow>((element, value) => element.Display.Overflow = value),
        ["Position.Position"] = EnumStyle<Position>((element, value) => element.Position.Position = value),
        ["Position.Top"] = LengthStyle((element, value) => element.Position.Top = value),
        ["Position.Bottom"] = LengthStyle((element, value) => element.Position.Bottom = value),
        ["Position.Left"] = LengthStyle((element, value) => element.Position.Left = value),
        ["Position.Right"] = LengthStyle((element, value) => element.Position.Right = value),
        ["Flex.Basis"] = LengthStyle((element, value) => element.Flex.Basis = value),
        ["Flex.Shrink"] = Number((element, value) => element.Flex.Shrink = value),
        ["Flex.Grow"] = Number((element, value) => element.Flex.Grow = value),
        ["Flex.Direction"] = EnumStyle<FlexDirection>((element, value) => element.Flex.Direction = value),
        ["Flex.Wrap"] = EnumStyle<Wrap>((element, value) => element.Flex.Wrap = value),
        ["Align.AlignItems"] = EnumStyle<Align>((element, value) => element.Align.AlignItems = value),
        ["Align.JustifyContent"] = EnumStyle<Justify>((element, value) => element.Align.JustifyContent = value),
        ["Align.AlignSelf"] = EnumStyle<Align>((element, value) => element.Align.AlignSelf = value),
        ["Align.AlignContent"] = EnumStyle<Align>((element, value) => element.Align.AlignContent = value),
        ["Size.Width"] = LengthStyle((element, value) => element.Size.Width = value),
        ["Size.Height"] = LengthStyle((element, value) => element.Size.Height = value),
        ["Size.MinWidth"] = LengthStyle((element, value) => element.Size.MinWidth = value),
        ["Size.MinHeight"] = LengthStyle((element, value) => element.Size.MinHeight = value),
        ["Size.MaxWidth"] = LengthStyle((element, value) => element.Size.MaxWidth = value),
        ["Size.MaxHeight"] = LengthStyle((element, value) => element.Size.MaxHeight = value),
        ["Spacing.MarginTop"] = LengthStyle((element, value) => element.Spacing.MarginTop = value),
        ["Spacing.MarginBottom"] = LengthStyle((element, value) => element.Spacing.MarginBottom = value),
        ["Spacing.MarginLeft"] = LengthStyle((element, value) => element.Spacing.MarginLeft = value),
        ["Spacing.MarginRight"] = LengthStyle((element, value) => element.Spacing.MarginRight = value),
        ["Spacing.PaddingTop"] = LengthStyle((element, value) => element.Spacing.PaddingTop = value),
        ["Spacing.PaddingBottom"] = LengthStyle((element, value) => element.Spacing.PaddingBottom = value),
        ["Spacing.PaddingLeft"] = LengthStyle((element, value) => element.Spacing.PaddingLeft = value),
        ["Spacing.PaddingRight"] = LengthStyle((element, value) => element.Spacing.PaddingRight = value),
        ["Background.Color"] = ColorStyle((element, value) => element.Background.Color = value),
        ["Border.Color"] = ColorStyle((element, value) => element.Border.Color = value),
        ["Border.TopColor"] = ColorStyle((element, value) => element.Border.TopColor = value),
        ["Border.BottomColor"] = ColorStyle((element, value) => element.Border.BottomColor = value),
        ["Border.LeftColor"] = ColorStyle((element, value) => element.Border.LeftColor = value),
        ["Border.RightColor"] = ColorStyle((element, value) => element.Border.RightColor = value),
        ["Border.Width"] = Number((element, value) => element.Border.Width = value),
        ["Border.TopWidth"] = Number((element, value) => element.Border.TopWidth = value),
        ["Border.BottomWidth"] = Number((element, value) => element.Border.BottomWidth = value),
        ["Border.LeftWidth"] = Number((element, value) => element.Border.LeftWidth = value),
        ["Border.RightWidth"] = Number((element, value) => element.Border.RightWidth = value),
        ["Border.Radius"] = LengthStyle((element, value) => element.Border.Radius = value),
        ["Border.TopLeftRadius"] = LengthStyle((element, value) => element.Border.TopLeftRadius = value),
        ["Border.TopRightRadius"] = LengthStyle((element, value) => element.Border.TopRightRadius = value),
        ["Border.BottomLeftRadius"] = LengthStyle((element, value) => element.Border.BottomLeftRadius = value),
        ["Border.BottomRightRadius"] = LengthStyle((element, value) => element.Border.BottomRightRadius = value),
        ["Text.Font"] = Create(ReadEnum<FontType>, (element, value) => element.Text.Font = value),
        ["Text.FontStyle"] = EnumStyle<FontStyle>((element, value) => element.Text.FontStyle = value),
        ["Text.Align"] = EnumStyle<TextAnchor>((element, value) => element.Text.Align = value),
        ["Text.Wrap"] = EnumStyle<WhiteSpace>((element, value) => element.Text.Wrap = value),
        ["Text.Overflow"] = EnumStyle<TextOverflow>((element, value) => element.Text.Overflow = value),
        ["Text.FontSize"] = LengthStyle((element, value) => element.Text.FontSize = value),
        ["Text.LetterSpacing"] = LengthStyle((element, value) => element.Text.LetterSpacing = value),
        ["Text.WordSpacing"] = LengthStyle((element, value) => element.Text.WordSpacing = value),
        ["Text.ParagraphSpacing"] = LengthStyle((element, value) => element.Text.ParagraphSpacing = value),
        ["Text.OutlineWidth"] = Number((element, value) => element.Text.OutlineWidth = value),
        ["Text.Color"] = ColorStyle((element, value) => element.Text.Color = value),
        ["Text.OutlineColor"] = ColorStyle((element, value) => element.Text.OutlineColor = value),
    };

    private readonly Func<object?, string?, object?> _convert;
    private readonly Action<IDisplayElement, object?> _apply;
    private readonly bool _acceptsNull;

    public static object DefaultOpacity { get; } = new StyleFloat(StyleKeyword.Null);

    public static object ZeroOpacity { get; } = new StyleFloat(0f);

    private PropertyApplicator(Func<object?, string?, object?> convert, Action<IDisplayElement, object?> apply, bool acceptsNull = false)
    {
        _convert = convert;
        _apply = apply;
        _acceptsNull = acceptsNull;
    }

    public static PropertyApplicator For(string name) => Properties[name];

    public object? ConvertValue(object? value, string? format) => _convert(value, format);

    public bool CanApply(object? value) => value is not null || _acceptsNull;

    public void Apply(IDisplayElement element, object? value) => _apply(element, value);

    public static object OpacityForFade(object? value) =>
        value is StyleFloat { keyword: StyleKeyword.Undefined } opacity && IsFinite(opacity.value)
            ? opacity
            : new StyleFloat(1f);

    public static bool TryInterpolate(object? from, object? to, double progress, out object? value)
    {
        value = (from, to) switch
        {
            (StyleFloat { keyword: StyleKeyword.Undefined } start, StyleFloat { keyword: StyleKeyword.Undefined } end)
                when IsFinite(start.value) && IsFinite(end.value) =>
                new StyleFloat(TransitionEasing.Lerp(start.value, end.value, progress)),
            (StyleLength { keyword: StyleKeyword.Undefined } start, StyleLength { keyword: StyleKeyword.Undefined } end)
                when start.value.unit == end.value.unit && IsFinite(start.value.value) && IsFinite(end.value.value) =>
                new StyleLength(new Length(TransitionEasing.Lerp(start.value.value, end.value.value, progress), start.value.unit)),
            (StyleColor { keyword: StyleKeyword.Undefined } start, StyleColor { keyword: StyleKeyword.Undefined } end)
                when IsFiniteColor(start.value) && IsFiniteColor(end.value) =>
                new StyleColor(new Color(
                    TransitionEasing.Lerp(start.value.r, end.value.r, progress),
                    TransitionEasing.Lerp(start.value.g, end.value.g, progress),
                    TransitionEasing.Lerp(start.value.b, end.value.b, progress),
                    TransitionEasing.Lerp(start.value.a, end.value.a, progress))),
            _ => null,
        };

        return value is not null;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static bool IsFiniteColor(Color color) =>
        IsFinite(color.r) && IsFinite(color.g) && IsFinite(color.b) && IsFinite(color.a);

    private static PropertyApplicator Create<T>(Func<object, T> convert, Action<IDisplayElement, T> apply) where T : struct =>
        new((value, _) => value is null ? null : convert(value),
            (element, value) => apply(element, (T)(value ?? throw new ArgumentNullException(nameof(value)))));

    private static PropertyApplicator Number(Action<IDisplayElement, StyleFloat> apply) =>
        Create(value => value is StyleFloat style ? style : new StyleFloat(ValueConverters.ReadNumber(value)), apply);

    private static PropertyApplicator LengthStyle(Action<IDisplayElement, StyleLength> apply) =>
        Create(value => value is StyleLength style ? style : new StyleLength(ReadLength(value)), apply);

    private static PropertyApplicator ColorStyle(Action<IDisplayElement, StyleColor> apply) =>
        Create(value => value is StyleColor style ? style : new StyleColor(ReadColor(value)), apply);

    private static PropertyApplicator EnumStyle<T>(Action<IDisplayElement, StyleEnum<T>> apply) where T : struct, Enum =>
        Create(value => value is StyleEnum<T> style ? style : new StyleEnum<T>(ReadEnum<T>(value)), apply);

    private static T ReadEnum<T>(object value) where T : struct, Enum
    {
        if (value is T typed && Enum.IsDefined(typeof(T), typed))
            return typed;

        var name = value switch
        {
            SlmlStyle.EnumValue literal => literal.Name,
            string bound => bound.Trim(),
            _ => null,
        };

        if (name is not null && Enum.IsDefined(typeof(T), name))
            return (T)Enum.Parse(typeof(T), name);

        throw new FormatException($"Expected a named {typeof(T).Name} value.");
    }

    private static Length ReadLength(object value)
    {
        if (value is Length length)
            return length;

        var neutral = ValueConverters.ReadLength(value);

        return new Length(neutral.Value, neutral.IsPercent ? LengthUnit.Percent : LengthUnit.Pixel);
    }

    private static Color ReadColor(object value)
    {
        if (value is Color color)
            return color;

        if (value is Color32 colorBytes)
            return colorBytes;

        var rgba = ValueConverters.ReadColor(value).Rgba;

        return new Color(
            ((rgba >> 24) & 0xFF) / 255f,
            ((rgba >> 16) & 0xFF) / 255f,
            ((rgba >> 8) & 0xFF) / 255f,
            (rgba & 0xFF) / 255f);
    }
}
