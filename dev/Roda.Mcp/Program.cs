// Roda addition (new file, 6 Dec 2026). Licensed under the Apache License 2.0.
// 1805A: Roda's MCP server, for building and testing Roda with an AI assistant (Claude Code finds it through the
// repository's .mcp.json). It speaks MCP over stdin/stdout, and talks to the running Roda over its control channel
// (1804A; on only while "Developer tools" is ticked in Roda Settings, 1806B). It can also build, start and quit Roda,
// so it keeps working while Roda is not running or has crashed.
// Nothing may be written to stdout except MCP messages: all logging goes to stderr.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();
await builder.Build().RunAsync();
