using System;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using Slml.Core.Models;

namespace Slml.DisplayKit.Rendering;

internal static class ElementFactory
{
    public static IDisplayElement CreateChild(SlmlElementType type, DisplayElement parent) => type switch
    {
        SlmlElementType.Element => parent.AddElement(),
        SlmlElementType.Text => parent.AddText(null),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
