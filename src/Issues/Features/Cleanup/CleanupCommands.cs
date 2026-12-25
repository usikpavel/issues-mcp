using Issues.Common;
using Issues.Core.Features.Locate;
using Issues.Features.Index;

namespace Issues.Features.Cleanup;

/// <summary>
/// Команда cleanup: удалить опустевшие каталоги задач во всех очередях одного дерева.
/// Без `--tree` — основное дерево; `--dry-run` только показывает список.
/// </summary>
public static class CleanupCommands
{
    public static int Run(string repoRoot, string? tree, bool dryRun)
    {
        try
        {
            var index = IssueIndexBuilder.Build(repoRoot);
            var selected = SelectTree(index, tree);
            var issuesDir = Path.Combine(selected.Path, "Issues");
            var found = IssueFolderCleanup.FindEmpty(issuesDir);
            var removed = found;
            var warnings = new List<string>();
            if (!dryRun)
            {
                var result = IssueFolderCleanup.RemoveEmpty(issuesDir);
                removed = result.Removed;
                warnings.AddRange(result.Warnings);
            }

            var lines = new List<string>
            {
                $"tree: {selected.Id}",
                dryRun ? $"would remove: {found.Count}" : $"removed: {removed.Count}",
            };
            lines.AddRange(removed);
            ConsoleOutput.Write(ConsoleOutput.Lines(lines));
            foreach (var warning in warnings)
            {
                Console.Error.WriteLine($"cleanup: {warning}");
            }

            return 0;
        }
        catch (IssueCommandException ex)
        {
            Console.Error.WriteLine($"cleanup: {ex.Message}");
            return ex.Code;
        }
    }

    private static IndexTree SelectTree(IssueIndex index, string? tree)
    {
        if (tree is { Length: > 0 })
        {
            return TreeResolver.Find(index, tree)
                ?? throw new IssueCommandException($"tree «{tree}» not found; {TreeResolver.Hint(index)}", 2);
        }

        return index.Trees.FirstOrDefault(item => item.IsDefault)
            ?? index.Trees.FirstOrDefault()
            ?? throw new IssueCommandException("no worktrees found", 2);
    }
}
