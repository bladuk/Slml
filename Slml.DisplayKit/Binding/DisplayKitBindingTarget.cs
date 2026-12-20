using System;
using System.ComponentModel;
using System.Reflection;
using DisplayKit.Interfaces;
using Slml.Core.Binding;
using Slml.Core.Models;
using Slml.DisplayKit.Rendering;

namespace Slml.DisplayKit.Binding;

internal sealed class DisplayKitBindingTarget
{
    private readonly IDisplayElement _element;
    private readonly SlmlStyle _style;
    private readonly PropertyApplicator _property;
    private object? _lastValue;

    public DisplayKitBindingTarget(IDisplayElement element, SlmlStyle style, PropertyApplicator property, object? value)
    {
        _element = element;
        _style = style;
        _property = property;
        _lastValue = value;
    }

    public object? Evaluate(BindingContext context, Action<INotifyPropertyChanged, string>? observe) =>
        Evaluate(_style, _property, context, observe);

    public static object? Evaluate(SlmlStyle style, PropertyApplicator property, BindingContext context, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (!style.IsBound)
            return property.ConvertValue(style.Literal, format: null);

        var binding = style.Binding;
        var template = style.ContentTemplate;

        try
        {
            return property.ConvertValue(binding is not null ? binding.Resolve(context, observe) : template?.Resolve(context, observe), binding?.Format);
        }
        catch (Exception error)
        {
            var cause = error is TargetInvocationException { InnerException: { } inner } ? inner : error;
            throw new InvalidOperationException($"{style.Location} Binding '{binding?.Path ?? template?.Text}' failed. {cause.Message}", cause);
        }
    }

    public void ApplyIfChanged(object? value)
    {
        if (!_property.CanApply(value) || Equals(_lastValue, value))
            return;

        _property.Apply(_element, value);
        _lastValue = value;
    }
}
