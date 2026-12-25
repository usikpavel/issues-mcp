using System.CommandLine;
using Issues.Common;
using Issues.Features.Cleanup;
using Issues.Features.Counter;
using Issues.Features.Index;
using Issues.Features.Locate;
using Issues.Features.Mcp;
using Issues.Features.Move;
using Issues.Features.Resume;
using Issues.Features.Review;
using Issues.Features.Status;
using Issues.Features.Ui;

ConsoleOutput.Utf8();

var root = new RootCommand("issues — issue queue for a git repository");
root.Subcommands.Add(BuildCounterCommand());
root.Subcommands.Add(BuildStatusCommand());
root.Subcommands.Add(BuildFindCommand());
root.Subcommands.Add(BuildShowCommand());
root.Subcommands.Add(BuildResumeCommand());
root.Subcommands.Add(BuildMoveCommand());
root.Subcommands.Add(BuildReviewCommand());
root.Subcommands.Add(BuildCleanupCommand());
root.Subcommands.Add(BuildIndexCommand());
root.Subcommands.Add(BuildMcpCommand());
root.Subcommands.Add(BuildUiCommand());
root.SetAction(_ => CounterCommands.Get(RepoRootPath(null)));

var invocation = new InvocationConfiguration { EnableDefaultExceptionHandler = false };
try
{
    return await root.Parse(args).InvokeAsync(invocation, CancellationToken.None);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"issues: {ex.Message}");
    return 1;
}

static string RepoRootPath(string? repo)
    => RepoLocator.Resolve(repo, AppContext.BaseDirectory) ?? throw new InvalidOperationException(
        "repository root not found (AGENTS.md) - pass --repo");

static Option<string?> RepoOption()
    => new("--repo") { Description = "Repository root (default: upward from the exe directory to AGENTS.md)." };

static Command BuildCounterCommand()
{
    var counter = new Command("counter", "Task number counter in Issues/COUNTER.md.");

    var get = new Command("get", "Counter of the main worktree and the next task number (same as no command).");
    var getRepo = RepoOption();
    get.Options.Add(getRepo);
    get.SetAction(parse => CounterCommands.Get(RepoRootPath(parse.GetValue(getRepo))));

    var reserve = new Command(
        "reserve",
        "Reserve the next task number: max across worktrees + 1, write and commit COUNTER.md to the base branch.");
    var reserveRepo = RepoOption();
    reserve.Options.Add(reserveRepo);
    reserve.SetAction(parse => CounterCommands.Reserve(RepoRootPath(parse.GetValue(reserveRepo))));

    var set = new Command("set", "Set the counter manually in the main worktree on the base branch (counter recovery).");
    var numberArgument = new Argument<int>("number") { Description = "Last used task number." };
    var setRepo = RepoOption();
    set.Arguments.Add(numberArgument);
    set.Options.Add(setRepo);
    set.SetAction(parse => CounterCommands.Set(
        RepoRootPath(parse.GetValue(setRepo)),
        parse.GetValue(numberArgument)));

    var sync = new Command("sync", "Raise the counter to the max number across worktrees (main worktree, commit).");
    var syncRepo = RepoOption();
    sync.Options.Add(syncRepo);
    sync.SetAction(parse => CounterCommands.Sync(RepoRootPath(parse.GetValue(syncRepo))));

    counter.Subcommands.Add(get);
    counter.Subcommands.Add(reserve);
    counter.Subcommands.Add(set);
    counter.Subcommands.Add(sync);
    counter.SetAction(_ => CounterCommands.Get(RepoRootPath(null)));
    return counter;
}

static Command BuildStatusCommand()
{
    var repoOption = new Option<string?>("--repo")
    {
        Description = "Repository root (default: upward from the exe directory to AGENTS.md).",
    };
    var baseOption = new Option<string?>("--base", "-b", "-Base")
    {
        Description = "Branch used to decide whether a task is merged (default: baseBranch from harness.json, then dev).",
    };

    var jsonOption = new Option<bool>("--json") { Description = "Machine-readable report (queues, commits, counter)." };
    var strictOption = new Option<bool>("--strict")
    {
        Description = "Exit code 1 when a file with [готово к ревью] is still in In Progress.",
    };

    var status = new Command("status", "Issue queue state from git history.");
    status.Options.Add(repoOption);
    status.Options.Add(baseOption);
    status.Options.Add(jsonOption);
    status.Options.Add(strictOption);
    status.SetAction(parse =>
    {
        var repoRoot = RepoRootPath(parse.GetValue(repoOption));
        var baseBranch = BaseBranchResolver.Resolve(repoRoot, parse.GetValue(baseOption));
        var issuesDir = Path.Combine(repoRoot, "Issues");

        var git = new GitClient(repoRoot).Read(baseBranch);
        var inProgressFiles = IssueScanner.Scan(issuesDir, "In Progress", git);
        var inProgress = IssueGrouper.Group(inProgressFiles);
        var reviewFiles = IssueScanner.Scan(issuesDir, "Review", git);
        var review = IssueGrouper.Group(reviewFiles);
        var counter = new CounterFile(Path.Combine(issuesDir, "COUNTER.md")).ReadOrZero();
        var maxIssue = IssueScanner.FindMaxIssueNumber(issuesDir);
        var strict = parse.GetValue(strictOption);
        var strictFailures = StatusReport.StrictFailures(inProgressFiles);
        var missingSlices = strict
            ? PlanSlices.Missing(issuesDir, "In Progress")
            : [];

        if (parse.GetValue(jsonOption))
        {
            Console.WriteLine(StatusJson.Serialize(StatusDto.From(
                baseBranch, git.CurrentBranch, inProgress, review, counter, maxIssue)));
            return strict && (strictFailures.Count > 0 || missingSlices.Count > 0) ? 1 : 0;
        }

        if (strict)
        {
            if (strictFailures.Count == 0 && missingSlices.Count == 0)
            {
                Console.WriteLine("strict: ok");
                return 0;
            }

            if (strictFailures.Count > 0)
            {
                Console.Write(StatusReport.BuildStrictFailures(strictFailures));
            }

            if (missingSlices.Count > 0)
            {
                Console.Write(StatusReport.BuildMissingSlices(missingSlices));
            }

            return 1;
        }

        Console.Write(StatusReport.Build(baseBranch, git.CurrentBranch, inProgress, reviewFiles, review, counter, maxIssue));
        return 0;
    });

    return status;
}

static Command BuildFindCommand()
{
    var repoOption = new Option<string?>("--repo")
    {
        Description = "Repository root (default: upward from the exe directory to AGENTS.md).",
    };
    var queueOption = new Option<string?>("--queue")
    {
        Description = "Issue queue (for example, \"In Progress\"); default: all queues.",
    };
    var treeOption = new Option<string?>("--tree")
    {
        Description = "Tree: default or a worktree folder name - selects the file copy.",
    };
    var jsonOption = new Option<bool>("--json") { Description = "Print JSON." };
    var categoryOption = new Option<string?>("--category")
    {
        Description = "Category: Bug, Feat, Refactor, Arch, Infra, Docs, Test, Research, Report, Other. "
            + "Without a number - list files of the category.",
    };
    var idArgument = new Argument<string?>("number")
    {
        Description = "Task or subtask number: 36, 036, 112.3.1; without a number - list by --category.",
        Arity = ArgumentArity.ZeroOrOne,
    };

    var find = new Command("find", "Find a task file by number in all worktrees Issues/**.");
    find.Arguments.Add(idArgument);
    find.Options.Add(repoOption);
    find.Options.Add(queueOption);
    find.Options.Add(treeOption);
    find.Options.Add(jsonOption);
    find.Options.Add(categoryOption);
    find.SetAction(parse => IssueQueryCommands.Find(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(idArgument) ?? "",
        parse.GetValue(queueOption),
        parse.GetValue(treeOption),
        parse.GetValue(jsonOption),
        parse.GetValue(categoryOption)));
    return find;
}

static Command BuildShowCommand()
{
    var repoOption = new Option<string?>("--repo")
    {
        Description = "Repository root (default: upward from the exe directory to AGENTS.md).",
    };
    var queueOption = new Option<string?>("--queue")
    {
        Description = "Issue queue (for example, \"In Progress\"); default: all queues.",
    };
    var treeOption = new Option<string?>("--tree")
    {
        Description = "Tree: default or a worktree folder name - selects the file copy.",
    };
    var pathOnlyOption = new Option<bool>("--path-only")
    {
        Description = "Print only the absolute path, without the content.",
    };
    var hashOption = new Option<bool>("--hash") { Description = "Path, tree, queue and sha256 - without the content." };
    var jsonOption = new Option<bool>("--json") { Description = "Print JSON (path and content)." };
    var categoryOption = new Option<string?>("--category")
    {
        Description = "Category: Bug, Feat, Refactor, Arch, Infra, Docs, Test, Research, Report, Other - narrows the search.",
    };
    var idArgument = new Argument<string>("number")
    {
        Description = "Task or subtask number: 36, 036, 112.3.1.",
    };

    var show = new Command("show", "Read a task or subtask by number (UTF-8).");
    show.Arguments.Add(idArgument);
    show.Options.Add(repoOption);
    show.Options.Add(queueOption);
    show.Options.Add(treeOption);
    show.Options.Add(pathOnlyOption);
    show.Options.Add(hashOption);
    show.Options.Add(jsonOption);
    show.Options.Add(categoryOption);
    show.SetAction(parse => IssueQueryCommands.Show(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(idArgument) ?? "",
        parse.GetValue(queueOption),
        parse.GetValue(treeOption),
        parse.GetValue(pathOnlyOption),
        parse.GetValue(jsonOption),
        parse.GetValue(categoryOption),
        parse.GetValue(hashOption)));
    return show;
}
static Command BuildResumeCommand()
{
    var repoOption = RepoOption();
    var jsonOption = new Option<bool>("--json") { Description = "Machine-readable passport: R8 fields, parsed by ConvertFrom-Json." };
    var fullOption = new Option<bool>("--full")
    {
        Description = "All task commits and git diff --stat from the merge-base with the base branch.",
    };
    var idArgument = new Argument<string>("number")
    {
        Description = "Task or subtask number: 191, 112.3.",
    };

    var resume = new Command(
        "resume",
        "Task passport: location, branch, ahead/behind, commits and changes - without the task text.");
    resume.Arguments.Add(idArgument);
    resume.Options.Add(repoOption);
    resume.Options.Add(jsonOption);
    resume.Options.Add(fullOption);
    resume.SetAction(parse => ResumeCommands.Print(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(idArgument) ?? "",
        parse.GetValue(jsonOption),
        parse.GetValue(fullOption)));
    return resume;
}

static Command BuildMoveCommand()
{
    var repoOption = RepoOption();
    var treeOption = new Option<string?>("--tree")
    {
        Description = "Tree: default or a worktree folder name (required - a mutation needs a tree).",
    };
    var toOption = new Option<string?>("--to")
    {
        Description = "Target queue: Backlog, In Progress, Review, Done, etc.",
    };
    var hashOption = new Option<string?>("--expected-hash", "--hash")
    {
        Description = "Hash of the file you saw (sha256 from `show --hash`); not needed for a clean file.",
    };
    var noCommitOption = new Option<bool>("--no-commit")
    {
        Description = "Do not commit: the move stays staged.",
    };
    var forceOption = new Option<bool>("--force")
    {
        Description = "Move a changed file without the hash check (version confirmed manually).",
    };
    var idArgument = new Argument<string>("number")
    {
        Description = "Task or subtask number: 189, 112.3.",
    };

    var move = new Command("move", "Move a task file to another queue of one tree (git mv + commit).");
    move.Arguments.Add(idArgument);
    move.Options.Add(repoOption);
    move.Options.Add(treeOption);
    move.Options.Add(toOption);
    move.Options.Add(hashOption);
    move.Options.Add(noCommitOption);
    move.Options.Add(forceOption);
    move.SetAction(parse => MoveCommands.Run(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(idArgument) ?? "",
        parse.GetValue(treeOption),
        parse.GetValue(toOption),
        parse.GetValue(hashOption),
        parse.GetValue(noCommitOption),
        parse.GetValue(forceOption)));
    return move;
}

static Command BuildReviewCommand()
{
    var repoOption = RepoOption();
    var treeOption = new Option<string?>("--tree")
    {
        Description = "Task tree: default or a worktree folder name (required).",
    };
    var noteOption = new Option<string?>("--note")
    {
        Description = "Short line after the marker: what was done.",
    };
    var idArgument = new Argument<string>("number")
    {
        Description = "Task or subtask number: 211, 112.3.",
    };

    var review = new Command(
        "review",
        "Submit a task: marker in «Состояние работ», move to Review, commits and strict check.");
    review.Arguments.Add(idArgument);
    review.Options.Add(repoOption);
    review.Options.Add(treeOption);
    review.Options.Add(noteOption);
    review.SetAction(parse => ReviewCommands.Run(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(idArgument) ?? "",
        parse.GetValue(treeOption),
        parse.GetValue(noteOption)));
    return review;
}

static Command BuildCleanupCommand()
{
    var repoOption = RepoOption();
    var treeOption = new Option<string?>("--tree")
    {
        Description = "Tree: default or a worktree folder name (default: the main worktree).",
    };
    var dryRunOption = new Option<bool>("--dry-run")
    {
        Description = "Show the empty task folders without removing them.",
    };

    var cleanup = new Command(
        "cleanup",
        "Remove empty task folders left after moving the last task file out (all queues of one tree).");
    cleanup.Options.Add(repoOption);
    cleanup.Options.Add(treeOption);
    cleanup.Options.Add(dryRunOption);
    cleanup.SetAction(parse => CleanupCommands.Run(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(treeOption),
        parse.GetValue(dryRunOption)));
    return cleanup;
}

static Command BuildIndexCommand()
{
    var repoOption = new Option<string?>("--repo")
    {
        Description = "Repository root (default: upward from the exe directory to AGENTS.md).",
    };
    var jsonOption = new Option<bool>("--json") { Description = "Print JSON (same as the UI and MCP see)." };

    var index = new Command("index", "Task index across all worktrees.");
    index.Options.Add(repoOption);
    index.Options.Add(jsonOption);
    index.SetAction(parse => IndexCommands.Print(
        RepoRootPath(parse.GetValue(repoOption)),
        parse.GetValue(jsonOption)));
    return index;
}

static Command BuildMcpCommand()
{
    var repoOption = new Option<string?>("--repo")
    {
        Description = "Repository root (default: upward from the exe directory to AGENTS.md).",
    };

    var httpOption = new Option<bool>("--http")
    {
        Description = "Serve over HTTP on 127.0.0.1 instead of stdio (endpoint /mcp).",
    };
    var portOption = new Option<int>("--port")
    {
        Description = $"HTTP port on 127.0.0.1 (default {McpCommands.DefaultHttpPort}).",
        DefaultValueFactory = _ => McpCommands.DefaultHttpPort,
    };

    var mcp = new Command("mcp", "MCP server (stdio or --http): tasks from all worktrees.");
    mcp.Options.Add(repoOption);
    mcp.Options.Add(httpOption);
    mcp.Options.Add(portOption);
    mcp.SetAction(parse =>
    {
        var repoRoot = RepoRootPath(parse.GetValue(repoOption));
        return parse.GetValue(httpOption)
            ? McpCommands.RunHttpAsync(repoRoot, parse.GetValue(portOption)).GetAwaiter().GetResult()
            : McpCommands.RunAsync(repoRoot).GetAwaiter().GetResult();
    });
    return mcp;
}

static Command BuildUiCommand()
{
    var repoOption = RepoOption();
    var portOption = new Option<int>("--port")
    {
        Description = $"Port on 127.0.0.1 (default {UiHost.DefaultPort}).",
        DefaultValueFactory = _ => UiHost.DefaultPort,
    };
    var noBrowserOption = new Option<bool>("--no-browser")
    {
        Description = "Do not open the browser.",
    };

    var ui = new Command("ui", "Task viewer: tree, markdown, open in editor (read-only).");
    ui.Options.Add(repoOption);
    ui.Options.Add(portOption);
    ui.Options.Add(noBrowserOption);
    ui.SetAction(parse => UiCommands
        .RunAsync(
            RepoRootPath(parse.GetValue(repoOption)),
            parse.GetValue(portOption),
            parse.GetValue(noBrowserOption))
        .GetAwaiter()
        .GetResult());
    return ui;
}
