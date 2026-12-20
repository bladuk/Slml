using System;
using System.IO;
using System.Text;
using Slml.Core.Styling;

namespace Slml.Core.Parsing;

internal sealed class SlssParser
{
    private readonly string _text;
    private readonly string _source;
    private readonly SlssClassStyles _styles;
    private int _offset;
    private int _line = 1;
    private int _column = 1;

    private SlssParser(string text, string source, SlssClassStyles styles)
    {
        _text = text;
        _source = source;
        _styles = styles;
    }

    private bool IsAtEnd => _offset == _text.Length;

    private char Current => IsAtEnd ? '\0' : _text[_offset];

    private char Next => _offset + 1 < _text.Length ? _text[_offset + 1] : '\0';

    private bool IsComment => Current == '/' && Next == '*';

    public static void Parse(Stream stream, string source, SlssClassStyles styles)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
        new SlssParser(reader.ReadToEnd(), source, styles).ReadRules();
    }

    public static bool IsIdentifier(string value)
    {
        if (value.Length == 0 || !IsIdentifierStart(value[0]))
            return false;

        for (var index = 1; index < value.Length; index++)
        {
            if (!IsIdentifierPart(value[index]))
                return false;
        }

        return true;
    }

    private void ReadRules()
    {
        SkipTrivia();
        while (!IsAtEnd)
        {
            Expect('.', "Expected a class selector such as '.panel'.");
            var className = ReadIdentifier("Expected a class name after '.'.");
            SkipTrivia();
            Expect('{', $"Expected '{{' after class selector '.{className}'.");
            _styles.AddClass(className);

            SkipTrivia();

            while (!Take('}'))
            {
                if (IsAtEnd)
                    throw Error($"Expected '}}' to close '.{className}'.");

                ReadDeclaration(className);
                SkipTrivia();
            }

            SkipTrivia();
        }
    }

    private void ReadDeclaration(string className)
    {
        var line = _line;
        var column = _column;
        var name = ReadIdentifier("Expected a stylesheet property name.");
        if (!SlssPropertyRegistry.TryGet(name, out var property))
            throw new SlmlParseException(_source, line, column, $"Unknown stylesheet property '{name}'.");

        SkipTrivia();
        Expect(':', $"Expected ':' after stylesheet property '{name}'.");
        SkipTrivia();
        var valueLine = _line;
        var valueColumn = _column;
        var start = _offset;
        string value;
        if (TransitionParser.IsDeclaration(property.Fields[0]))
        {
            value = ReadTransitionValue();
        }
        else
        {
            while (!IsAtEnd && !char.IsWhiteSpace(Current) && Current is not (';' or '}' or '{' or ':') && !IsComment)
                Advance();

            value = _text.Substring(start, _offset - start);
        }

        if (value.Length == 0)
            throw Error($"Expected a value for stylesheet property '{name}'.");

        object? parsed;
        try
        {
            parsed = property.Parse(value);
        }
        catch (FormatException error)
        {
            throw new SlmlParseException(_source, valueLine, valueColumn, $"Property '{name}'. Value '{value}'. {error.Message}", error);
        }

        SkipTrivia();
        if (!Take(';') && Current != '}')
            throw Error($"Expected ';' or '}}' after stylesheet property '{name}'.");

        _styles.AddDeclaration(className, property.Fields, parsed, $"{_source}, line {line}, column {column}. Class '.{className}', property '{name}'.");
    }

    private string ReadTransitionValue()
    {
        var value = new StringBuilder();
        while (!IsAtEnd && Current is not (';' or '}' or '{' or ':'))
        {
            if (IsComment)
            {
                value.Append(' ');
                SkipTrivia();
                continue;
            }

            value.Append(Current);
            Advance();
        }

        return value.ToString().Trim();
    }

    private string ReadIdentifier(string message)
    {
        if (!IsIdentifierStart(Current))
            throw Error(message);

        var start = _offset;
        Advance();
        while (IsIdentifierPart(Current))
            Advance();

        return _text.Substring(start, _offset - start);
    }

    private static bool IsIdentifierStart(char character) => character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or '_';

    private static bool IsIdentifierPart(char character) => IsIdentifierStart(character) || character is >= '0' and <= '9' or '-';

    private void SkipTrivia()
    {
        while (!IsAtEnd)
        {
            if (char.IsWhiteSpace(Current))
            {
                Advance();
                continue;
            }

            if (!IsComment)
                return;

            var line = _line;
            var column = _column;
            Advance();
            Advance();
            while (!IsAtEnd && !(Current == '*' && Next == '/'))
                Advance();

            if (IsAtEnd)
                throw new SlmlParseException(_source, line, column, "Unterminated stylesheet comment.");

            Advance();
            Advance();
        }
    }

    private void Expect(char character, string message)
    {
        if (!Take(character))
            throw Error(message);
    }

    private bool Take(char character)
    {
        if (Current != character)
            return false;

        Advance();
        return true;
    }

    private void Advance()
    {
        var character = _text[_offset++];
        switch (character)
        {
            case '\r':
                _line++;
                _column = 1;
                break;
            case '\n':
                if (_offset < 2 || _text[_offset - 2] != '\r')
                    _line++;

                _column = 1;
                break;
            default:
                _column++;
                break;
        }
    }

    private SlmlParseException Error(string message) => new(_source, _line, _column, message);
}
