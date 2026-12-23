using System.Text.Encodings.Web;
using System.Text.Json;
using Issues.Core.Features.Locate;
using Issues.Features.Index;
using Issues.Common;

namespace Issues.Features.Resume;

/// <summary>
/// Команда `resume`: паспорт задачи без текста задачи. Коды возврата: 0 — паспорт, 1 — неверный вход,
/// 2 — задачи нет ни в одном дереве.
/// </summary>
public static class ResumeCommands
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int Print(string repoRoot, string number, bool json, bool full)
    {
        IssueId id;
        try
        {
            id = IssueId.Parse(number);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            return 1;
        }

        IssueIndex index;
        try
        {
            index = IssueIndexBuilder.Build(repoRoot);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"issues: {ex.Message}");
            return 1;
        }

        var baseBranch = BaseBranchResolver.Resolve(repoRoot);
        var passport = TaskPassportBuilder.Build(index, id, full, baseBranch);
        if (passport is null)
        {
            Console.Error.WriteLine($"issues: task {id.Normalized} not found in any worktree");
            return 2;
        }

        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(passport, JsonOptions));
            return 0;
        }

        ConsoleOutput.Write(ConsoleOutput.Lines(Lines(passport)));

        return 0;
    }

    private static IEnumerable<string> Lines(TaskPassport passport)
    {
        yield return $"{passport.Id} · {passport.Category} — {ShortTitle(passport)}";
        yield return $"tree: {passport.Tree ?? "—"} · branch: {passport.Branch ?? "not created"} · "
            + $"{AheadBehind(passport)} · issue-file changes: {(passport.HasDirtyIssueFiles ? "yes" : "no")}";
        yield return $"occurrences: {Join(passport.Occurrences.Select(item => $"{item.Queue} ({item.TreeId})"))}";
        yield return $"subtasks: {Join(passport.Subtasks.Select(item => $"{item.Id} ({item.Queue})"))} · "
            + $"materials: {passport.Materials.Count}";
        yield return "commits:";

        if (passport.Commits.Count == 0)
        {
            yield return "  —";
        }
        else
        {
            foreach (var commit in passport.Commits)
            {
                yield return $"  {commit.Hash} {commit.Subject}";
            }
        }

        yield return $"counter: {passport.Counter} · task warnings: {passport.Warnings.Count}";

        if (passport.DiffStat is { Count: > 0 } diffStat)
        {
            yield return "diff:";
            foreach (var line in diffStat)
            {
                yield return $"  {line}";
            }
        }

        yield return $"file: {passport.Path}";
    }

    private static string AheadBehind(TaskPassport passport)
        => passport.Ahead is null
            ? $"vs {passport.BaseBranch}: —"
            : $"+{passport.Ahead}/−{passport.Behind} vs {passport.BaseBranch}";

    private static string Join(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count == 0 ? "—" : string.Join(", ", list);
    }

    /// <summary>Название без номера и категории: `191.2. Infra — паспорт` → `паспорт`.</summary>
    private static string ShortTitle(TaskPassport passport)
    {
        var title = passport.Title;
        var prefix = $"{passport.Id}.";
        if (title.StartsWith(prefix, StringComparison.Ordinal))
        {
            title = title[prefix.Length..].TrimStart();
        }

        var dash = title.IndexOf(" — ", StringComparison.Ordinal);
        if (dash < 0)
        {
            dash = title.IndexOf(" - ", StringComparison.Ordinal);
        }

        return dash < 0 ? title : title[(dash + 3)..].Trim();
    }
}
