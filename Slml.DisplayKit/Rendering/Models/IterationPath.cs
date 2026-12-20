using System;

namespace Slml.DisplayKit.Rendering.Models;

internal sealed class IterationPath(IterationPath? parent, int index, object? item, IterationPath? animationPath = null, int loopSite = -1) : IEquatable<IterationPath>
{
    private readonly IterationPath? _parent = parent;
    private readonly int _index = index;
    private readonly ItemIdentity _item = new(item);
    private readonly int _loopSite = loopSite;
    private readonly int _hashCode = unchecked((parent?._hashCode ?? 0) * 397 ^ index
                                                                              ^ (loopSite < 0 ? 0 : loopSite * 397 ^ new ItemIdentity(item).GetHashCode()));

    public IterationPath? AnimationPath { get; } = animationPath;

    public bool Equals(IterationPath? other) => ReferenceEquals(this, other)
                                                || other is not null && _index == other._index && _loopSite == other._loopSite
                                                && Equals(_parent, other._parent) && _item.Equals(other._item);

    public override bool Equals(object? obj) => Equals(obj as IterationPath);

    public override int GetHashCode() => _hashCode;
}