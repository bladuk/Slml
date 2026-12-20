using System;
using Slml.Core.Models;

namespace Slml.DisplayKit.Rendering.Models;

internal sealed class StyleValue(object? value)
{
    public object? Target { get; set; } = value;
    
    public object? Displayed { get; set; } = value;
    
    public object? LastApplied { get; set; }
    
    public bool Applied { get; set; }
    
    public Animation? Animation { get; set; }

    public void Start(object? target, TimeSpan now, SlmlTransitionTiming? timing, bool fade)
    {
        var start = fade ? PropertyApplicator.OpacityForFade(Displayed) : Displayed;
        var end = fade ? PropertyApplicator.OpacityForFade(target) : target;

        if (timing is { Duration.Ticks: > 0 } transition && !Equals(start, end) && PropertyApplicator.TryInterpolate(start, end, 0, out _))
        {
            Animation = new Animation(start, end, target, now, transition);
            return;
        }

        Animation = null;
        Displayed = target;
    }

    public void Advance(TimeSpan now)
    {
        if (Animation is not { } animation)
            return;

        var elapsed = now - animation.Started;

        if (elapsed >= animation.Timing.Duration)
        {
            Displayed = animation.Target;
            Animation = null;
            return;
        }

        var progress = TransitionEasing.Evaluate(animation.Timing.Easing,
            (double)elapsed.Ticks / animation.Timing.Duration.Ticks);

        if (PropertyApplicator.TryInterpolate(animation.From, animation.To, progress, out var value))
            Displayed = value;
    }
}