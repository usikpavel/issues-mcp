using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Issues.Features.Mcp;

/// <summary>
/// MCP-сервер двумя транспортами: stdio (клиент запускает процесс сам) и HTTP на loopback
/// (`--http`, endpoint `/mcp`, streamable HTTP). Инструменты и корень репозитория одни и те же.
/// </summary>
public static class McpCommands
{
    public const int DefaultHttpPort = 9180;

    public static async Task<int> RunAsync(string repoRoot)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Debug);
        builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddSingleton(new IssuesMcpContext(repoRoot));
        builder.Services
            .AddMcpServer(options => options.ServerInfo = new Implementation
            {
                Name = "issues",
                Version = "1.0.0",
            })
            .WithStdioServerTransport()
            .WithTools<IssuesTools>()
            .WithTools<ProjectTools>();

        var app = builder.Build();
        app.Services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("issues")
            .LogInformation("issues mcp: stdio, repo={RepoRoot}", repoRoot);
        await app.RunAsync();
        return 0;
    }

    public static async Task<int> RunHttpAsync(string repoRoot, int port)
    {
        var app = BuildHttp(repoRoot, port);
        app.Logger.LogInformation("issues mcp: http://127.0.0.1:{Port}/mcp, repo={RepoRoot}", port, repoRoot);
        await app.RunAsync();
        return 0;
    }

    /// <summary>HTTP-приложение MCP для запуска и тестов; `port = 0` — свободный порт.</summary>
    public static WebApplication BuildHttp(string repoRoot, int port)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production,
        });
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Logging.AddConsole();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));

        builder.Services.AddSingleton(new IssuesMcpContext(repoRoot));
        builder.Services
            .AddMcpServer(options => options.ServerInfo = new Implementation
            {
                Name = "issues",
                Version = "1.0.0",
            })
            .WithTools<IssuesTools>()
            .WithHttpTransport().WithTools<ProjectTools>();

        var app = builder.Build();
        app.MapMcp("/mcp");
        return app;
    }
}
