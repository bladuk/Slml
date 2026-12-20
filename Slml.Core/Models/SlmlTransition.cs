namespace Slml.Core.Models;

/// <summary>A transition rule for a concrete style property or all interpolable properties.</summary>
public readonly struct SlmlTransition
{
    internal SlmlTransition(string property, SlmlTransitionTiming timing)
    {
        Property = property;
        Timing = timing;
    }

    /// <summary>The canonical SLML style name, or <c>all</c>.</summary>
    public string Property { get; }

    public SlmlTransitionTiming Timing { get; }
}
