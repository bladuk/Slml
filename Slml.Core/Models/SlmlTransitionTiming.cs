using System;

namespace Slml.Core.Models;

/// <summary>The duration and easing of a style transition or lifecycle fade.</summary>
public readonly struct SlmlTransitionTiming
{
    internal SlmlTransitionTiming(TimeSpan duration, SlmlEasing easing)
    {
        Duration = duration;
        Easing = easing;
    }

    public TimeSpan Duration { get; }

    public SlmlEasing Easing { get; }
}
