using Xbrl.Core;

namespace Xbrl.Mapping;

public sealed record FieldError(string Container, string Field, string Message);

/// <param name="Containers">Container -> field -> value (decimal, string or null).</param>
public sealed record MappingResult(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, object?>> Containers,
    IReadOnlyList<FieldError> Errors);

/// <summary>Fills the configured containers from the extracted values. Reusable and thread-safe.</summary>
public sealed class Mapper
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, Expression>> _containers;

    /// <exception cref="XbrlConfigException">Invalid expression, or an alias missing from a profile.</exception>
    public Mapper(XbrlConfig config) => _containers = config.Mapping.ToDictionary(
        c => c.Key,
        c => (IReadOnlyDictionary<string, Expression>)c.Value.ToDictionary(f => f.Key, f => Compile($"{c.Key}.{f.Key}", f.Value, config.Profiles)));

    /// <summary>A failed field is null and listed in <see cref="MappingResult.Errors"/>; the others are still calculated.</summary>
    public MappingResult Map(IReadOnlyDictionary<string, ExtractedValue> values)
    {
        var errors = new List<FieldError>();
        var containers = _containers.ToDictionary(
            c => c.Key,
            c => (IReadOnlyDictionary<string, object?>)c.Value.ToDictionary(f => f.Key, f =>
            {
                try
                {
                    return Evaluate(f.Value, values);
                }
                catch (EvaluationException e)
                {
                    errors.Add(new FieldError(c.Key, f.Key, e.Message));
                }
                catch (OverflowException)
                {
                    errors.Add(new FieldError(c.Key, f.Key, "The result is too large."));
                }
                return null;
            }));
        return new MappingResult(containers, errors);
    }

    // An alias on its own is a 1:1 copy, which also works for text.
    private static object? Evaluate(Expression expression, IReadOnlyDictionary<string, ExtractedValue> values) =>
        expression is Expression.Alias alias && alias.Lookup(values) is { Kind: ValueKind.Text } text ? text.Text : expression.Evaluate(values);

    private static Expression Compile(string target, string text, IReadOnlyList<Profile> profiles)
    {
        Expression expression;
        try
        {
            expression = Expression.Parse(text);
        }
        catch (FormatException e)
        {
            throw new XbrlConfigException($"{target}: {e.Message} in \"{text}\".", e);
        }

        foreach (var profile in profiles)
            if (expression.Aliases.FirstOrDefault(a => !profile.Extract.ContainsKey(a)) is { } missing)
                throw new XbrlConfigException($"{target}: alias '{missing}' is missing from profile '{profile.Id}'.");
        return expression;
    }
}
