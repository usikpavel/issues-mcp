using Issues.Features.Mcp;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using TUnit.Assertions;
using TUnit.Core;

namespace Issues.Tests;

public sealed class McpHttpTests
{
    [Test]
    public async Task Lists_tools_over_http()
    {
        var repo = Directory.CreateTempSubdirectory("issues-mcp-http-");
        var app = McpCommands.BuildHttp(repo.FullName, 0);
        await app.StartAsync();
        try
        {
            var address = app.Services
                .GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!
                .Addresses.First();
            var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = new Uri(address + "/mcp"),
            });
            await using var client = await McpClient.CreateAsync(transport);
            var names = (await client.ListToolsAsync()).Select(tool => tool.Name).ToArray();

            await Assert.That(names).Contains("issues_show");
            await Assert.That(names).Contains("issues_list");
            await Assert.That(names).Contains("project_status");
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
            repo.Delete(true);
        }
    }
}
