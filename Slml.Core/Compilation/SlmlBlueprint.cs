using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Slml.Core.Binding;
using Slml.Core.Models;

namespace Slml.Core.Compilation;

/// <summary>An immutable, reusable SLML document ready for a rendering adapter.</summary>
public sealed class SlmlBlueprint
{
    internal SlmlBlueprint(SlmlNode[] nodes)
    {
        Nodes = Array.AsReadOnly(nodes);
        FirstPlayerBinding = nodes.SelectMany(node => node.Styles).FirstOrDefault(style => style.Binding?.RequiresPlayer == true);
        FirstPlayerContentTemplate = nodes.SelectMany(node => node.Styles).FirstOrDefault(style => style.ContentTemplate?.RequiresPlayer == true);
        FirstPlayerCondition = nodes.Select(node => node.Condition).FirstOrDefault(condition => condition?.Expression?.RequiresPlayer == true);
        FirstPlayerLoop = nodes.Select(node => node.Loop).FirstOrDefault(loop => loop?.Source.RequiresPlayer == true);
        HasConditions = nodes.Any(node => node.Condition is not null);
        HasLoops = nodes.Any(node => node.Loop is not null);
        HasComponents = nodes.Any(node => node.Component is not null);
        HasTransitions = nodes.Any(node => node.Transitions.Any(rule => rule.Timing.Duration > TimeSpan.Zero)
            || node.EnterTransition?.Duration > TimeSpan.Zero || node.ExitTransition?.Duration > TimeSpan.Zero);
        FirstPlayerPropLocation = nodes.Select(node => node.Component?.FirstPlayerPropLocation).FirstOrDefault(location => location is not null);
    }

    public IReadOnlyList<SlmlNode> Nodes { get; }

    public SlmlStyle? FirstPlayerBinding { get; }

    /// <summary>The first interpolated Content value that requires a personal view.</summary>
    public SlmlStyle? FirstPlayerContentTemplate { get; }

    /// <summary>The first condition that requires a personal view, even when initially inactive.</summary>
    public SlmlCondition? FirstPlayerCondition { get; }

    /// <summary>Whether this document contains any conditional directives.</summary>
    public bool HasConditions { get; }

    /// <summary>The first loop that requires a personal view, even when initially inactive.</summary>
    public SlmlLoop? FirstPlayerLoop { get; }

    /// <summary>Whether this document contains any repetition directives.</summary>
    public bool HasLoops { get; }

    /// <summary>Whether this document uses one or more reusable components.</summary>
    public bool HasComponents { get; }

    /// <summary>Whether any node declares a positive-duration transition or fade.</summary>
    public bool HasTransitions { get; }

    /// <summary>The location of the first component prop input that requires a personal view.</summary>
    public string? FirstPlayerPropLocation { get; }

    /// <summary>Returns active nodes in blueprint order for a document without loops.</summary>
    /// <exception cref="InvalidOperationException">The document has loops whose branches must be evaluated per iteration.</exception>
    public IReadOnlyList<bool> EvaluateConditions(BindingContext context, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        if (HasLoops)
            throw new InvalidOperationException("EvaluateConditions requires a blueprint without sl-for directives.");

        var active = new bool[Nodes.Count];
        var matched = new bool[Nodes.Count];
        var scopes = HasComponents ? new BindingContext[Nodes.Count] : null;

        for (var index = 0; index < Nodes.Count; index++)
        {
            var node = Nodes[index];

            if (node.ParentIndex >= 0 && !active[node.ParentIndex])
                continue;

            var scope = scopes is not null && node.ParentIndex >= 0 ? scopes[node.ParentIndex] : context;

            if (node.Condition is { } condition)
            {
                if (matched[condition.ChainStartIndex] || !condition.Evaluate(scope, observe))
                    continue;

                matched[condition.ChainStartIndex] = true;
            }

            active[index] = true;

            if (scopes is not null)
                scopes[index] = node.Component?.CreateContext(scope, observe) ?? scope;
        }

        return Array.AsReadOnly(active);
    }
}
