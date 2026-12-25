using System.Text.RegularExpressions;

namespace Issues.Core.Features.Locate;

/// <summary>Что убрала очистка: пути удалённых каталогов (от `Issues/`) и предупреждения по неудалённым.</summary>
public sealed record IssueFolderCleanupResult(IReadOnlyList<string> Removed, IReadOnlyList<string> Warnings);

/// <summary>
/// Опустевшие каталоги задач: `git mv` переносит файл и оставляет пустой каталог на диске — git
/// каталоги не хранит. Правило одно для всех очередей: удалить полностью пустой каталог с числовым
/// именем (`NNN`, `NNN.M`) внутри очереди. Каталоги с любыми файлами и каталоги очередей не трогаем.
/// </summary>
public static partial class IssueFolderCleanup
{
    [GeneratedRegex(@"^\d+(?:\.\d+)*$")]
    private static partial Regex TaskFolderName();

    /// <summary>
    /// Пустые каталоги задач во всех очередях `Issues/` (пути относительно `Issues/`), без удаления.
    /// Вложенные каталоги идут раньше внешних.
    /// </summary>
    public static IReadOnlyList<string> FindEmpty(string issuesDir)
    {
        if (!Directory.Exists(issuesDir))
        {
            return [];
        }

        var empty = new List<string>();
        foreach (var queueDir in Directory.EnumerateDirectories(issuesDir)
                     .OrderBy(dir => Path.GetFileName(dir), StringComparer.Ordinal))
        {
            foreach (var taskDir in Directory.EnumerateDirectories(queueDir)
                         .OrderBy(dir => Path.GetFileName(dir), StringComparer.Ordinal))
            {
                if (TaskFolderName().IsMatch(Path.GetFileName(taskDir)))
                {
                    CollectEmptyTaskFolders(taskDir, issuesDir, empty);
                }
            }
        }

        return empty;
    }

    /// <summary>
    /// Удаляет пустые каталоги задач во всех очередях `Issues/`. Каталог, который не удалось удалить,
    /// попадает в предупреждения, остальные удаляются дальше.
    /// </summary>
    public static IssueFolderCleanupResult RemoveEmpty(string issuesDir)
    {
        var removed = new List<string>();
        var warnings = new List<string>();
        foreach (var relative in FindEmpty(issuesDir))
        {
            var fullPath = Path.Combine(issuesDir, relative.Replace('/', Path.DirectorySeparatorChar));
            try
            {
                Directory.Delete(fullPath);
                removed.Add(relative);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                warnings.Add($"{relative}: {ex.Message}");
            }
        }

        return new IssueFolderCleanupResult(removed, warnings);
    }

    /// <summary>Каталог задачи пустой, если в нём нет файлов и все вложенные каталоги задач тоже пустые.</summary>
    private static bool CollectEmptyTaskFolders(string taskDir, string issuesDir, List<string> empty)
    {
        var removable = true;
        foreach (var entry in Directory.EnumerateFileSystemEntries(taskDir))
        {
            if (Directory.Exists(entry) && TaskFolderName().IsMatch(Path.GetFileName(entry)))
            {
                if (!CollectEmptyTaskFolders(entry, issuesDir, empty))
                {
                    removable = false;
                }
            }
            else
            {
                removable = false;
            }
        }

        if (removable)
        {
            empty.Add(Path.GetRelativePath(issuesDir, taskDir).Replace('\\', '/'));
        }

        return removable;
    }
}
