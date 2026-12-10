namespace Issues.Common;

/// <summary>
/// Finds the repository root. The marker is `AGENTS.md`. The order is: an explicit `--repo` value,
/// the `ISSUES_REPO` environment variable, the current directory, the exe directory.
/// </summary>
public static class RepoLocator
{
    public static string? Find(string startDirectory, string marker = "AGENTS.md")
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, marker)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    /// <summary>The tree that contains the executable.</summary>
    public static string? FindFromExe(string marker = "AGENTS.md")
        => Find(AppContext.BaseDirectory, marker);

    /// <summary>The tree of the agent: the current directory first, then the exe directory.</summary>
    public static string? FindNearby(string marker = "AGENTS.md")
        => Find(Directory.GetCurrentDirectory(), marker) ?? FindFromExe(marker);

    /// <summary>
    /// Resolves the repository root. `--repo` wins. Then `ISSUES_REPO` (set by the harness wrapper), so a
    /// worktree command stays on its own tree even when the process current directory is the main tree.
    /// Then the current directory and the exe directory.
    /// </summary>
    public static string? Resolve(string? repo, string exeDirectory, string marker = "AGENTS.md")
    {
        if (repo is { Length: > 0 })
        {
            return Path.GetFullPath(repo);
        }

        var fromEnvironment = Environment.GetEnvironmentVariable("ISSUES_REPO");
        if (fromEnvironment is { Length: > 0 })
        {
            return Path.GetFullPath(fromEnvironment);
        }

        return Find(Directory.GetCurrentDirectory(), marker) ?? Find(exeDirectory, marker);
    }
}
