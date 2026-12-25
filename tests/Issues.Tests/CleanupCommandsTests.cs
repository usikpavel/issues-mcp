using Issues.Features.Cleanup;
using TUnit.Assertions;
using TUnit.Core;

namespace Issues.Tests;

/// <summary>Команда cleanup: пустые каталоги задач одного дерева, `--dry-run` и выбор дерева.</summary>
[NotInParallel]
public sealed class CleanupCommandsTests
{
    [Test]
    public async Task Cleanup_Removes_Empty_Task_Folders_And_Prints_Them()
    {
        using var repo = CreateRepo();
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Review", "086"));
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Backlog", "011"));

        var result = Run(() => CleanupCommands.Run(repo.Root, null, dryRun: false));

        await Assert.That(result.Code).IsEqualTo(0);
        await Assert.That(result.Output).Contains("tree: default");
        await Assert.That(result.Output).Contains("removed: 2");
        await Assert.That(result.Output).Contains("Backlog/011");
        await Assert.That(result.Output).Contains("Review/086");
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Review", "086"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Backlog", "011"))).IsFalse();
        await Assert.That(repo.GitOutput("status", "--porcelain").Trim()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Cleanup_DryRun_Lists_Without_Removing()
    {
        using var repo = CreateRepo();
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Review", "086"));

        var result = Run(() => CleanupCommands.Run(repo.Root, null, dryRun: true));

        await Assert.That(result.Code).IsEqualTo(0);
        await Assert.That(result.Output).Contains("would remove: 1");
        await Assert.That(result.Output).Contains("Review/086");
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Review", "086"))).IsTrue();
    }

    [Test]
    public async Task Cleanup_Selects_Worktree_By_Tree()
    {
        using var repo = CreateRepo();
        var worktree = repo.AddWorktree("issue/100-example", "wt-100");
        Directory.CreateDirectory(Path.Combine(worktree, "Issues", "Review", "100"));
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Review", "086"));

        var result = Run(() => CleanupCommands.Run(repo.Root, Path.GetFileName(worktree), dryRun: false));

        await Assert.That(result.Code).IsEqualTo(0);
        await Assert.That(result.Output).Contains($"tree: {Path.GetFileName(worktree)}");
        await Assert.That(Directory.Exists(Path.Combine(worktree, "Issues", "Review", "100"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Review", "086"))).IsTrue();
    }

    [Test]
    public async Task Cleanup_Unknown_Tree_Returns_Not_Found()
    {
        using var repo = CreateRepo();

        var result = Run(() => CleanupCommands.Run(repo.Root, "no-such-tree", dryRun: false));

        await Assert.That(result.Code).IsEqualTo(2);
        await Assert.That(result.Error).Contains("no-such-tree");
    }

    [Test]
    public async Task Cleanup_Keeps_Folders_With_Files()
    {
        using var repo = CreateRepo();
        repo.Write("Issues/Backlog/028/patch.txt", "patch\n");
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Backlog", "086"));

        var result = Run(() => CleanupCommands.Run(repo.Root, null, dryRun: false));

        await Assert.That(result.Code).IsEqualTo(0);
        await Assert.That(result.Output).Contains("removed: 1");
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Backlog", "028"))).IsTrue();
    }

    private static TempGitRepo CreateRepo()
    {
        var repo = new TempGitRepo("dev");
        repo.Write("Issues/COUNTER.md", "counter: 100\n\n100\n");
        repo.Write("Issues/Backlog/100. Feat - example.md", "# 100. Feat — example\n");
        repo.Commit("init");
        return repo;
    }

    private static (int Code, string Output, string Error) Run(Func<int> action)
    {
#pragma warning disable TUnit0055 // перехват Console — единственный способ проверить вывод CLI
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            var code = action();
            return (code, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
#pragma warning restore TUnit0055
    }
}
