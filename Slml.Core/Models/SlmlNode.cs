using System;
using System.Collections.Generic;
using System.Linq;
using Slml.Core.Styling;

namespace Slml.Core.Models;

/// <summary>An element in blueprint order. The root has a parent index of -1.</summary>
public sealed class SlmlNode
{
    internal SlmlNode(SlmlElementType type, int parentIndex, string? id, SlmlStyle[] styles, SlmlCondition? condition, SlmlLoop? loop,
        SlmlComponent? component = null)
    {
        Type = type;
        ParentIndex = parentIndex;
        Id = id;
        if (styles.Any(style => TransitionParser.IsDeclaration(style.Name)))
        {
            Transitions = styles.FirstOrDefault(style => style.Name == "Transition")?.Literal as IReadOnlyList<SlmlTransition>
                ?? Array.Empty<SlmlTransition>();
            EnterTransition = (SlmlTransitionTiming?)styles.FirstOrDefault(style => style.Name == "Transition.Enter")?.Literal;
            ExitTransition = (SlmlTransitionTiming?)styles.FirstOrDefault(style => style.Name == "Transition.Exit")?.Literal;
            styles = styles.Where(style => !TransitionParser.IsDeclaration(style.Name)).ToArray();
        }

        Styles = Array.AsReadOnly(styles);
        Condition = condition;
        Loop = loop;
        Component = component;
    }

    public SlmlElementType Type { get; }

    public int ParentIndex { get; }

    public string? Id { get; }

    public IReadOnlyList<SlmlStyle> Styles { get; }

    /// <summary>Style transitions in declaration order.</summary>
    public IReadOnlyList<SlmlTransition> Transitions { get; } = Array.Empty<SlmlTransition>();

    public SlmlTransitionTiming? EnterTransition { get; }

    public SlmlTransitionTiming? ExitTransition { get; }

    /// <summary>The conditional directive, or null for an unconditional component.</summary>
    public SlmlCondition? Condition { get; }

    /// <summary>The repetition directive, or null for a component with at most one instance per parent.</summary>
    public SlmlLoop? Loop { get; }

    /// <summary>Prop inputs for a virtual component invocation, or null for other nodes.</summary>
    public SlmlComponent? Component { get; }
}
