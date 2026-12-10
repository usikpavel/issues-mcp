using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using Issues.Features.Counter;
using Issues.Features.Index;
using Issues.Features.Move;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace Issues.Features.Mcp;

/// <summary>MCP read tools: all worktrees at once, without a tree in every call.</summary>
[McpServerToolType]
public sealed class IssuesTools(IssuesMcpContext context, ILogger<IssuesTools> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [McpServerTool(Name = "issues_trees")]
    [Description("Task worktrees: path, branch and changed task files.")]
    public string Trees()
    {
        logger.LogInformation("issues_trees: start");
        var trees = IssueIndexBuilder.Build(context.RepoRoot).Trees;
        logger.LogInformation("issues_trees: done, trees={Count}", trees.Count);
        return Json(trees);
    }

    [McpServerTool(Name = "issues_list")]
    [Description("Tasks from all worktrees, one entry per number, with occurrences (tree + queue).")]
    public string List(
        [Description("Tree id: default or a worktree folder name.")] string? tree = null,
        [Description("Queue: Backlog, In Progress, Review, Done, etc.")] string? queue = null,
        [Description("Task or subtask number; subtasks are returned with the task.")] string? number = null,
        [Description("Title or number substring.")] string? text = null,
        [Description("Category: Bug, Feat, Refactor, Arch, Infra, Docs, Test, Research, Report, Other.")] string? category = null)
    {
        logger.LogInformation("issues_list: start, number={Number}", number);
        var index = IssueIndexBuilder.Build(context.RepoRoot);
        logger.LogInformation("issues_list: index built, issues={Count}", index.Issues.Count);
        var issues = IssueQueries.List(index, new IssueListFilter(tree, queue, number, text, category));
        logger.LogInformation("issues_list: done, matched={Count}", issues.Count);
        return Json(issues);
    }

    [McpServerTool(Name = "issues_show")]
    [Description("Read a task file. If the number exists in several worktrees, pass tree.")]
    public string Show(
        [Description("Task or subtask number: 189, 112.3.")] string number,
        [Description("Tree id: default or a worktree folder name.")] string? tree = null)
    {
        logger.LogInformation("issues_show: start, number={Number}, tree={Tree}", number, tree);
        var index = IssueIndexBuilder.Build(context.RepoRoot);
        logger.LogInformation("issues_show: index built, issues={Count}", index.Issues.Count);
        var result = IssueQueries.Show(index, number, tree);
        logger.LogInformation("issues_show: done, hasContent={HasContent}", result.Content is not null);
        return Json(result);
    }

    [McpServerTool(Name = "issues_check")]
    [Description("Index problems: duplicate number in one queue, number above the counter, queue mismatch.")]
    public string Check()
    {
        logger.LogInformation("issues_check: start");
        var index = IssueIndexBuilder.Build(context.RepoRoot);
        logger.LogInformation("issues_check: done, warnings={Count}", index.Warnings.Count);
        return Json(new IssueCheckResult(index.Counter, index.MaxNumber, index.Warnings));
    }

    [McpServerTool(Name = "issues_counter")]
    [Description(
        "Task number counter: get — current, max and next number; reserve — atomically take the next "
        + "number (write and commit COUNTER.md to dev); sync — raise the counter to the max number across worktrees.")]
    public string Counter(
        [Description("Action: get, reserve or sync.")] string action = "get")
    {
        logger.LogInformation("issues_counter: start, action={Action}", action);
        try
        {
            switch (action.Trim().ToLowerInvariant())
            {
                case "get":
                    return Json(CounterReserver.State(context.RepoRoot));
                case "reserve":
                    return Json(CounterReserver.Reserve(context.RepoRoot));
                case "sync":
                    return Json(CounterReserver.Sync(context.RepoRoot));
                default:
                    return Json(new CounterError($"unknown action «{action}»: expected get, reserve or sync"));
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or TimeoutException)
        {
            logger.LogWarning("issues_counter: {Message}", ex.Message);
            return Json(new CounterError(ex.Message));
        }
    }

    [McpServerTool(Name = "issues_move")]
    [Description(
        "Move a task file to another queue of one tree: git mv and one commit. Requires tree and to; "
        + "expectedHash is required for a changed file (mismatch — 409), force skips the check.")]
    public string Move(
        [Description("Task or subtask number: 189, 112.3.")] string number,
        [Description("Tree id: default or a worktree folder name.")] string tree,
        [Description("Target queue: Backlog, In Progress, Review, Done, etc.")] string to,
        [Description("Hash of the file the caller saw (sha256, hex); not needed for a clean file.")]
        string? expectedHash = null,
        [Description("Commit the move (default true).")] bool commit = true,
        [Description("Move a changed file without the hash check.")] bool force = false)
    {
        logger.LogInformation("issues_move: start, number={Number}, tree={Tree}, to={To}", number, tree, to);
        try
        {
            return Json(IssueMover.Move(
                context.RepoRoot,
                new MoveRequest(number, tree, to, expectedHash, commit, force)));
        }
        catch (IssueMoveException ex)
        {
            logger.LogWarning("issues_move: {Message}", ex.Message);
            return Json(new MoveFailure(ex.Message, ex.Variants));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("issues_move: {Message}", ex.Message);
            return Json(new MoveFailure(ex.Message, []));
        }
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, JsonOptions);
}
