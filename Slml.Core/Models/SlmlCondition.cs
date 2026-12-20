using System;
using System.ComponentModel;
using System.Reflection;
using Slml.Core.Binding;
using Slml.Core.Conditions;

namespace Slml.Core.Models;

/// <summary>An immutable conditional directive. ChainStartIndex identifies its first branch in blueprint order.</summary>
public sealed class SlmlCondition
{
    internal SlmlCondition(SlmlConditionKind kind, ConditionExpression? expression, int chainStartIndex, string location)
    {
        Kind = kind;
        Expression = expression;
        ChainStartIndex = chainStartIndex;
        Location = location;
    }

    /// <summary>Identifies an if, else-if, or final else branch.</summary>
    public SlmlConditionKind Kind { get; }

    /// <summary>The compiled predicate, or null for an unconditional else branch.</summary>
    public ConditionExpression? Expression { get; }

    /// <summary>The index of this chain's initial sl-if node in its blueprint.</summary>
    public int ChainStartIndex { get; }

    /// <summary>The source document, line, column, and directive name used in diagnostics.</summary>
    public string Location { get; }

    /// <summary>Evaluates this branch once earlier branches have been ruled out.</summary>
    public bool Evaluate(BindingContext context, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        try
        {
            return Expression?.Evaluate(context, observe) ?? true;
        }
        catch (Exception error)
        {
            var cause = error is TargetInvocationException { InnerException: { } inner } ? inner : error;
            throw new InvalidOperationException($"{Location} Condition '{Expression?.Text}' failed. {cause.Message}", cause);
        }
    }
}
