using System.Collections.Generic;
using DisplayKit.Interfaces;

namespace DisplayKit.Elements;

public class DisplayElement : IDisplayElement
{
    public Dictionary<string, object?> Values { get; } = new();

    public List<IDisplayElement> Children { get; } = new();

    public DisplayCanvas? Root { get; protected set; }

    public DisplayElement? Parent { get; private set; }

    public DisplayElement AddElement() => AddChild(new DisplayElement());

    public DisplayText AddText(string? text) => AddChild(new DisplayText());

    private T AddChild<T>(T child) where T : DisplayElement
    {
        child.Root = Root;
        child.Parent = this;
        Children.Add(child);
        return child;
    }
}
