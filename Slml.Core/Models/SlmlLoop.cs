using Slml.Core.Binding;

namespace Slml.Core.Models;

/// <summary>An immutable sl-for directive. The source is resolved in the enclosing scope.</summary>
public sealed class SlmlLoop
{
    internal SlmlLoop(string itemAlias, string? indexAlias, BindingExpression source, string location, SlmlLoop? enclosingLoop)
    {
        ItemAlias = itemAlias;
        IndexAlias = indexAlias;
        Source = source;
        Location = location;
        EnclosingLoop = enclosingLoop;
    }

    public string ItemAlias { get; }

    public string? IndexAlias { get; }

    public BindingExpression Source { get; }

    public string Location { get; }

    internal SlmlLoop? EnclosingLoop { get; }
}
