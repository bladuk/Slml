using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;

namespace Slml.Core.Parsing;

internal sealed class SlmlAttributeEscapes
{
    private readonly Dictionary<int, List<(int Column, int Added)>> _expansionsByLine = new();

    public (int Line, int Column) FirstEscape { get; private set; }

    public string Escape(string markup)
    {
        StringBuilder? escaped = null;
        var copied = 0;
        var line = 1;
        var lineStart = 0;
        var insideTag = false;
        var quote = '\0';

        for (var position = 0; position < markup.Length; position++)
        {
            var character = markup[position];
            if (quote != '\0')
            {
                if (character == quote)
                {
                    quote = '\0';
                    continue;
                }

                var entity = character switch
                {
                    '<' => "&lt;",
                    '&' when !StartsEntityReference(markup, position + 1) => "&amp;",
                    _ => null,
                };
                if (entity is null)
                    continue;

                for (var index = copied; index < position; index++)
                {
                    if (markup[index] == '\n' || markup[index] == '\r' && markup[index + 1] != '\n')
                    {
                        line++;
                        lineStart = index + 1;
                    }
                }

                var column = position - lineStart + 1;
                if (escaped is null)
                {
                    FirstEscape = (line, column);
                    escaped = new StringBuilder(markup.Length);
                }

                escaped.Append(markup, copied, position - copied);
                escaped.Append(entity);

                if (!_expansionsByLine.TryGetValue(line, out var expansions))
                {
                    expansions = new List<(int Column, int Added)>();
                    _expansionsByLine.Add(line, expansions);
                }

                var previousAdded = expansions.Count == 0 ? 0 : expansions[expansions.Count - 1].Added;
                expansions.Add((column + previousAdded, previousAdded + entity.Length - 1));
                copied = position + 1;
                continue;
            }

            if (insideTag)
            {
                if (character is '"' or '\'')
                    quote = character;
                else if (character == '>')
                    insideTag = false;

                continue;
            }

            if (character != '<' || position + 1 == markup.Length)
                continue;

            switch (markup[position + 1])
            {
                case '/':
                    continue;
                case '?':
                    position = SkipUntil(markup, position + 2, "?>");
                    break;
                case '!' when StartsWith(markup, position, "<!--"):
                    position = SkipUntil(markup, position + 4, "-->");
                    break;
                case '!' when StartsWith(markup, position, "<![CDATA["):
                    position = SkipUntil(markup, position + 9, "]]>");
                    break;
                case '!':
                    position = markup.Length;
                    break;
                default:
                    insideTag = true;
                    break;
            }
        }

        return escaped?.Append(markup, copied, markup.Length - copied).ToString() ?? markup;
    }

    public int GetSourceColumn(int line, int column)
    {
        if (!_expansionsByLine.TryGetValue(line, out var expansions))
            return column;

        var low = 0;
        var high = expansions.Count;

        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (expansions[middle].Column < column)
                low = middle + 1;
            else
                high = middle;
        }

        if (low == 0)
            return column;
        
        var (start, added) = expansions[low - 1];
        var previousAdded = low > 1 ? expansions[low - 2].Added : 0;

        return Math.Max(start - previousAdded, column - added);
    }

    private static bool StartsEntityReference(string markup, int position)
    {
        if (position == markup.Length)
            return false;
        if (markup[position] == '#')
            return true;
        if (markup[position] != ':' && !XmlConvert.IsStartNCNameChar(markup[position]))
            return false;

        do
        {
            position++;
        }
        while (position < markup.Length && (markup[position] == ':' || XmlConvert.IsNCNameChar(markup[position])));

        return position < markup.Length && markup[position] == ';';
    }

    private static bool StartsWith(string markup, int position, string prefix) =>
        string.CompareOrdinal(markup, position, prefix, 0, prefix.Length) == 0;

    private static int SkipUntil(string markup, int position, string terminator)
    {
        var end = markup.IndexOf(terminator, position, StringComparison.Ordinal);
        return end < 0 ? markup.Length : end + terminator.Length - 1;
    }
}
