using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Issues.Common;

namespace Issues.Features.Mcp;

/// <summary>
/// Project-state MCP tools: run the repository `Tools/` CLI instead of duplicating its logic.
/// Read-only: builds, tests and checks do not change sources (they write only `bin/` and `TestResults/`).
/// </summary>
[McpServerToolType]
public sealed class ProjectTools(IssuesMcpContext context, ILogger<ProjectTools> logger)
{
    [McpServerTool(Name = "project_status")]
    [Description("Project state in one command: issue queues, task worktrees, Serena, warnings.")]
    public Task<string> Status()
        => RunAsync("status", ["--json"]);

    [McpServerTool(Name = "project_worktree_status")]
    [Description("Worktrees and Serena instances; with a number, only that task's tree.")]
    public Task<string> WorktreeStatus(
        [Description("Task number: 199. Without a number, all worktrees.")] string? number = null)
        => RunAsync("worktree", number is null ? ["status", "--json"] : ["status", number, "--json"]);

    [McpServerTool(Name = "project_check")]
    [Description("Rule checks: links, line endings, headers, norms, tool freshness.")]
    public Task<string> Check(
        [Description("Only changed files (default true).")] bool changed = true)
        => RunAsync("check", changed ? ["--changed"] : []);

    [McpServerTool(Name = "project_build")]
    [Description("Build the solution: only affected projects (default) or the given target.")]
    public Task<string> Build(
        [Description("Only affected projects (default true).")] bool changed = true,
        [Description("Project or file when changed = false.")] string? target = null)
        => RunAsync("dotnet-build", BuildArguments("build", changed, target));

    [McpServerTool(Name = "project_test")]
    [Description("Test the solution: affected tests (default) or a specific test project.")]
    public Task<string> Test(
        [Description("Only affected test projects (default true).")] bool changed = true,
        [Description("Test project when changed = false.")] string? target = null)
        => RunAsync("dotnet-build", BuildArguments("test", changed, target));

    static IReadOnlyList<string> BuildArguments(string command, bool changed, string? target)
        => changed || string.IsNullOrWhiteSpace(target)
            ? [command, "--changed"]
            : [command, target];

    async Task<string> RunAsync(string tool, IReadOnlyList<string> arguments)
    {
        logger.LogInformation("{Tool} {Arguments}", tool, string.Join(' ', arguments));

        var result = await CommandRunner.RunToolAsync(
            Path.Combine(context.RepoRoot, "Tools", tool),
            arguments,
            CancellationToken.None);

        var text = Format(result);
        logger.LogInformation("{Tool}: exit {ExitCode}", tool, result.ExitCode);
        return text;
    }

    static string Format(ToolResult result)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(result.StandardOutput))
            parts.Add(result.StandardOutput.TrimEnd());
        if (!string.IsNullOrWhiteSpace(result.StandardError))
            parts.Add($"stderr: {result.StandardError.TrimEnd()}");
        if (result.ExitCode != 0)
            parts.Add($"exit: {result.ExitCode}");
        return string.Join(Environment.NewLine, parts);
    }
}
