using System.Collections.Generic;

namespace Slml.DisplayKit.Rendering.Models;

internal sealed class RenderDraft(BlueprintInstanceKey[] keys, int[] parents, IReadOnlyList<BlueprintInstanceKey> iterations, Dictionary<BlueprintInstanceKey, object?[]> values, bool sameStructure)
{
    public BlueprintInstanceKey[] Keys { get; } = keys;

    public int[] Parents { get; } = parents;

    public IReadOnlyList<BlueprintInstanceKey> Iterations { get; } = iterations;

    public Dictionary<BlueprintInstanceKey, object?[]> Values { get; } = values;

    public bool SameStructure { get; } = sameStructure;
}