using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace Yaxp.Mcp.Tests;

public sealed class ToolTests(ServerFixture server) : IClassFixture<ServerFixture>, IDisposable
{
    private static readonly string Tim = Path.Combine(AppContext.BaseDirectory, "fixtures", "tim-2025.json");
    private static readonly string Config = Path.Combine(AppContext.BaseDirectory, "fixtures", "config", "yaxp-config.json");

    private readonly string _folder = Directory.CreateTempSubdirectory("yaxp-mcp-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string TempFile(string content)
    {
        var path = Path.Combine(_folder, Guid.NewGuid() + ".json");
        File.WriteAllText(path, content);
        return path;
    }

    private async Task<CallToolResult> Call(string tool, object arguments) =>
        await server.Client.CallToolAsync(tool, JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value));

    private static string Text(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text));

    private async Task<JsonElement> Ok(string tool, object arguments)
    {
        var result = await Call(tool, arguments);
        Assert.False(result.IsError is true, Text(result));
        return JsonSerializer.SerializeToElement(result.StructuredContent);
    }

    private async Task<string> Error(string tool, object arguments)
    {
        var result = await Call(tool, arguments);
        Assert.True(result.IsError is true, Text(result));
        return Text(result);
    }

    // Two years of revenue, a breakdown, an instant and a very long text.
    private string Report() => TempFile($$"""
        {
          "documentInfo": {
            "documentType": "https://xbrl.org/2021/xbrl-json",
            "namespaces": { "t": "https://e/t", "iso4217": "http://www.xbrl.org/2003/iso4217" },
            "taxonomy": ["https://e/t.xsd"]
          },
          "facts": {
            "f1": { "value": "10", "dimensions": { "concept": "t:Revenue", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00", "unit": "iso4217:EUR" } },
            "f2": { "value": "8", "dimensions": { "concept": "t:Revenue", "period": "2024-01-01T00:00:00/2025-01-01T00:00:00", "unit": "iso4217:EUR" } },
            "f3": { "value": "4", "dimensions": { "concept": "t:Revenue", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00", "unit": "iso4217:EUR", "t:RegionAxis": "t:Italy" } },
            "f4": { "value": "99", "dimensions": { "concept": "t:Assets", "period": "2026-01-01T00:00:00", "unit": "iso4217:EUR" } },
            "f5": { "value": "{{new string('x', 5000)}}", "dimensions": { "concept": "t:Notes", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00" } }
          }
        }
        """);

    private static string[] Ids(JsonElement result) => [.. result.GetProperty("facts").EnumerateArray().Select(f => f.GetProperty("id").GetString()!)];

    [Fact]
    public async Task Lists_four_read_only_offline_tools()
    {
        var tools = await server.Client.ListToolsAsync();

        Assert.Equal(["check_config", "describe_report", "find_facts", "process_report"], tools.Select(t => t.Name).Order());
        Assert.All(tools, t =>
        {
            Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint);
            Assert.False(t.ProtocolTool.Annotations?.OpenWorldHint);
            Assert.False(string.IsNullOrEmpty(t.Description));
        });
    }

    [Fact]
    public async Task Describes_a_report()
    {
        var result = await Ok("describe_report", new { reportPath = Report() });

        Assert.Equal("https://xbrl.org/2021/xbrl-json", result.GetProperty("documentType").GetString());
        Assert.Equal("https://e/t.xsd", result.GetProperty("taxonomy")[0].GetString());
        Assert.Equal("https://e/t", result.GetProperty("namespaces").GetProperty("t").GetString());
        Assert.Equal(5, result.GetProperty("factCount").GetInt32());
        Assert.Equal(3, result.GetProperty("periodCount").GetInt32());
        var first = result.GetProperty("periods")[0];
        Assert.Equal("2025-01-01", first.GetProperty("start").GetString());
        Assert.Equal("2025-12-31", first.GetProperty("lastDay").GetString());
        Assert.Equal(3, first.GetProperty("factCount").GetInt32());
    }

    [Fact]
    public async Task Describes_a_real_filing()
    {
        var result = await Ok("describe_report", new { reportPath = Tim });
        Assert.Equal("https://xbrl.ifrs.org/taxonomy/2024-03-27/ifrs-full", result.GetProperty("namespaces").GetProperty("ifrs-full").GetString());
    }

    [Fact]
    public async Task Limits_the_periods_listed()
    {
        var facts = Enumerable.Range(1, 60).Select(i =>
            $$"""
            "f{{i}}": { "value": "1", "dimensions": { "concept": "t:A", "period": "{{new DateTime(2025, 1, 1).AddDays(i):s}}" } }
            """);
        var report = TempFile($$"""{ "documentInfo": { "documentType": "d", "namespaces": { "t": "https://e/t" } }, "facts": { {{string.Join(",", facts)}} } }""");

        var result = await Ok("describe_report", new { reportPath = report });

        Assert.Equal(60, result.GetProperty("periodCount").GetInt32());
        Assert.Equal(20, result.GetProperty("periods").GetArrayLength());
    }

    [Fact]
    public async Task Finds_facts_by_part_of_the_concept_name()
    {
        var result = await Ok("find_facts", new { reportPath = Report(), concept = "REVEN" });

        Assert.Equal(["f1", "f2", "f3"], Ids(result));
        Assert.Equal(3, result.GetProperty("matchCount").GetInt32());
        var fact = result.GetProperty("facts")[2];
        Assert.Equal("t:Revenue", fact.GetProperty("concept").GetString());
        Assert.Equal("4", fact.GetProperty("value").GetString());
        Assert.Equal("iso4217:EUR", fact.GetProperty("unit").GetString());
        Assert.Equal("2025-01-01", fact.GetProperty("start").GetString());
        Assert.Equal("2025-12-31", fact.GetProperty("lastDay").GetString());
        Assert.Equal("t:Italy", fact.GetProperty("dimensions").GetProperty("t:RegionAxis").GetString());
    }

    [Fact]
    public async Task Finds_facts_by_last_day() =>
        Assert.Equal(["f2"], Ids(await Ok("find_facts", new { reportPath = Report(), lastDay = "2024-12-31" })));

    [Theory]
    [InlineData("region")]
    [InlineData("t:italy")]
    public async Task Finds_facts_by_dimension_or_member(string dimension) =>
        Assert.Equal(["f3"], Ids(await Ok("find_facts", new { reportPath = Report(), dimension })));

    [Fact]
    public async Task Finds_only_totals() =>
        Assert.Equal(["f1", "f2"], Ids(await Ok("find_facts", new { reportPath = Report(), concept = "Revenue", totalsOnly = true })));

    [Fact]
    public async Task Limits_the_facts_but_counts_them_all()
    {
        var result = await Ok("find_facts", new { reportPath = Report(), limit = 2 });
        Assert.Equal(["f1", "f2"], Ids(result));
        Assert.Equal(5, result.GetProperty("matchCount").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task Rejects_a_limit_out_of_range(int limit) =>
        Assert.Contains("between 1 and 200", await Error("find_facts", new { reportPath = Report(), limit }));

    [Fact]
    public async Task Shortens_long_values()
    {
        var value = (await Ok("find_facts", new { reportPath = Report(), concept = "Notes" })).GetProperty("facts")[0].GetProperty("value").GetString()!;
        Assert.StartsWith("xxx", value);
        Assert.EndsWith("… (5000 characters)", value);
        Assert.True(value.Length < 350);
    }

    [Fact]
    public async Task Accepts_a_valid_config()
    {
        var result = await Ok("check_config", new { configPath = Config });
        Assert.True(result.GetProperty("valid").GetBoolean());
        Assert.Empty(result.GetProperty("errors").EnumerateArray());
    }

    [Theory]
    [InlineData("{", "Invalid JSON")]
    [InlineData("""{ "profiles": [], "mapping": {} }""", "At least one profile")]
    public async Task Explains_an_unreadable_config(string json, string message)
    {
        var result = await Ok("check_config", new { configPath = TempFile(json) });
        Assert.False(result.GetProperty("valid").GetBoolean());
        Assert.Contains(message, Assert.Single(result.GetProperty("errors").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Reports_extraction_and_mapping_mistakes_together()
    {
        var config = TempFile("""
            {
              "profiles": [{
                "id": "p", "match": { "documentType": "d", "namespaces": ["https://e/t"] },
                "extract": { "revenue": { "concept": "nope:Revenue", "type": "number" } }
              }],
              "mapping": { "C": { "f": "revenue + missing" } }
            }
            """);

        var errors = (await Ok("check_config", new { configPath = config })).GetProperty("errors").EnumerateArray().Select(e => e.GetString()!).ToList();

        Assert.Equal(2, errors.Count);
        Assert.Contains("nope:Revenue", errors[0]);
        Assert.Contains("missing", errors[1]);
    }

    [Fact]
    public async Task Processes_a_real_filing()
    {
        var result = await Ok("process_report", new { reportPath = Tim, configPath = Config });

        Assert.Equal("ifrs-2024", result.GetProperty("profileId").GetString());
        Assert.Equal("2025-12-31", result.GetProperty("reportDate").GetString());
        Assert.Equal(13734000000m, result.GetProperty("containers").GetProperty("IncomeStatement").GetProperty("revenue").GetDecimal());
        Assert.Equal("Telecom Italia S.p.A.", result.GetProperty("containers").GetProperty("Company").GetProperty("name").GetString());
        Assert.Empty(result.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task Processes_with_an_explicit_date()
    {
        var result = await Ok("process_report", new { reportPath = Tim, configPath = Config, reportDate = "2024-12-31" });
        Assert.Equal(13653000000m, result.GetProperty("containers").GetProperty("IncomeStatement").GetProperty("revenue").GetDecimal());
    }

    [Fact]
    public async Task Explains_why_a_report_cannot_be_processed() =>
        Assert.Contains("Unknown version", await Error("process_report", new { reportPath = Report(), configPath = Config }));

    [Fact]
    public async Task Explains_why_a_config_cannot_be_used() =>
        Assert.Contains("At least one profile", await Error("process_report", new { reportPath = Tim, configPath = TempFile("""{ "profiles": [], "mapping": {} }""") }));

    [Fact]
    public async Task Explains_an_invalid_report() =>
        Assert.Contains("Invalid xBRL-JSON", await Error("describe_report", new { reportPath = TempFile("{") }));

    [Fact]
    public async Task Explains_an_invalid_date()
    {
        Assert.Contains("'31/12/2025' is not a date", await Error("find_facts", new { reportPath = Tim, lastDay = "31/12/2025" }));
        Assert.Contains("'31/12/2025' is not a date", await Error("process_report", new { reportPath = Tim, configPath = Config, reportDate = "31/12/2025" }));
    }

    [Fact]
    public async Task Names_a_missing_file()
    {
        var path = Path.Combine(_folder, "missing.json");
        Assert.Contains(path, await Error("describe_report", new { reportPath = path }));
        Assert.Contains(path, await Error("check_config", new { configPath = path }));
    }

    // On Windows opening \\host\share contacts the host, and sends it the user's credentials.
    [Theory]
    [InlineData(@"\\127.0.0.1\share\report.json")]
    [InlineData("//127.0.0.1/share/report.json")]
    [InlineData(@"\\?\UNC\127.0.0.1\share\report.json")]
    [InlineData("https://127.0.0.1/report.json")]
    public async Task Refuses_network_paths(string path) =>
        Assert.Contains("local file", await Error("describe_report", new { reportPath = path }));
}
