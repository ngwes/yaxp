using ModelContextProtocol.Client;

namespace Yaxp.Mcp.Tests;

/// <summary>Starts the real server as a child process and talks to it over stdio, as an MCP client would.</summary>
public sealed class ServerFixture : IAsyncLifetime
{
    public McpClient Client { get; private set; } = null!;

    public async Task InitializeAsync() => Client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
    {
        Name = "yaxp",
        Command = "dotnet",
        Arguments = [Path.Combine(AppContext.BaseDirectory, "Yaxp.Mcp.dll")],
    }));

    public async Task DisposeAsync() => await Client.DisposeAsync();
}
