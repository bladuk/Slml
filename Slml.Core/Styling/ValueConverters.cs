using System;
using System.Globalization;
using Slml.Core.Models;

namespace Slml.Core.Styling;

/// <summary>Converts literals and scalar model values without engine dependencies.</summary>
public static class ValueConverters
{
    private static readonly CultureInfo InvariantCulture = CultureInfo.InvariantCulture;

    public static int ReadInt32(string text)
    {
        if (int.TryParse(text, NumberStyles.Integer, InvariantCulture, out var number))
            return number;

        throw new FormatException("Expected a 32-bit integer.");
    }

    public static string? ReadText(object? value, string? format = null)
    {
        if (value is null)
            return null;

        var text = (value, format) switch
        {
            (string literal, null) => literal,
            (bool flag, null) => flag.ToString(),
            (char character, null) => character.ToString(),
            (IFormattable scalar, _) => scalar.ToString(format, InvariantCulture),
            (_, null) => throw new FormatException("Expected text or a scalar that supports invariant formatting."),
            _ => throw new FormatException("A formatted binding requires a scalar that implements IFormattable."),
        };

        return string.IsNullOrEmpty(text) ? null : text;
    }

    public static float ReadNumber(object value)
    {
        if (value is string text && float.TryParse(text, NumberStyles.Float, InvariantCulture, out var number)
            && !float.IsNaN(number) && !float.IsInfinity(number))
            return number;

        if (value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)
        {
            number = Convert.ToSingle(value, InvariantCulture);
            if (!float.IsNaN(number) && !float.IsInfinity(number))
                return number;
        }

        throw new FormatException("Expected a finite number in invariant culture.");
    }

    public static SlmlStyle.Length ReadLength(object value)
    {
        if (value is SlmlStyle.Length length)
            return length;

        if (value is string text)
        {
            text = text.Trim();
            if (text.EndsWith("%", StringComparison.Ordinal))
                return new SlmlStyle.Length(ReadNumber(text.Substring(0, text.Length - 1)), isPercent: true);

            if (text.EndsWith("px", StringComparison.Ordinal))
                value = text.Substring(0, text.Length - 2);
        }

        return new SlmlStyle.Length(ReadNumber(value), isPercent: false);
    }

    public static SlmlStyle.Color ReadColor(object value)
    {
        if (value is SlmlStyle.Color color)
            return color;

        if (value is string text)
        {
            text = text.Trim();
            if (text.Length is 7 or 9 && text[0] == '#'
                && uint.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, InvariantCulture, out var rgba))
            {
                return new SlmlStyle.Color(text.Length == 7 ? (rgba << 8) | 0xFF : rgba);
            }
        }

        throw new FormatException("Expected a color in #RRGGBB or #RRGGBBAA format.");
    }
}
