using Issues.Common;
using TUnit.Assertions;
using TUnit.Core;

namespace Issues.Tests;

public sealed class BaseBranchResolverTests
{
    [Test]
    public async Task Missing_harness_file_falls_back_to_dev()
    {
        using var repo = new TempRepo();

        await Assert.That(BaseBranchResolver.Resolve(repo.Root)).IsEqualTo("dev");
    }

    [Test]
    public async Task Harness_base_branch_is_used()
    {
        using var repo = new TempRepo();
        repo.Write(".solodotnetharness/harness.json", """{ "baseBranch": "master" }""");

        await Assert.That(BaseBranchResolver.Resolve(repo.Root)).IsEqualTo("master");
    }

    [Test]
    public async Task Explicit_base_wins_over_harness_json()
    {
        using var repo = new TempRepo();
        repo.Write(".solodotnetharness/harness.json", """{ "baseBranch": "master" }""");

        await Assert.That(BaseBranchResolver.Resolve(repo.Root, "release")).IsEqualTo("release");
    }

    [Test]
    public async Task Missing_field_falls_back_to_dev()
    {
        using var repo = new TempRepo();
        repo.Write(
            ".solodotnetharness/harness.json",
            """{ "solution": "Source Code/Source Code.slnx" }""");

        await Assert.That(BaseBranchResolver.Resolve(repo.Root)).IsEqualTo("dev");
    }

    [Test]
    public async Task Empty_base_branch_throws()
    {
        using var repo = new TempRepo();
        repo.Write(".solodotnetharness/harness.json", """{ "baseBranch": "" }""");

        await Assert.That(() => BaseBranchResolver.Resolve(repo.Root)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Broken_json_throws()
    {
        using var repo = new TempRepo();
        repo.Write(".solodotnetharness/harness.json", "{");

        await Assert.That(() => BaseBranchResolver.Resolve(repo.Root)).Throws<InvalidOperationException>();
    }
}
