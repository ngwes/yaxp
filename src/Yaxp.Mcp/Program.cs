using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Yaxp.Mcp;

var builder = Host.CreateApplicationBuilder(args);

// stdout carries the protocol messages: logs must go to stderr.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<ReportTools>().WithTools<ConfigTools>();

await builder.Build().RunAsync();
