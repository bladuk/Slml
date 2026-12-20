using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using Slml.Core.Binding;

namespace Slml.Core.Models;

/// <summary>Compiled prop inputs for one authored component invocation.</summary>
public sealed class SlmlComponent
{
    private readonly (SlmlComponentProp Prop, BindingExpression? Binding, object? Literal, string Location)[] _inputs;

    internal SlmlComponent((SlmlComponentProp Prop, BindingExpression? Binding, object? Literal, string Location)[] inputs)
    {
        _inputs = inputs;
        FirstPlayerPropLocation = inputs.FirstOrDefault(input => input.Binding?.RequiresPlayer == true).Location;
    }

    internal string? FirstPlayerPropLocation { get; }

    internal bool Declares(string name) => Array.Exists(_inputs, input => input.Prop.Name == name);

    /// <summary>Evaluates and validates prop inputs in the caller scope and returns the component scope.</summary>
    public BindingContext CreateContext(BindingContext caller, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (caller is null)
            throw new ArgumentNullException(nameof(caller));

        var values = new Dictionary<string, object?>(_inputs.Length, StringComparer.Ordinal);

        foreach (var (prop, binding, literal, location) in _inputs)
        {
            var value = literal;
            if (binding is not null)
            {
                try
                {
                    value = binding.Resolve(caller, observe);

                    if (!prop.Accepts(value))
                        throw new FormatException($"Expected '{prop.Type}', got '{value?.GetType().ToString() ?? "null"}'.");
                }
                catch (Exception error)
                {
                    var cause = error is TargetInvocationException { InnerException: { } inner } ? inner : error;
                    throw new InvalidOperationException($"{location} Prop '{prop.Name}' binding '{binding.Path}' failed. {cause.Message}", cause);
                }
            }

            values.Add(prop.Name, value);
        }

        return caller.WithComponent(this, values);
    }
}
