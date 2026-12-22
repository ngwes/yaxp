using System.Globalization;
using Yaxp.Core;

namespace Yaxp.Mapping;

internal sealed class EvaluationException(string message) : Exception(message);

/// <summary>An expression with + - * /, negation, parentheses, constants and aliases.</summary>
internal abstract record Expression
{
    /// <summary>The numeric value; null if an operand is missing.</summary>
    public abstract decimal? Evaluate(IReadOnlyDictionary<string, ExtractedValue> values);

    public abstract IEnumerable<string> Aliases { get; }

    /// <exception cref="FormatException">Invalid syntax.</exception>
    public static Expression Parse(string text) => new Parser(text).Parse();

    public sealed record Constant(decimal Value) : Expression
    {
        public override decimal? Evaluate(IReadOnlyDictionary<string, ExtractedValue> values) => Value;
        public override IEnumerable<string> Aliases => [];
    }

    public sealed record Alias(string Name) : Expression
    {
        public override decimal? Evaluate(IReadOnlyDictionary<string, ExtractedValue> values) =>
            Lookup(values) is { Kind: ValueKind.Text } ? throw new EvaluationException($"'{Name}' is text, not a number.") : Lookup(values).Number;

        public ExtractedValue Lookup(IReadOnlyDictionary<string, ExtractedValue> values) =>
            values.TryGetValue(Name, out var value) ? value : throw new EvaluationException($"'{Name}' is not among the extracted values.");

        public override IEnumerable<string> Aliases => [Name];
    }

    public sealed record Negate(Expression Operand) : Expression
    {
        public override decimal? Evaluate(IReadOnlyDictionary<string, ExtractedValue> values) => -Operand.Evaluate(values);
        public override IEnumerable<string> Aliases => Operand.Aliases;
    }

    public sealed record Binary(char Operator, Expression Left, Expression Right) : Expression
    {
        public override decimal? Evaluate(IReadOnlyDictionary<string, ExtractedValue> values)
        {
            var (left, right) = (Left.Evaluate(values), Right.Evaluate(values));
            if (left is not { } l || right is not { } r) return null;
            return Operator switch
            {
                '+' => l + r,
                '-' => l - r,
                '*' => l * r,
                _ => r == 0 ? throw new EvaluationException("Division by zero.") : l / r,
            };
        }

        public override IEnumerable<string> Aliases => Left.Aliases.Concat(Right.Aliases);
    }

    private sealed class Parser(string text)
    {
        private int _position;

        public Expression Parse()
        {
            var result = Sum();
            return Peek() == '\0' ? result : throw Unexpected();
        }

        private Expression Sum()
        {
            var left = Product();
            while (Peek() is '+' or '-') left = new Binary(text[_position++], left, Product());
            return left;
        }

        private Expression Product()
        {
            var left = Unary();
            while (Peek() is '*' or '/') left = new Binary(text[_position++], left, Unary());
            return left;
        }

        private Expression Unary()
        {
            if (Peek() != '-') return Primary();
            _position++;
            return new Negate(Unary());
        }

        private Expression Primary()
        {
            var next = Peek();
            if (next == '(')
            {
                _position++;
                var inner = Sum();
                if (Peek() != ')') throw Unexpected();
                _position++;
                return inner;
            }

            if (char.IsAsciiDigit(next))
            {
                var number = Take(c => char.IsAsciiDigit(c) || c == '.');
                return decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    ? new Constant(value)
                    : throw new FormatException($"invalid number '{number}'");
            }

            if (char.IsLetter(next) || next == '_') return new Alias(Take(c => char.IsLetterOrDigit(c) || c == '_'));
            throw Unexpected();
        }

        private string Take(Func<char, bool> accept)
        {
            var start = _position;
            while (_position < text.Length && accept(text[_position])) _position++;
            return text[start.._position];
        }

        /// <summary>Skips whitespace and looks at the next character; '\0' at the end.</summary>
        private char Peek()
        {
            while (_position < text.Length && char.IsWhiteSpace(text[_position])) _position++;
            return _position < text.Length ? text[_position] : '\0';
        }

        private FormatException Unexpected() => new(_position < text.Length
            ? $"unexpected '{text[_position]}' at position {_position + 1}"
            : "incomplete expression");
    }
}
