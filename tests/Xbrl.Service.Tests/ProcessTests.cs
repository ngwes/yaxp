using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Xbrl.Service.Tests;

public class ProcessTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<(HttpStatusCode Status, JsonElement Body)> Post(string json, string query = "")
    {
        var response = await factory.CreateClient().PostAsync("/process" + query, new StringContent(json, Encoding.UTF8, "application/json"));
        return (response.StatusCode, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement);
    }

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name));

    [Theory]
    [InlineData("tim-2025.json", "2025-12-31", "Telecom Italia S.p.A.", 13734000000, 81000000, 23279000000)]
    [InlineData("ovs-2025.json", "2026-01-31", "OVS S.p.A.", 1845297000, 121356000, 2120669000)]
    public async Task Maps_real_filings(string file, string date, string name, long revenue, long growth, long liabilities)
    {
        var (status, body) = await Post(Fixture(file));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("ifrs-2024", body.GetProperty("profileId").GetString());
        Assert.Equal(date, body.GetProperty("reportDate").GetString());
        Assert.Empty(body.GetProperty("errors").EnumerateArray());
        var containers = body.GetProperty("containers");
        Assert.Equal(name, containers.GetProperty("Company").GetProperty("name").GetString());
        Assert.Equal(revenue, containers.GetProperty("IncomeStatement").GetProperty("revenue").GetDecimal());
        Assert.Equal(growth, containers.GetProperty("IncomeStatement").GetProperty("growth").GetDecimal());
        Assert.Equal(liabilities, containers.GetProperty("BalanceSheet").GetProperty("liabilities").GetDecimal());
    }

    [Fact]
    public async Task Accepts_explicit_date()
    {
        var (status, body) = await Post(Fixture("tim-2025.json"), "?date=2024-12-31");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(13653000000m, body.GetProperty("containers").GetProperty("IncomeStatement").GetProperty("revenue").GetDecimal());
    }

    [Fact]
    public async Task Invalid_document_is_400()
    {
        var (status, body) = await Post("{");
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.NotEmpty(body.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task Unknown_version_is_422()
    {
        var (status, body) = await Post("""{ "documentInfo": { "documentType": "https://e/v9" } }""");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Contains("https://e/v9", body.GetProperty("errors")[0].GetString());
    }
}
