using System;
using System.Collections.Generic;
using System.IO;
using Slml.Core.Models;
using Slml.Core.Parsing;

namespace Slml.Core.Styling;

internal sealed class SlssClassStyles
{
    private readonly Dictionary<string, Dictionary<string, (int Order, SlmlStyle Style)>> _classes = new(StringComparer.Ordinal);
    private int _declarationOrder;

    public bool HasStylesheets { get; private set; }

    public void Read(Stream stream, string resourceName)
    {
        SlssParser.Parse(stream, resourceName, this);
        HasStylesheets = true;
    }

    public void AddClass(string className)
    {
        if (!_classes.ContainsKey(className))
            _classes.Add(className, new Dictionary<string, (int, SlmlStyle)>(StringComparer.Ordinal));
    }

    public void AddDeclaration(string className, IEnumerable<string> fields, object? value, string location)
    {
        var declarations = _classes[className];
        var order = _declarationOrder++;
        foreach (var field in fields)
            declarations[field] = (order, new SlmlStyle(field, value, null, location));
    }

    public bool ApplyClass(string className, Dictionary<string, (int Order, SlmlStyle Style)> winners)
    {
        if (!_classes.TryGetValue(className, out var declarations))
            return false;

        foreach (var declaration in declarations)
        {
            if (!winners.TryGetValue(declaration.Key, out var current) || declaration.Value.Order > current.Order)
                winners[declaration.Key] = declaration.Value;
        }

        return true;
    }
}
