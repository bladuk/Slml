using System;
using System.Collections.Generic;
using System.Linq;
using DisplayKit.Interfaces;
using Slml.Core.Models;
using Slml.DisplayKit.Rendering.Models;

namespace Slml.DisplayKit.Rendering;

internal sealed class ElementTransitions
{
    private const string Opacity = "Display.Opacity";

    private readonly SlmlNode _node;
    private readonly Dictionary<string, StyleValue> _styles = new(StringComparer.Ordinal);
    private SlmlTransitionTiming? _fadeIn;
    private bool _exiting;

    public ElementTransitions(SlmlNode node, IDisplayElement element, ElementTransitions? previous)
    {
        _node = node;
        Element = element;

        if (previous is null)
            return;

        _fadeIn = previous._fadeIn;
        foreach (var entry in previous._styles)
        {
            var style = entry.Value;

            _styles.Add(entry.Key, new StyleValue(style.Target)
            {
                Displayed = style.Displayed,
                Animation = style.Animation,
            });
        }
    }

    public IDisplayElement Element { get; }

    public bool HasAnimations => _styles.Values.Any(style => style.Animation is not null);

    public bool IsFadingOut => _exiting && _styles[Opacity].Animation is not null;

    public void SetStyles(object?[]? values, TimeSpan now)
    {
        if (values is null)
            return;

        var effective = new Dictionary<string, object?>(StringComparer.Ordinal);

        for (var index = 0; index < values.Length; index++)
        {
            var style = _node.Styles[index];
            var value = values[index];

            if (!PropertyApplicator.For(style.Name).CanApply(value))
                continue;

            if (style.ExpandedNames is { } fields)
            {
                foreach (var name in fields)
                    effective[name] = value;
            }
            else
            {
                effective[style.Name] = value;
            }
        }

        foreach (var entry in effective)
        {
            if (!_styles.TryGetValue(entry.Key, out var style))
            {
                _styles.Add(entry.Key, new StyleValue(entry.Value));
                continue;
            }

            if (Equals(style.Target, entry.Value))
                continue;

            style.Target = entry.Value;
            var fade = entry.Key == Opacity ? _fadeIn : null;
            style.Start(style.Target, now, fade ?? TimingFor(entry.Key), fade: fade is not null);

            if (fade is not null && style.Animation is null)
                _fadeIn = null;
        }
    }

    public void Enter(TimeSpan now)
    {
        if (_node.EnterTransition is not { Duration.Ticks: > 0 } timing)
            return;

        var opacity = GetOpacity();

        if (Equals(PropertyApplicator.OpacityForFade(opacity.Target), PropertyApplicator.ZeroOpacity))
            return;

        opacity.Displayed = PropertyApplicator.ZeroOpacity;
        FadeIn(opacity, now, timing);
    }

    public void Exit(TimeSpan now)
    {
        if (_exiting || _node.ExitTransition is not { Duration.Ticks: > 0 } timing)
            return;

        _exiting = true;
        _fadeIn = null;

        GetOpacity().Start(PropertyApplicator.ZeroOpacity, now, timing, fade: true);
    }

    public void CancelExit(TimeSpan now)
    {
        if (!_exiting)
            return;

        _exiting = false;
        var timing = _node.EnterTransition is { Duration.Ticks: > 0 } enter ? enter : _node.ExitTransition;
        FadeIn(GetOpacity(), now, timing);
    }

    public void RestoreExit()
    {
        if (!_exiting)
            return;

        _exiting = false;

        var opacity = GetOpacity();
        opacity.Displayed = opacity.Target;
        opacity.Animation = null;
    }

    public void Advance(TimeSpan now)
    {
        foreach (var style in _styles.Values)
            style.Advance(now);

        if (_fadeIn is not null && _styles[Opacity].Animation is null)
            _fadeIn = null;
    }

    public void StopAnimations()
    {
        _fadeIn = null;

        foreach (var style in _styles.Values)
        {
            style.Animation = null;
            style.Displayed = style.Target;
        }
    }

    public void Apply(CanvasStyleUpdates updates)
    {
        foreach (var entry in _styles)
        {
            var style = entry.Value;

            if (style.Applied && Equals(style.LastApplied, style.Displayed))
                continue;

            updates.Apply(Element, entry.Key, style.Displayed);

            style.Applied = true;
            style.LastApplied = style.Displayed;
        }
    }

    private StyleValue GetOpacity()
    {
        if (!_styles.TryGetValue(Opacity, out var opacity))
        {
            opacity = new StyleValue(PropertyApplicator.DefaultOpacity);
            _styles.Add(Opacity, opacity);
        }

        return opacity;
    }

    private void FadeIn(StyleValue opacity, TimeSpan now, SlmlTransitionTiming? timing)
    {
        opacity.Start(opacity.Target, now, timing, fade: true);
        _fadeIn = opacity.Animation is null ? null : timing;
    }

    private SlmlTransitionTiming? TimingFor(string property)
    {
        for (var index = _node.Transitions.Count - 1; index >= 0; index--)
        {
            var rule = _node.Transitions[index];

            if (rule.Property == property || rule.Property == "all")
                return rule.Timing;
        }

        return null;
    }
}
