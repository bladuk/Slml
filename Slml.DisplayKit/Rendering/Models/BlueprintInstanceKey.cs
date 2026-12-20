using System;

namespace Slml.DisplayKit.Rendering.Models;

internal readonly struct BlueprintInstanceKey(int blueprintIndex, IterationPath? path) : IEquatable<BlueprintInstanceKey>
{
    public int BlueprintIndex { get; } = blueprintIndex;

    public IterationPath? Path { get; } = path;

    public BlueprintInstanceKey ForAnimation() => new(BlueprintIndex, Path?.AnimationPath);

    public bool Equals(BlueprintInstanceKey other) => BlueprintIndex == other.BlueprintIndex && Equals(Path, other.Path);

    public override bool Equals(object? obj) => obj is BlueprintInstanceKey key && Equals(key);

    public override int GetHashCode() => unchecked(BlueprintIndex * 397 ^ (Path?.GetHashCode() ?? 0));
}