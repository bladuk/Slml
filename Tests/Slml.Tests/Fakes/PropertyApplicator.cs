using System;
using DisplayKit.Interfaces;
using Slml.Core.Models;
using Slml.Core.Styling;

namespace Slml.DisplayKit.Rendering;

// Simulate the engine conversion/application boundary; compiler and lifecycle code are production sources.
internal sealed class PropertyApplicator
{
    private readonly string _name;

    private PropertyApplicator(string name)
    {
        _name = name;
    }

    public static PropertyApplicator For(string name) => new(name);

    public object? ConvertValue(object? value, string? format) => _name switch
    {
        "Content" => ValueConverters.ReadText(value, format),
        "Text.FontSize" when value is SlmlStyle.Length { IsPercent: false } pixels => pixels.Value,
        "Text.FontSize" or "Display.Opacity" => value is null ? null : ValueConverters.ReadNumber(value),
        "Size.Width" or "Size.Height" or "Border.Radius" => value is null ? null : ValueConverters.ReadLength(value),
        "Background.Color" or "Border.Color" => value is null ? null : ValueConverters.ReadColor(value),
        _ => value,
    };

    public bool CanApply(object? value) => value is not null || _name == "Content";

    public void Apply(IDisplayElement element, object? value)
    {
        element.Values[_name] = value;
        if (element.Root is { } canvas)
            canvas.StyleWrites++;
    }

    public static object DefaultOpacity { get; } = 1f;

    public static object ZeroOpacity { get; } = 0f;

    public static object OpacityForFade(object? value) => value is float opacity ? opacity : 1f;

    public static bool TryInterpolate(object? from, object? to, double progress, out object? value)
    {
        value = (from, to) switch
        {
            (float start, float end) => TransitionEasing.Lerp(start, end, progress),
            (SlmlStyle.Length start, SlmlStyle.Length end) when start.IsPercent == end.IsPercent =>
                new SlmlStyle.Length(TransitionEasing.Lerp(start.Value, end.Value, progress), start.IsPercent),
            (SlmlStyle.Color start, SlmlStyle.Color end) => new SlmlStyle.Color(
                InterpolateChannel(24, start.Rgba, end.Rgba, progress) | InterpolateChannel(16, start.Rgba, end.Rgba, progress)
                | InterpolateChannel(8, start.Rgba, end.Rgba, progress) | InterpolateChannel(0, start.Rgba, end.Rgba, progress)),
            _ => null,
        };

        return value is not null;
    }

    private static uint InterpolateChannel(int shift, uint start, uint end, double progress) =>
        (uint)Math.Round(TransitionEasing.Lerp((start >> shift) & 0xFF, (end >> shift) & 0xFF, progress)) << shift;
}
