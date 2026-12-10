using TUnit.Assertions;
using TUnit.Core;
using Issues.Common;

namespace Issues.Tests;

[NotInParallel]
public sealed class RepoLocatorTests
{
    [Test]
    public async Task Finds_Root_Above_Start()
    {
        using var repo = new TempRepo();
        repo.Write("AGENTS.md", "# инструкции");
        var nested = Path.Combine(repo.Root, "Issues", "In Progress", "181");
        Directory.CreateDirectory(nested);

        await Assert.That(RepoLocator.Find(nested)).IsEqualTo(repo.Root);
    }

    [Test]
    public async Task Start_Without_Agents_Returns_Null()
    {
        using var repo = new TempRepo();

        await Assert.That(RepoLocator.Find(repo.Root)).IsNull();
    }

    [Test]
    public async Task Nearby_Defaults_To_Current_Directory()
    {
        var previous = Directory.GetCurrentDirectory();
        using var repo = new TempRepo();
        repo.Write("AGENTS.md", "# инструкции");
        try
        {
            Directory.SetCurrentDirectory(repo.Root);

            await Assert.That(RepoLocator.FindNearby()).IsEqualTo(repo.Root);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }
    }

    [Test]
    public async Task Nearby_Falls_Back_To_Executable_Directory()
    {
        var previous = Directory.GetCurrentDirectory();
        using var repo = new TempRepo();
        try
        {
            Directory.SetCurrentDirectory(repo.Root);

            var root = RepoLocator.FindNearby();

            await Assert.That(root).IsNotNull();
            await Assert.That(File.Exists(Path.Combine(root, "AGENTS.md"))).IsTrue();
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }
    }

    [Test]
    public async Task Resolve_Uses_Environment_Variable_Before_Current_Directory()
    {
        var previous = Directory.GetCurrentDirectory();
        var previousRepo = Environment.GetEnvironmentVariable("ISSUES_REPO");
        using var environmentTree = new TempRepo();
        using var currentTree = new TempRepo();
        environmentTree.Write("AGENTS.md", "# инструменты");
        currentTree.Write("AGENTS.md", "# основное дерево");
        try
        {
            Environment.SetEnvironmentVariable("ISSUES_REPO", environmentTree.Root);
            Directory.SetCurrentDirectory(currentTree.Root);

            var root = RepoLocator.Resolve(null, Path.Combine(environmentTree.Root, "Tools", "issues"));

            await Assert.That(root).IsEqualTo(Path.GetFullPath(environmentTree.Root));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ISSUES_REPO", previousRepo);
            Directory.SetCurrentDirectory(previous);
        }
    }

    [Test]
    public async Task Resolve_Uses_Current_Directory_When_No_Explicit_Root()
    {
        var previous = Directory.GetCurrentDirectory();
        var previousRepo = Environment.GetEnvironmentVariable("ISSUES_REPO");
        using var executableTree = new TempRepo();
        using var currentTree = new TempRepo();
        executableTree.Write("AGENTS.md", "# инструменты");
        currentTree.Write("AGENTS.md", "# основное дерево");
        try
        {
            Environment.SetEnvironmentVariable("ISSUES_REPO", null);
            Directory.SetCurrentDirectory(currentTree.Root);

            var root = RepoLocator.Resolve(null, executableTree.Root);

            await Assert.That(root).IsEqualTo(Path.GetFullPath(currentTree.Root));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ISSUES_REPO", previousRepo);
            Directory.SetCurrentDirectory(previous);
        }
    }

    [Test]
    public async Task Resolve_Falls_Back_To_Exe_Directory()
    {
        var previous = Directory.GetCurrentDirectory();
        var previousRepo = Environment.GetEnvironmentVariable("ISSUES_REPO");
        using var executableTree = new TempRepo();
        using var currentTree = new TempRepo();
        executableTree.Write("AGENTS.md", "# инструменты");
        try
        {
            Environment.SetEnvironmentVariable("ISSUES_REPO", null);
            Directory.SetCurrentDirectory(currentTree.Root);

            var root = RepoLocator.Resolve(null, Path.Combine(executableTree.Root, "Tools", "issues"));

            await Assert.That(root).IsEqualTo(Path.GetFullPath(executableTree.Root));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ISSUES_REPO", previousRepo);
            Directory.SetCurrentDirectory(previous);
        }
    }

    [Test]
    public async Task Resolve_Prefers_Explicit_Repo()
    {
        using var executableTree = new TempRepo();
        using var explicitTree = new TempRepo();
        executableTree.Write("AGENTS.md", "# инструменты");

        var root = RepoLocator.Resolve(explicitTree.Root, executableTree.Root);

        await Assert.That(root).IsEqualTo(Path.GetFullPath(explicitTree.Root));
    }
}
