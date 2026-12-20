using System;
using Slml.Core.Models;

namespace Slml.DisplayKit.Rendering.Models;

internal readonly struct Animation(object? from, object? to, object? target, TimeSpan started, SlmlTransitionTiming timing)
{
    public object? From { get; } = from;
    
    public object? To { get; } = to;
    
    public object? Target { get; } = target;
    
    public TimeSpan Started { get; } = started;
    
    public SlmlTransitionTiming Timing { get; } = timing;
}