using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using Slml.Core.Models;

namespace Slml.Core.Binding;

/// <summary>The model roots and active loop scope used to evaluate SLML bindings.</summary>
public sealed class BindingContext
{
    private readonly ConcurrentDictionary<(Type Type, string Name), PropertyInfo> _properties;
    private readonly BindingContext? _parent;
    private readonly SlmlLoop? _loop;
    private readonly object? _item;
    private readonly int _index;
    private readonly SlmlComponent? _component;
    private readonly IReadOnlyDictionary<string, object?>? _props;

    public BindingContext(object? global = null, object? player = null, object? local = null)
    {
        Global = global;
        Player = player;
        Local = local;
        _properties = new();
    }

    private BindingContext(BindingContext parent, SlmlLoop? loop = null, object? item = null, int index = 0,
        SlmlComponent? component = null, IReadOnlyDictionary<string, object?>? props = null)
    {
        Global = parent.Global;
        Player = parent.Player;
        Local = parent.Local;
        _properties = parent._properties;
        _parent = parent;
        _loop = loop;
        _item = item;
        _index = index;
        _component = component;
        _props = props;
    }

    public object? Global { get; }

    public object? Player { get; }

    public object? Local { get; }

    /// <summary>Creates a child context for one iteration, preserving the enclosing aliases and model roots.</summary>
    public BindingContext WithIteration(SlmlLoop loop, object? item, int index)
    {
        if (loop is null)
            throw new ArgumentNullException(nameof(loop));
        if (index < 0)
            throw new ArgumentOutOfRangeException(nameof(index));

        return new BindingContext(this, loop, item, index);
    }

    internal BindingContext WithComponent(SlmlComponent component, IReadOnlyDictionary<string, object?> props) =>
        new(this, component: component, props: props);

    // A projected slot can read props from its lexical owner even inside a different invocation.
    internal object? GetPropValue(SlmlComponent component, string name)
    {
        for (BindingContext? context = this; context is not null; context = context._parent)
        {
            if (ReferenceEquals(context._component, component) && context._props is { } props)
                return props[name];
        }

        throw new InvalidOperationException("A prop binding requires its component context.");
    }

    internal object? GetLoopValue(SlmlLoop loop, bool isIndex)
    {
        for (BindingContext? context = this; context is not null; context = context._parent)
        {
            if (ReferenceEquals(context._loop, loop))
                return isIndex ? context._index : context._item;
        }

        throw new InvalidOperationException("A loop binding requires its iteration context.");
    }

    internal PropertyInfo GetProperty(Type type, string name) => _properties.GetOrAdd((type, name), static member =>
    {
        var property = member.Type.GetProperty(member.Name, BindingFlags.Public | BindingFlags.Instance);
        if (property?.GetMethod?.IsPublic != true || property.GetIndexParameters().Length != 0)
            throw new MissingMemberException(member.Type.FullName, member.Name);

        return property;
    });
}
