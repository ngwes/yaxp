using System.Text;
using Xbrl.Core;

namespace Xbrl.Extraction.Tests;

public class ExtractorTests
{
    private const string Y2025 = "2025-01-01T00:00:00/2026-01-01T00:00:00";
    private const string Y2024 = "2024-01-01T00:00:00/2025-01-01T00:00:00";
    private const string Ns = "https://e/t";

    private static string Fact(string value, string period = Y2025, string concept = "x:Revenue", string extra = "", string unit = "iso4217:EUR") =>
        $$"""{ "value": {{value}}, "dimensions": { "concept": "{{concept}}", "period": "{{period}}", "unit": "{{unit}}"{{extra}} } }""";

    // The document uses prefix "x" and the configuration "t": only the namespace matters.
    private static string Doc(params string[] facts) => $$"""
        { "documentInfo": { "documentType": "https://xbrl.org/2021/xbrl-json", "taxonomy": ["https://e/entry.xsd"],
            "namespaces": { "x": "{{Ns}}", "iso4217": "http://www.xbrl.org/2003/iso4217", "xbrli": "http://www.xbrl.org/2003/instance" } },
          "facts": { {{string.Join(",", facts.Select((f, i) => $"\"f{i}\": {f}"))}} } }
        """;

    private static ExtractRule Number(string concept = "t:Revenue") => new() { Concept = concept, Type = ValueKind.Number };

    private static Profile Profile(ExtractRule rule, string id = "p", ProfileMatch? match = null) => new()
    {
        Id = id,
        Match = match ?? new() { DocumentType = "https://xbrl.org/2021/xbrl-json", Namespaces = [Ns] },
        Namespaces = new Dictionary<string, string> { ["t"] = Ns },
        Extract = new Dictionary<string, ExtractRule> { ["v"] = rule },
    };

    private static ExtractionResult Run(string json, DateOnly? date, params Profile[] profiles)
    {
        var config = new XbrlConfig { Profiles = profiles, Mapping = new Dictionary<string, IReadOnlyDictionary<string, string>>() };
        return new Extractor(config).Extract(new MemoryStream(Encoding.UTF8.GetBytes(json)), date);
    }

    private static decimal? Value(ExtractRule rule, params string[] facts) => Run(Doc(facts), null, Profile(rule)).Values["v"].Number;

    private static string ErrorOf(ExtractRule rule, params string[] facts) =>
        Assert.Throws<ExtractionException>(() => Run(Doc(facts), null, Profile(rule))).Message;

    [Fact]
    public void Matches_concepts_by_namespace_not_prefix() => Assert.Equal(12.5m, Value(Number(), Fact("\"12.5\"")));

    [Fact]
    public void Reports_profile_and_inclusive_closing_date()
    {
        var result = Run(Doc(Fact("\"1\""), Fact("\"2\"", Y2024)), null, Profile(Number()));
        Assert.Equal("p", result.ProfileId);
        Assert.Equal(new DateOnly(2025, 12, 31), result.ReportDate);
    }

    [Fact]
    public void Selects_previous_period() =>
        Assert.Equal(2m, Value(Number() with { Period = PeriodKind.Previous }, Fact("\"1\""), Fact("\"2\"", Y2024)));

    [Fact]
    public void Explicit_date_overrides_latest() =>
        Assert.Equal(2m, Run(Doc(Fact("\"1\""), Fact("\"2\"", Y2024)), new DateOnly(2024, 12, 31), Profile(Number())).Values["v"].Number);

    [Fact]
    public void Selects_instant_at_closing_date() =>
        Assert.Equal(1m, Value(Number(), Fact("\"1\"", "2026-01-01T00:00:00"), Fact("\"2\"", "2025-01-01T00:00:00")));

    [Fact]
    public void Ignores_quarter_ending_on_same_date() =>
        Assert.Equal(1m, Value(Number(), Fact("\"1\""), Fact("\"2\"", "2025-10-01T00:00:00/2026-01-01T00:00:00")));

    [Fact]
    public void Without_dimensions_takes_only_the_total() =>
        Assert.Equal(1m, Value(Number(), Fact("\"1\""), Fact("\"2\"", extra: """, "x:RegionAxis": "x:Italy" """)));

    [Fact]
    public void With_dimensions_takes_the_matching_detail()
    {
        var rule = Number() with { Dimensions = new Dictionary<string, string> { ["t:RegionAxis"] = "t:Italy" } };
        Assert.Equal(2m, Value(rule,
            Fact("\"1\""),
            Fact("\"2\"", extra: """, "x:RegionAxis": "x:Italy" """),
            Fact("\"3\"", extra: """, "x:RegionAxis": "x:France" """)));
    }

    [Fact]
    public void Filters_by_composite_unit() =>
        Assert.Equal(2m, Value(Number() with { Unit = "iso4217:EUR/xbrli:shares" }, Fact("\"1\""), Fact("\"2\"", unit: "iso4217:EUR/xbrli:shares")));

    [Fact]
    public void Accepts_duplicates_with_equal_numeric_value() => Assert.Equal(1m, Value(Number(), Fact("\"1\""), Fact("\"1.0\"")));

    [Fact]
    public void Rejects_conflicting_values()
    {
        var error = ErrorOf(Number(), Fact("\"1\""), Fact("\"2\""));
        Assert.Contains("'v'", error);
        Assert.Contains("f0", error);
        Assert.Contains("f1", error);
    }

    [Fact]
    public void Optional_missing_value_is_null() => Assert.Null(Value(Number("t:Other"), Fact("\"1\"")));

    [Fact]
    public void Nil_value_is_null() => Assert.Null(Value(Number(), Fact("null")));

    [Theory]
    [InlineData("null", "x:Revenue")]
    [InlineData("\"1\"", "x:Other")]
    public void Required_value_must_be_present(string value, string concept) =>
        Assert.Contains("'v'", ErrorOf(Number() with { Required = true }, Fact(value, concept: concept)));

    [Fact]
    public void Rejects_text_where_number_is_expected() => Assert.Contains("abc", ErrorOf(Number(), Fact("\"abc\"")));

    [Fact]
    public void Extracts_text() =>
        Assert.Equal("ACME", Run(Doc(Fact("\"ACME\"")), null, Profile(Number() with { Type = ValueKind.Text })).Values["v"].Text);

    [Fact]
    public void Chooses_profile_by_taxonomy()
    {
        ProfileMatch ByTaxonomy(string url) => new() { DocumentType = "https://xbrl.org/2021/xbrl-json", Taxonomy = url };
        var result = Run(Doc(Fact("\"1\"")), null, Profile(Number(), "no", ByTaxonomy("https://e/other.xsd")), Profile(Number(), "yes", ByTaxonomy("https://e/entry.xsd")));
        Assert.Equal("yes", result.ProfileId);
    }

    [Theory]
    [InlineData("https://xbrl.org/2021/xbrl-json", "https://e/other")]
    [InlineData("https://xbrl.org/other", Ns)]
    public void Unknown_version_reports_what_was_found(string documentType, string ns)
    {
        var profile = Profile(Number(), match: new() { DocumentType = documentType, Namespaces = [ns] });
        var error = Assert.Throws<ExtractionException>(() => Run(Doc(Fact("\"1\"")), null, profile));
        Assert.Contains("https://xbrl.org/2021/xbrl-json", error.Message);
        Assert.Contains(Ns, error.Message);
    }

    [Fact]
    public void Rejects_document_matching_two_profiles()
    {
        var error = Assert.Throws<ExtractionException>(() => Run(Doc(Fact("\"1\"")), null, Profile(Number(), "a"), Profile(Number(), "b")));
        Assert.Contains("a, b", error.Message);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "facts": {} }""")]
    public void Rejects_invalid_documents(string json) => Assert.Throws<XbrlFormatException>(() => Run(json, null, Profile(Number())));

    [Theory]
    [InlineData("2025")]
    [InlineData("a/b")]
    public void Rejects_invalid_period(string period) =>
        Assert.Throws<XbrlFormatException>(() => Run(Doc(Fact("\"1\"", period)), null, Profile(Number())));

    [Fact]
    public void Undeclared_prefix_in_config_fails_at_construction()
    {
        var error = Assert.Throws<XbrlConfigException>(() => Run(Doc(), null, Profile(Number("zz:Revenue"))));
        Assert.Contains("zz", error.Message);
    }

    [Theory]
    [InlineData("tim-2025.json", "2025-12-31", "13734000000", "13653000000", "36734000000")]
    [InlineData("ovs-2025.json", "2026-01-31", "1845297000", "1723941000", "3024296000")]
    public void Extracts_from_real_filings(string file, string date, string revenue, string previous, string assets)
    {
        const string ifrs = "https://xbrl.ifrs.org/taxonomy/2024-03-27/ifrs-full";
        var profile = new Profile
        {
            Id = "ifrs",
            Match = new() { DocumentType = "https://xbrl.org/2021/xbrl-json", Namespaces = [ifrs] },
            Namespaces = new Dictionary<string, string> { ["t"] = ifrs },
            Extract = new Dictionary<string, ExtractRule>
            {
                ["revenue"] = Number(),
                ["previous"] = Number() with { Period = PeriodKind.Previous },
                ["assets"] = Number("t:Assets"),
            },
        };

        var result = Run(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", file)), null, profile);

        Assert.Equal(DateOnly.Parse(date), result.ReportDate);
        Assert.Equal(decimal.Parse(revenue), result.Values["revenue"].Number);
        Assert.Equal(decimal.Parse(previous), result.Values["previous"].Number);
        Assert.Equal(decimal.Parse(assets), result.Values["assets"].Number);
    }
}
