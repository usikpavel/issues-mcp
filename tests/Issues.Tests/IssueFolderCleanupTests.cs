using Issues.Core.Features.Locate;
using TUnit.Assertions;
using TUnit.Core;

namespace Issues.Tests;

/// <summary>Очистка опустевших каталогов задач: только числовые каталоги, только пустые, все очереди.</summary>
public sealed class IssueFolderCleanupTests
{
    [Test]
    public async Task Removes_Empty_Task_Folders_In_All_Queues()
    {
        using var repo = new TempRepo();
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Review", "086"));
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "In Progress", "044"));
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Backlog", "086"));
        repo.Write("Issues/Done/096. Infra - example.md", "# 096\n");
        var issuesDir = Path.Combine(repo.Root, "Issues");

        var result = IssueFolderCleanup.RemoveEmpty(issuesDir);

        await Assert.That(string.Join(", ", result.Removed))
            .IsEqualTo("Backlog/086, In Progress/044, Review/086");
        await Assert.That(result.Warnings.Count).IsEqualTo(0);
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Review", "086"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "In Progress", "044"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Backlog", "086"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Review"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(issuesDir, "Done", "096. Infra - example.md"))).IsTrue();
    }

    [Test]
    public async Task Keeps_Folders_With_Files_And_Non_Numeric_Empty_Folders()
    {
        using var repo = new TempRepo();
        repo.Write("Issues/Backlog/028/tool-run.patch", "patch\n");
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Backlog", "notes"));
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Backlog", "086"));
        var issuesDir = Path.Combine(repo.Root, "Issues");

        var result = IssueFolderCleanup.RemoveEmpty(issuesDir);

        await Assert.That(string.Join(", ", result.Removed)).IsEqualTo("Backlog/086");
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Backlog", "028"))).IsTrue();
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Backlog", "notes"))).IsTrue();
    }

    [Test]
    public async Task Removes_Nested_Empty_Task_Folders_Bottom_Up()
    {
        using var repo = new TempRepo();
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Review", "100", "100.1"));
        var issuesDir = Path.Combine(repo.Root, "Issues");

        var result = IssueFolderCleanup.RemoveEmpty(issuesDir);

        await Assert.That(string.Join(", ", result.Removed))
            .IsEqualTo("Review/100/100.1, Review/100");
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Review", "100"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Review"))).IsTrue();
    }

    [Test]
    public async Task Keeps_Task_Folder_With_File_In_Nested_Folder()
    {
        using var repo = new TempRepo();
        repo.Write("Issues/Review/100/100.1/100.1.1. Sub.md", "# 100.1.1\n");
        var issuesDir = Path.Combine(repo.Root, "Issues");

        var found = IssueFolderCleanup.FindEmpty(issuesDir);
        var result = IssueFolderCleanup.RemoveEmpty(issuesDir);

        await Assert.That(found.Count).IsEqualTo(0);
        await Assert.That(result.Removed.Count).IsEqualTo(0);
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Review", "100", "100.1"))).IsTrue();
    }

    [Test]
    public async Task FindEmpty_Does_Not_Remove_Folders()
    {
        using var repo = new TempRepo();
        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Review", "086"));
        var issuesDir = Path.Combine(repo.Root, "Issues");

        var found = IssueFolderCleanup.FindEmpty(issuesDir);

        await Assert.That(string.Join(", ", found)).IsEqualTo("Review/086");
        await Assert.That(Directory.Exists(Path.Combine(issuesDir, "Review", "086"))).IsTrue();
    }

    [Test]
    public async Task RemoveEmpty_Without_Issues_Folder_Returns_Empty()
    {
        using var repo = new TempRepo();

        var result = IssueFolderCleanup.RemoveEmpty(Path.Combine(repo.Root, "Issues"));

        await Assert.That(result.Removed.Count).IsEqualTo(0);
        await Assert.That(result.Warnings.Count).IsEqualTo(0);
    }
}
