using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using Slml.Core.Models;
using Slml.Core.Styling;

namespace Slml.Core.Binding;

/// <summary>Compiled Content with multiple parts, at least one of which is a binding.</summary>
public sealed class TextTemplateExpression
{
    private readonly (string? Literal, BindingExpression? Binding)[] _parts;

    private TextTemplateExpression(string text, (string? Literal, BindingExpression? Binding)[] parts)
    {
        Text = text;
        _parts = parts;
        RequiresPlayer = parts.Any(part => part.Binding?.RequiresPlayer == true);
    }

    public string Text { get; }

    public bool RequiresPlayer { get; }

    /// <summary>Formats the parts using invariant text conversion. A null part contributes no text.</summary>
    public string Resolve(BindingContext context, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        var result = new StringBuilder();
        foreach (var part in _parts)
        {
            var text = part.Binding is { } binding
                ? ValueConverters.ReadText(binding.Resolve(context, observe), binding.Format)
                : part.Literal;
            result.Append(text);
        }

        return result.ToString();
    }

    internal static (BindingExpression? Binding, TextTemplateExpression? Template) Parse(string text, SlmlLoop? scope, SlmlComponent? component)
    {
        var parts = new List<(string? Literal, BindingExpression? Binding)>();
        var position = 0;
        var start = text.IndexOf('{');
        while (start >= 0)
        {
            if (start > position)
                parts.Add((text.Substring(position, start - position), null));

            var doubleBraces = start + 1 < text.Length && text[start + 1] == '{';
            var end = text.IndexOf('}', start + (doubleBraces ? 2 : 1));
            if (end < 0 || doubleBraces && (end + 1 == text.Length || text[end + 1] != '}'))
                throw new FormatException("Unclosed Content binding. Prefix the value with {} for literal braces.");

            position = end + (doubleBraces ? 2 : 1);
            var binding = BindingExpression.Parse(text.Substring(start, position - start), allowFormat: true, scope, component);
            if (start == 0 && position == text.Length)
                return (binding, null);

            parts.Add((null, binding));
            start = text.IndexOf('{', position);
        }

        if (parts.Count == 0)
            return (null, null);
        if (position < text.Length)
            parts.Add((text.Substring(position), null));

        return (null, new TextTemplateExpression(text, parts.ToArray()));
    }
}
