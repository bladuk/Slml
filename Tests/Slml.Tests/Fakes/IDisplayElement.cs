using System.Collections.Generic;
using DisplayKit.Elements;

namespace DisplayKit.Interfaces;

public interface IDisplayElement
{
    Dictionary<string, object?> Values { get; }

    List<IDisplayElement> Children { get; }

    DisplayCanvas? Root { get; }
}
