using System;
using Slml.Components;

namespace Slml.DisplayKit.Runtime.Models;

internal readonly struct ToastNotification(string message, string? title, AlertTone tone, TimeSpan duration, string alignment, string justification)
{
    public string Message { get; } = message;
    
    public string? Title { get; } = title;
    
    public AlertTone Tone { get; } = tone;
    
    public TimeSpan Duration { get; } = duration;
    
    public string Alignment { get; } = alignment;
    
    public string Justification { get; } = justification;
}