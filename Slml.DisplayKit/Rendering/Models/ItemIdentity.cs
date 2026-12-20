using System;
using System.Runtime.CompilerServices;

namespace Slml.DisplayKit.Rendering.Models;

internal readonly struct ItemIdentity(object? item) : IEquatable<ItemIdentity>
{
    private readonly object? _item = item;

    public bool Equals(ItemIdentity other) => ReferenceEquals(_item, other._item)
                                              || _item?.GetType().IsValueType == true
                                              && _item.GetType() == other._item?.GetType()
                                              && _item.Equals(other._item);

    public override bool Equals(object? obj) => obj is ItemIdentity other && Equals(other);

    public override int GetHashCode() => _item is null ? 0
        : _item.GetType().IsValueType 
            ? _item.GetHashCode() 
            : RuntimeHelpers.GetHashCode(_item);
}