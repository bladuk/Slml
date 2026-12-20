using System.Collections.Generic;
using Slml.Core.Binding;
using Slml.Core.Styling;

namespace Slml.Core.Models;

/// <summary>A compiled literal, binding, or text template for an SLML property.</summary>
public sealed class SlmlStyle
{
    internal SlmlStyle(string name, object? literal, BindingExpression? binding, string location, TextTemplateExpression? contentTemplate = null)
    {
        Name = name;
        Literal = literal;
        Binding = binding;
        Location = location;
        ContentTemplate = contentTemplate;
        ExpandedNames = SlssPropertyRegistry.GetBorderFields(name);
    }

    public string Name { get; }

    /// <summary>The concrete fields for a border shorthand, or null for a single setter.</summary>
    public IReadOnlyList<string>? ExpandedNames { get; }

    public object? Literal { get; }

    public BindingExpression? Binding { get; }

    /// <summary>The compiled parts of mixed Content, or null for a literal or whole-value binding.</summary>
    public TextTemplateExpression? ContentTemplate { get; }

    public bool IsBound => Binding is not null || ContentTemplate is not null;

    public string Location { get; }

    public readonly struct Length(float value, bool isPercent)
    {
        public float Value { get; } = value;

        public bool IsPercent { get; } = isPercent;
    }

    public readonly struct Color(uint rgba)
    {
        public uint Rgba { get; } = rgba;
    }

    public readonly struct EnumValue(string name)
    {
        public string Name { get; } = name;
    }
}
