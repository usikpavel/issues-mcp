using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Issues.Core.Features.Locate;
using Issues.Features.Index;
using Issues.Common;
using Issues.Core.Common;

namespace Issues.Features.Locate;

public sealed record IssueDto(
    string Id,
    int Number,
    string TreeId,
    string Queue,
    string Category,
    string Name,
    string RelativePath,
    string Path,
    string Hash,
    bool IsDirty,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Content = null);

/// <summary>
/// Команды find и show. Источник вхождений — индекс по всем деревьям, поэтому ответ не зависит от того,
/// из какого дерева запущена команда. Коды возврата: 0 — найдено, 1 — вход, 2 — не найдено,
/// 3 — несколько вхождений без --tree/--queue.
/// </summary>
public static class IssueQueryCommands
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int Find(
        string repoRoot,
        string number,
        string? queue,
        string? tree,
        bool json,
        string? category = null)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            return FindByCategory(repoRoot, queue, tree, category, json);
        }

        if (!TryFind(repoRoot, number, queue, tree, category, out var id, out var index, out var found))
        {
            return 1;
        }

        if (found.Count == 0)
        {
            Console.Error.WriteLine(
                $"issues: task {id.Normalized}{DescribeFilters(queue, tree, category)} not found; "
                + $"trees: {DescribeTrees(index)}");
            return 2;
        }

        if (json)
        {
            var items = found
                .Select(occurrence => ToDto(id, occurrence, RelativeToTree(index, occurrence)))
                .ToList();
            Console.WriteLine(JsonSerializer.Serialize(items, JsonOptions));
            return 0;
        }

        if (found.Count == 1)
        {
            Console.WriteLine(RelativeToTree(index, found[0]));
            if (!IsDefaultTree(index, found[0].TreeId))
            {
                Console.Error.WriteLine($"issues: file in worktree {found[0].TreeId} - the path is relative to it");
            }

            return 0;
        }

        ConsoleOutput.Write(ConsoleOutput.Lines(found.Select(occurrence =>
            $"{occurrence.TreeId} · {occurrence.Queue} · {RelativeToTree(index, occurrence)}")));

        Console.Error.WriteLine("issues: pass --tree <tree> or --queue <queue>");
        return 0;
    }

    public static int Show(
        string repoRoot,
        string number,
        string? queue,
        string? tree,
        bool pathOnly,
        bool json,
        string? category = null,
        bool hash = false)
    {
        if (!TryFind(repoRoot, number, queue, tree, category, out var id, out var index, out var found))
        {
            return 1;
        }

        if (found.Count == 0)
        {
            Console.Error.WriteLine($"issues: task {id.Normalized}{DescribeFilters(queue, tree, category)} not found");
            return 2;
        }

        if (found.Count > 1)
        {
            ConsoleOutput.Write(ConsoleOutput.Lines(found.Select(occurrence =>
                $"{occurrence.TreeId} · {occurrence.Queue} · {RelativeToTree(index, occurrence)}")));
            Console.Error.WriteLine(
                $"issues: number {id.Normalized} exists in several places - pass --tree or --queue");
            return 3;
        }

        var single = found[0];
        if (pathOnly && hash)
        {
            Console.Error.WriteLine("issues: --hash and --path-only cannot be combined");
            return 1;
        }

        if (pathOnly)
        {
            Console.WriteLine(single.FullPath);
            return 0;
        }

        if (hash)
        {
            ConsoleOutput.Write(ConsoleOutput.Lines(
            [
                $"path: {RelativeToTree(index, single)}",
                $"tree: {single.TreeId}",
                $"queue: {single.Queue}",
                $"sha256: {single.Hash}",
            ]));
            return 0;
        }

        var content = Utf8TextFile.Read(single.FullPath).Text;
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(
                ToDto(id, single, RelativeToTree(index, single), content),
                JsonOptions));
        }
        else
        {
            Console.Out.Write(content);
        }

        return 0;
    }

    /// <summary>Список файлов категории (без номера): тот же индекс, что у UI и MCP.</summary>
    private static int FindByCategory(
        string repoRoot,
        string? queue,
        string? tree,
        string? category,
        bool json)
    {
        if (category is not { Length: > 0 })
        {
            Console.Error.WriteLine("issues: pass a task number or --category");
            return 1;
        }

        string normalized;
        try
        {
            normalized = IssueCategories.Normalize(category);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            return 1;
        }

        if (!TryBuild(repoRoot, out var index))
        {
            return 1;
        }

        try
        {
            if (queue is { Length: > 0 })
            {
                IndexLookup.EnsureQueue(index, queue);
            }

            var matches = index.Issues
                .Where(issue => string.Equals(issue.Category, normalized, StringComparison.OrdinalIgnoreCase))
                .SelectMany(issue => IndexLookup
                    .Filter(index, issue.Occurrences, queue, tree)
                    .Select(occurrence => ToDto(
                        IssueId.Parse(issue.Id),
                        occurrence,
                        RelativeToTree(index, occurrence))))
                .ToList();

            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(matches, JsonOptions));
                return 0;
            }

            foreach (var match in matches)
            {
                Console.WriteLine($"{match.TreeId} · {match.Queue} · {match.RelativePath}");
            }

            return 0;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            return 1;
        }
    }

    private static bool TryFind(
        string repoRoot,
        string number,
        string? queue,
        string? tree,
        string? category,
        out IssueId id,
        out IssueIndex index,
        out IReadOnlyList<IndexOccurrence> found)
    {
        id = null!;
        index = null!;
        found = [];

        try
        {
            id = IssueId.Parse(number);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            return false;
        }

        string? normalizedCategory = null;
        if (category is { Length: > 0 })
        {
            try
            {
                normalizedCategory = IssueCategories.Normalize(category);
            }
            catch (ArgumentException ex)
            {
                Console.Error.WriteLine($"issues: {ex.Message}");
                return false;
            }
        }

        if (!TryBuild(repoRoot, out index))
        {
            return false;
        }

        try
        {
            if (queue is { Length: > 0 })
            {
                IndexLookup.EnsureQueue(index, queue);
            }

            found = IndexLookup.Find(index, id, queue, tree);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            return false;
        }

        if (normalizedCategory is not null)
        {
            found = found
                .Where(occurrence =>
                    string.Equals(occurrence.Category, normalizedCategory, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return true;
    }

    private static bool TryBuild(string repoRoot, out IssueIndex index)
    {
        try
        {
            index = IssueIndexBuilder.Build(repoRoot);
            return true;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            index = null!;
            return false;
        }
    }

    private static bool IsDefaultTree(IssueIndex index, string treeId)
        => index.Trees.Any(tree => tree.IsDefault && string.Equals(tree.Id, treeId, StringComparison.Ordinal));

    /// <summary>Путь файла от корня своего дерева — так его понимает `git` в этом дереве.</summary>
    private static string RelativeToTree(IssueIndex index, IndexOccurrence occurrence)
    {
        var tree = index.Trees.FirstOrDefault(item => string.Equals(item.Id, occurrence.TreeId, StringComparison.Ordinal));
        return tree is null
            ? occurrence.RelativePath
            : Path.GetRelativePath(tree.Path, occurrence.FullPath).Replace('\\', '/');
    }

    private static string DescribeFilters(string? queue, string? tree, string? category)
    {
        var parts = new List<string>();
        if (queue is { Length: > 0 })
        {
            parts.Add($"in queue «{queue}»");
        }

        if (tree is { Length: > 0 })
        {
            parts.Add($"in tree «{tree}»");
        }

        if (category is { Length: > 0 })
        {
            parts.Add($"category «{category}»");
        }

        return parts.Count == 0 ? string.Empty : " " + string.Join(", ", parts);
    }

    private static string DescribeTrees(IssueIndex index)
        => index.Trees.Count == 0
            ? "none"
            : string.Join(", ", index.Trees.Select(tree => tree.IsDefault ? $"{tree.Id} ({tree.Branch})" : tree.Id));

    private static IssueDto ToDto(
        IssueId id,
        IndexOccurrence occurrence,
        string relativePath,
        string? content = null)
        => new(
            id.Normalized,
            id.Number,
            occurrence.TreeId,
            occurrence.Queue,
            occurrence.Category,
            Path.GetFileName(occurrence.RelativePath),
            relativePath,
            occurrence.FullPath,
            occurrence.Hash,
            occurrence.IsDirty,
            content);
}
