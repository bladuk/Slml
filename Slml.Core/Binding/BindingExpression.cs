using System;
using System.ComponentModel;
using Slml.Core.Models;

namespace Slml.Core.Binding;

/// <summary>A compiled one-way path through readable public instance properties.</summary>
public sealed class BindingExpression
{
    private const string BindingPrefix = "{Binding ";
    private readonly string[] _segments;
    private readonly SlmlLoop? _loop;
    private readonly bool _isIndex;
    private readonly SlmlComponent? _component;

    private BindingExpression(string path, string[] segments, string? format, SlmlLoop? loop, bool isIndex, SlmlComponent? component = null)
    {
        Path = path;
        _segments = segments;
        Format = format;
        _loop = loop;
        _isIndex = isIndex;
        _component = component;
    }

    public string Path { get; }

    public string? Format { get; }

    public bool RequiresPlayer => _loop?.Source.RequiresPlayer ?? (_segments[0] is "Player" or "Local");

    internal static BindingExpression Parse(string expression, bool allowFormat, SlmlLoop? scope, SlmlComponent? component = null)
    {
        var doubleBraces = expression.StartsWith("{{", StringComparison.Ordinal);
        var explicitBinding = expression.StartsWith(BindingPrefix, StringComparison.Ordinal);
        var prefix = doubleBraces ? "{{" : explicitBinding ? BindingPrefix : "{";
        var suffix = doubleBraces ? "}}" : "}";
        if (expression.Length < prefix.Length + suffix.Length || !expression.StartsWith(prefix, StringComparison.Ordinal)
            || !expression.EndsWith(suffix, StringComparison.Ordinal))
            throw new FormatException("Expected {path}, {Binding Root.Property}, {{root.Property}}, or a literal escaped with {}.");

        var contents = expression.Substring(prefix.Length, expression.Length - prefix.Length - suffix.Length);
        return ParsePath(contents, scope, allowFormat, allowLowercaseRoots: !explicitBinding, component);
    }

    internal static BindingExpression ParsePath(string contents, SlmlLoop? scope, bool allowFormat = false, bool allowLowercaseRoots = true,
        SlmlComponent? component = null)
    {
        contents = contents.Trim();
        var formatSeparator = contents.IndexOf(':');
        var path = formatSeparator < 0 ? contents : contents.Substring(0, formatSeparator).TrimEnd();
        string? format = null;
        if (formatSeparator >= 0)
        {
            format = contents.Substring(formatSeparator + 1);
            if (!allowFormat || !IsStandardFormat(format))
                throw new FormatException("Text bindings accept a format letter with up to two optional precision digits, such as F2.");
        }

        var segments = path.Split('.');
        foreach (var segment in segments)
        {
            if (!IsIdentifier(segment))
                throw new FormatException("A binding path must contain dot-separated property names or an in-scope loop alias.");
        }

        for (var loop = scope; loop is not null; loop = loop.EnclosingLoop)
        {
            if (segments[0] == loop.ItemAlias)
                return new BindingExpression(path, segments, format, loop, isIndex: false);
            if (segments[0] == loop.IndexAlias)
                return new BindingExpression(path, segments, format, loop, isIndex: true);
        }

        if (segments[0] == "Props" || allowLowercaseRoots && segments[0] == "props" && component is not null)
        {
            if (component is null)
                throw new FormatException("Props is only available inside a component definition.");
            if (segments.Length < 2 || !component.Declares(segments[1]))
                throw new FormatException("A Props path must name a declared prop.");

            return new BindingExpression(path, segments, format, loop: null, isIndex: false, component);
        }

        if (allowLowercaseRoots)
        {
            segments[0] = segments[0] switch
            {
                "global" => "Global",
                "player" => "Player",
                "local" => "Local",
                _ => segments[0],
            };
        }

        if (segments[0] is not ("Global" or "Player" or "Local"))
            throw new FormatException($"Unknown binding root or loop alias '{segments[0]}'.");

        if (segments.Length < 2)
            throw new FormatException("A binding path must name at least one property after its root.");

        return new BindingExpression(path, segments, format, loop: null, isIndex: false);
    }

    /// <summary>Reads the path and reports the notifying sources encountered before reading their properties.</summary>
    public object? Resolve(BindingContext context, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        object? value = _component is not null ? context.GetPropValue(_component, _segments[1])
            : _loop is not null ? context.GetLoopValue(_loop, _isIndex) : _segments[0] switch
        {
            "Global" => context.Global,
            "Player" => context.Player,
            "Local" => context.Local,
            _ => throw new InvalidOperationException("Unknown binding root."),
        };

        for (var index = _component is null ? 1 : 2; index < _segments.Length && value is not null; index++)
        {
            var name = _segments[index];
            var property = context.GetProperty(value.GetType(), name);
            if (value is INotifyPropertyChanged source)
                observe?.Invoke(source, name);

            value = property.GetValue(value);
        }

        return value;
    }

    private static bool IsStandardFormat(string format)
    {
        if (format.Length is < 1 or > 3 || format[0] is not (>= 'A' and <= 'Z' or >= 'a' and <= 'z'))
            return false;

        for (var index = 1; index < format.Length; index++)
        {
            if (format[index] is < '0' or > '9')
                return false;
        }

        return true;
    }

    internal static bool IsIdentifier(string name)
    {
        if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_'))
            return false;

        foreach (var character in name)
        {
            if (!(char.IsLetterOrDigit(character) || character == '_'))
                return false;
        }

        return true;
    }
}
