using System.Globalization;
using Xbrl.Core;

namespace Xbrl.Mapping.Tests;

public class MapperTests
{
    private static readonly Dictionary<string, ExtractedValue> Values = new()
    {
        ["a"] = ExtractedValue.OfNumber(10m),
        ["b"] = ExtractedValue.OfNumber(4m),
        ["zero"] = ExtractedValue.OfNumber(0m),
        ["missing"] = ExtractedValue.OfNumber(null),
        ["name"] = ExtractedValue.OfText("ACME"),
    };

    private static Mapper Mapper(string expression, params string[][] aliasesPerProfile)
    {
        if (aliasesPerProfile.Length == 0) aliasesPerProfile = [[.. Values.Keys]];
        return new Mapper(new XbrlConfig
        {
            Profiles = [.. aliasesPerProfile.Select((aliases, i) => new Profile
            {
                Id = $"p{i}",
                Match = new() { DocumentType = "d" },
                Extract = aliases.ToDictionary(x => x, _ => new ExtractRule { Concept = "t:C", Type = ValueKind.Number }),
            })],
            Mapping = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["C"] = new Dictionary<string, string> { ["f"] = expression } },
        });
    }

    private static object? Eval(string expression)
    {
        var result = Mapper(expression).Map(Values);
        Assert.Empty(result.Errors);
        return result.Containers["C"]["f"];
    }

    [Theory]
    [InlineData("a", "10")]
    [InlineData("a + b * 2", "18")]
    [InlineData("(a + b) * 2", "28")]
    [InlineData("a - b - 1", "5")]
    [InlineData("a / b / 2", "1.25")]
    [InlineData("-a + b", "-6")]
    [InlineData("a * -b", "-40")]
    [InlineData("a*0.1", "1")]
    public void Evaluates_algebra(string expression, string expected) =>
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), Eval(expression));

    [Fact]
    public void Copies_text_one_to_one() => Assert.Equal("ACME", Eval("name"));

    [Theory]
    [InlineData("missing")]
    [InlineData("a + missing")]
    [InlineData("missing / zero")]
    public void Missing_value_gives_null(string expression) => Assert.Null(Eval(expression));

    [Theory]
    [InlineData("a / zero", "zero")]
    [InlineData("a + name", "name")]
    [InlineData("-name", "name")]
    [InlineData("a * 79228162514264337593543950335", "large")]
    public void Evaluation_errors_are_reported_per_field(string expression, string expected)
    {
        var result = Mapper(expression).Map(Values);
        var error = Assert.Single(result.Errors);
        Assert.Equal(("C", "f"), (error.Container, error.Field));
        Assert.Contains(expected, error.Message);
        Assert.Null(result.Containers["C"]["f"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a +")]
    [InlineData("(a")]
    [InlineData("a)")]
    [InlineData("a b")]
    [InlineData("a $ b")]
    [InlineData("1.2.3")]
    public void Invalid_syntax_fails_at_construction(string expression)
    {
        var error = Assert.Throws<XbrlConfigException>(() => Mapper(expression));
        Assert.Contains("C.f", error.Message);
    }

    [Fact]
    public void Alias_must_exist_in_every_profile()
    {
        var error = Assert.Throws<XbrlConfigException>(() => Mapper("a + b", ["a", "b"], ["a"]));
        Assert.Contains("'b'", error.Message);
        Assert.Contains("p1", error.Message);
    }
}
