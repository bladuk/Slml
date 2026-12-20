using System;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Slml.Core.Binding;
using Slml.Core.Models;

namespace Slml.Core.Conditions;

/// <summary>A compiled boolean expression over model roots and in-scope loop aliases.</summary>
public sealed class ConditionExpression
{
    private readonly Func<BindingContext, Action<INotifyPropertyChanged, string>?, object?> _evaluate;

    private ConditionExpression(string text, Func<BindingContext, Action<INotifyPropertyChanged, string>?, object?> evaluate,
        bool requiresPlayer)
    {
        Text = text;
        _evaluate = evaluate;
        RequiresPlayer = requiresPlayer;
    }

    /// <summary>The authored expression, including any binding wrapper.</summary>
    public string Text { get; }

    /// <summary>True if any operand uses Player or Local, including short-circuited operands.</summary>
    public bool RequiresPlayer { get; }

    /// <summary>Evaluates the condition, observing only the properties actually read. The result must be boolean.</summary>
    public bool Evaluate(BindingContext context, Action<INotifyPropertyChanged, string>? observe = null)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        return ReadBoolean(_evaluate(context, observe));
    }

    internal static ConditionExpression Parse(string text, SlmlLoop? scope, SlmlComponent? component)
    {
        var contents = text.Trim();
        if (contents.StartsWith("{{", StringComparison.Ordinal) && contents.EndsWith("}}", StringComparison.Ordinal))
            contents = contents.Substring(2, contents.Length - 4).Trim();
        else if (contents.StartsWith("{Binding ", StringComparison.Ordinal) && contents.EndsWith("}", StringComparison.Ordinal))
            contents = contents.Substring(9, contents.Length - 10).Trim();
        else if (contents.StartsWith("{", StringComparison.Ordinal) && !contents.StartsWith("{{", StringComparison.Ordinal))
        {
            var binding = BindingExpression.Parse(contents, allowFormat: false, scope, component);
            return new ConditionExpression(text, (context, observe) => binding.Resolve(context, observe), binding.RequiresPlayer);
        }

        var parser = new Parser(contents, scope, component);
        var evaluate = parser.ParseExpression();
        parser.RequireEnd();
        return new ConditionExpression(text, evaluate, parser.RequiresPlayer);
    }

    private static bool ReadBoolean(object? value) => value is bool boolean
        ? boolean
        : throw new FormatException("Expected a boolean value. Guard nullable paths explicitly with != null.");

    private static bool IsNumber(object value) => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static decimal ReadNumber(object value)
    {
        if (value is float single && (float.IsNaN(single) || float.IsInfinity(single))
            || value is double number && (double.IsNaN(number) || double.IsInfinity(number)))
            throw new FormatException("Expected a finite number representable as decimal.");

        return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
    }

    private static bool Compare(string operation, object? left, object? right)
    {
        if (operation is "==" or "!=")
        {
            bool equal;
            if (left is null || right is null)
                equal = left is null && right is null;
            else if (IsNumber(left) && IsNumber(right))
                equal = ReadNumber(left) == ReadNumber(right);
            else if (left is string leftText && right is string rightText)
                equal = string.Equals(leftText, rightText, StringComparison.Ordinal);
            else if (left is bool leftBoolean && right is bool rightBoolean)
                equal = leftBoolean == rightBoolean;
            else if (left is Enum leftEnum && right is string enumName)
                equal = string.Equals(Enum.GetName(leftEnum.GetType(), leftEnum), enumName, StringComparison.Ordinal);
            else if (right is Enum rightEnum && left is string otherName)
                equal = string.Equals(otherName, Enum.GetName(rightEnum.GetType(), rightEnum), StringComparison.Ordinal);
            else if (left is Enum && right.GetType() == left.GetType())
                equal = left.Equals(right);
            else
                throw new FormatException("Equality requires compatible booleans, strings, numbers, enums, or null.");

            return operation == "==" ? equal : !equal;
        }

        if (left is null || right is null || !IsNumber(left) || !IsNumber(right))
            throw new FormatException("Ordering comparisons require numeric operands.");

        var comparison = ReadNumber(left).CompareTo(ReadNumber(right));
        return operation switch
        {
            "<" => comparison < 0,
            "<=" => comparison <= 0,
            ">" => comparison > 0,
            ">=" => comparison >= 0,
            _ => throw new InvalidOperationException("Unknown comparison operator."),
        };
    }

    private sealed class Parser
    {
        private readonly string _text;
        private readonly SlmlLoop? _scope;
        private readonly SlmlComponent? _component;
        private int _position;
        private int _depth;
        private int _operations;

        public Parser(string text, SlmlLoop? scope, SlmlComponent? component)
        {
            _text = text;
            _scope = scope;
            _component = component;
        }

        public bool RequiresPlayer { get; private set; }

        public Func<BindingContext, Action<INotifyPropertyChanged, string>?, object?> ParseExpression() => ParseBinary(0);

        public void RequireEnd()
        {
            SkipWhitespace();
            if (_position != _text.Length)
                throw Error("Unexpected token.");
        }

        private Func<BindingContext, Action<INotifyPropertyChanged, string>?, object?> ParseBinary(int level)
        {
            if (level == 4)
                return ParseUnary();

            var left = ParseBinary(level + 1);
            while (ReadOperator(level) is { } operation)
            {
                if (++_operations > 256)
                    throw Error("Conditions support up to 256 operators.");

                var first = left;
                var right = ParseBinary(level + 1);
                left = operation switch
                {
                    "&&" => (context, observe) => ReadBoolean(first(context, observe)) && ReadBoolean(right(context, observe)),
                    "||" => (context, observe) => ReadBoolean(first(context, observe)) || ReadBoolean(right(context, observe)),
                    _ => (context, observe) => Compare(operation, first(context, observe), right(context, observe)),
                };
            }

            return left;
        }

        private string? ReadOperator(int level)
        {
            var operators = level switch
            {
                0 => new[] { "||" },
                1 => new[] { "&&" },
                2 => new[] { "==", "!=" },
                _ => new[] { "<=", ">=", "<", ">" },
            };
            foreach (var operation in operators)
            {
                if (Take(operation))
                    return operation;
            }

            return null;
        }

        private Func<BindingContext, Action<INotifyPropertyChanged, string>?, object?> ParseUnary()
        {
            if (++_depth > 128)
                throw Error("Conditions support up to 128 nested expressions.");

            try
            {
                if (Take("!"))
                {
                    var operand = ParseUnary();
                    return (context, observe) => !ReadBoolean(operand(context, observe));
                }

                if (Take("("))
                {
                    var operand = ParseExpression();
                    if (!Take(")"))
                        throw Error("Expected ')'.");

                    return operand;
                }

                SkipWhitespace();
                if (_position == _text.Length)
                    throw Error("Expected a value or property path.");

                var character = _text[_position];
                if (character is '\'' or '"')
                {
                    var value = ReadString();
                    return (_, _) => value;
                }

                if (char.IsDigit(character) || character is '-' or '+')
                {
                    var start = _position++;
                    while (_position < _text.Length && (char.IsDigit(_text[_position]) || _text[_position] is '.' or 'e' or 'E'
                        || (_text[_position] is '+' or '-') && (_text[_position - 1] is 'e' or 'E')))
                        _position++;

                    if (!decimal.TryParse(_text.Substring(start, _position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                        throw Error("Expected an invariant number representable as decimal.");

                    return (_, _) => number;
                }

                var tokenStart = _position;
                while (_position < _text.Length && (char.IsLetterOrDigit(_text[_position]) || _text[_position] is '_' or '.'))
                    _position++;

                if (tokenStart == _position)
                    throw Error("Expected a literal or dot-separated property path.");

                var token = _text.Substring(tokenStart, _position - tokenStart);
                if (token == "true")
                    return (_, _) => true;
                if (token == "false")
                    return (_, _) => false;
                if (token == "null")
                    return (_, _) => null;

                var binding = BindingExpression.ParsePath(token, _scope, component: _component);
                RequiresPlayer |= binding.RequiresPlayer;
                return (context, observe) => binding.Resolve(context, observe);
            }
            finally
            {
                _depth--;
            }
        }

        private string ReadString()
        {
            var quote = _text[_position++];
            var result = new StringBuilder();
            while (_position < _text.Length)
            {
                var character = _text[_position++];
                if (character == quote)
                    return result.ToString();
                if (character == '\\')
                {
                    if (_position == _text.Length)
                        break;

                    character = _text[_position++] switch
                    {
                        '\\' => '\\',
                        '\'' => '\'',
                        '"' => '"',
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        _ => throw Error("Unsupported string escape."),
                    };
                }

                result.Append(character);
            }

            throw Error("Unterminated string literal.");
        }

        private bool Take(string token)
        {
            SkipWhitespace();
            if (_text.Length - _position < token.Length || string.CompareOrdinal(_text, _position, token, 0, token.Length) != 0)
                return false;

            _position += token.Length;
            return true;
        }

        private void SkipWhitespace()
        {
            while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
                _position++;
        }

        private FormatException Error(string message) => new($"Expression position {_position + 1}. {message}");
    }
}
