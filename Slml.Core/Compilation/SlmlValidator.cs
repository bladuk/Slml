using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using Slml.Core.Models;
using Slml.Core.Parsing;
using Slml.Core.Styling;

namespace Slml.Core.Compilation;

internal static class SlmlValidator
{
    private const int MaxElementDepth = 128;

    public static SlmlElementType ReadElementType(XElement element, string source, int depth)
    {
        ValidateDepth(source, element, depth);

        return element.Name.ToString() switch
        {
            "Canvas" when depth == 1 => SlmlElementType.Canvas,
            "Element" when depth > 1 => SlmlElementType.Element,
            "Text" when depth > 1 => SlmlElementType.Text,
            _ when depth == 1 => throw Error(source, element, "The root must be Canvas."),
            _ => throw Error(source, element, $"Unsupported child element '{element.Name}'."),
        };
    }

    public static void ValidateDepth(string source, XObject node, int depth)
    {
        if (depth > MaxElementDepth)
            throw Error(source, node, $"SLML supports up to {MaxElementDepth} nested elements.");
    }

    public static string? ReadId(XElement element, string source, HashSet<string> ids)
    {
        if (element.Attribute("Id") is not { } attribute)
            return null;

        if (attribute.Value.Length == 0)
            throw Error(source, attribute, "Id must be a nonempty XML name without a namespace prefix.");

        try
        {
            XmlConvert.VerifyNCName(attribute.Value);
        }
        catch (XmlException error)
        {
            throw Error(source, attribute, "Id must be a nonempty XML name without a namespace prefix.", error);
        }

        if (!ids.Add(attribute.Value))
            throw Error(source, attribute, $"Duplicate element Id '{attribute.Value}'.");

        return attribute.Value;
    }

    public static bool IsCanvasSetting(string name) => name is "DefaultVisibility" or "SortOrder";

    public static void ValidateProperty(XElement element, XAttribute attribute, SlmlElementType type, string source)
    {
        var name = attribute.Name.ToString();
        if (name == "Display.Display" && type == SlmlElementType.Canvas)
            throw Error(source, attribute, "Use DefaultVisibility on Canvas.");

        if (!StyleParser.IsKnown(name) || (name == "Content" && type != SlmlElementType.Text)
            || (IsCanvasSetting(name) && type != SlmlElementType.Canvas))
            throw Error(source, attribute, $"Attribute '{name}' is unsupported on '{element.Name}'.");

        var shorthand = GetBorderShorthand(name);
        if (shorthand is not null && element.Attribute(shorthand) is not null)
            throw Error(source, attribute, $"Attribute '{name}' overlaps with '{shorthand}'. Choose the shorthand or individual properties.");
    }

    public static SlmlParseException Error(string source, XObject node, string message, Exception? innerException = null)
    {
        var (line, column) = SlmlParser.GetLocation(node);
        return new SlmlParseException(source, line, column, message, innerException);
    }

    private static string? GetBorderShorthand(string name)
    {
        if (!name.StartsWith("Border.", StringComparison.Ordinal) || name is "Border.Color" or "Border.Width" or "Border.Radius")
            return null;

        if (name.EndsWith("Color", StringComparison.Ordinal))
            return "Border.Color";

        return name.EndsWith("Width", StringComparison.Ordinal) ? "Border.Width" : "Border.Radius";
    }
}
