using System;

namespace Slml.Core.Parsing;

/// <summary>Reports malformed SLML, stylesheet, or component markup.</summary>
public sealed class SlmlParseException : FormatException
{
    internal SlmlParseException(string source, int line, int column, string message, Exception? innerException = null)
        : base(line > 0 ? $"{source}, line {line}, column {column}. {message}" : $"{source}. {message}", innerException)
    {
        SourceName = source;
        Line = line;
        Column = column;
    }

    public string SourceName { get; }

    public int Line { get; }

    public int Column { get; }
}
