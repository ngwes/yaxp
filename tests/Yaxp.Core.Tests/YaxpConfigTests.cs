using Yaxp.Core;

namespace Yaxp.Core.Tests;

public class YaxpConfigTests
{
    private const string Match = """{ "documentType": "d", "namespaces": ["https://e/t"] }""";
    private const string Rule = """{ "concept": "t:Revenue", "type": "number" }""";

    private static string Config(string match = Match, string extract = $$"""{ "revenue": {{Rule}} }""", string mapping = """{ "IS": { "sales": "revenue" } }""") =>
        $$"""{ "profiles": [{ "id": "p", "match": {{match}}, "namespaces": { "t": "https://e/t" }, "extract": {{extract}} }], "mapping": {{mapping}} }""";

    [Fact]
    public void Parses_valid_config_with_defaults()
    {
        var config = YaxpConfig.Parse(Config());

        var rule = config.Profiles.Single().Extract["revenue"];
        Assert.Equal("t:Revenue", rule.Concept);
        Assert.Equal(ValueKind.Number, rule.Type);
        Assert.Equal(PeriodKind.Current, rule.Period);
        Assert.False(rule.Required);
        Assert.Equal("revenue", config.Mapping["IS"]["sales"]);
    }

    public static TheoryData<string, string> Invalid => new()
    {
        { "{", "JSON" },
        { Config(extract: """{ "revenue": { "type": "number" } }"""), "concept" },
        { Config(extract: """{ "revenue": { "concept": "t:R", "type": "number", "peroid": "current" } }"""), "peroid" },
        { Config(extract: $$"""{ "revenue": {{Rule}}, "revenue": {{Rule}} }"""), "revenue" },
        { Config(extract: $$"""{ "net-revenue": {{Rule}} }"""), "net-revenue" },
        { Config(match: """{ "documentType": "d" }"""), "namespaces" },
        { Config(mapping: """{ "IS": { "sales": null } }"""), "sales" },
        { """{ "profiles": [], "mapping": {} }""", "profile" },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void Rejects_invalid_config_naming_the_problem(string json, string expected)
    {
        var error = Assert.Throws<YaxpConfigException>(() => YaxpConfig.Parse(json));
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public void Rejects_duplicate_profile_ids()
    {
        var profile = $$"""{ "id": "p", "match": {{Match}}, "extract": {} }""";
        var error = Assert.Throws<YaxpConfigException>(() => YaxpConfig.Parse($$"""{ "profiles": [{{profile}}, {{profile}}], "mapping": {} }"""));
        Assert.Contains("'p'", error.Message);
    }
}
