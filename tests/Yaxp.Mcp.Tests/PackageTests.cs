using System.Reflection;
using System.Text.Json;

namespace Yaxp.Mcp.Tests;

public class PackageTests
{
    // nuget.org shows the version in server.json to clients: it must follow the one in Directory.Build.props.
    [Fact]
    public void Server_json_has_the_package_version()
    {
        var version = Assembly.Load("Yaxp.Mcp").GetName().Version!.ToString(3);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "server.json")));

        Assert.Equal(version, json.RootElement.GetProperty("version").GetString());
        Assert.Equal(version, json.RootElement.GetProperty("packages")[0].GetProperty("version").GetString());
    }
}
