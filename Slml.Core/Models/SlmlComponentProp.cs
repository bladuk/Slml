using System;
using System.Globalization;

namespace Slml.Core.Models;

internal sealed class SlmlComponentProp(string name, Type type, bool required, object? defaultValue)
{
    public string Name { get; } = name;

    public Type Type { get; } = type;

    public bool Required { get; } = required;

    public object? DefaultValue { get; } = defaultValue;

    public static object ParseLiteral(Type type, string value)
    {
        if (value.StartsWith("{}", StringComparison.Ordinal))
            value = value.Substring(2);
        else if (value.StartsWith("{", StringComparison.Ordinal))
            throw new FormatException("Expected a literal. Prefix the value with {} for literal braces.");

        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (target == typeof(string))
            return value;
        if (target.IsEnum && Enum.IsDefined(target, value))
            return Enum.Parse(target, value);
        if (target.IsEnum)
            throw new FormatException($"Expected an exact member name of '{target}'.");
        if (target.IsPrimitive && target != typeof(IntPtr) && target != typeof(UIntPtr) || target == typeof(decimal))
            return Convert.ChangeType(value, target, CultureInfo.InvariantCulture);

        throw new FormatException($"Prop type '{type}' requires a whole-value binding.");
    }

    public bool Accepts(object? value)
    {
        var underlying = Nullable.GetUnderlyingType(Type);
        return value is null ? !Type.IsValueType || underlying is not null : (underlying ?? Type).IsInstanceOfType(value);
    }
}
