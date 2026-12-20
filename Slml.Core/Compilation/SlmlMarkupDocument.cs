using System.Collections.Generic;
using System.Xml.Linq;
using Slml.Core.Models;
using Slml.Core.Styling;

namespace Slml.Core.Compilation;

internal sealed class SlmlMarkupDocument(string source, XElement root, SlssClassStyles styles,
    IReadOnlyDictionary<string, SlmlMarkupDocument> imports, SlmlComponentProp[] props, bool hasSlot)
{
    public string Source { get; } = source;

    public XElement Root { get; } = root;

    public SlssClassStyles Styles { get; } = styles;

    public IReadOnlyDictionary<string, SlmlMarkupDocument> Imports { get; } = imports;

    public SlmlComponentProp[] Props { get; } = props;

    public bool HasSlot { get; } = hasSlot;
}
