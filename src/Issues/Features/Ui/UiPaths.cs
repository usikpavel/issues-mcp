using Issues.Features.Index;

namespace Issues.Features.Ui;

/// <summary>Разобранный путь: дерево, относительный путь и полный путь файла — либо причина отказа.</summary>
public sealed record UiPathResult(string? TreeId, string? RelativePath, string? FullPath, string? Error)
{
    public bool IsOk => FullPath is not null;
}

/// <summary>
/// Проверка пути от UI. Два режима: `Resolve` — файл для правой панели (только `Issues/*.md`),
/// `ResolveOpen` — файл для открытия приложением по умолчанию (внутри корня дерева, расширение
/// из безопасного списка). Полный путь приводится до сравнения, поэтому `..` и абсолютные пути
/// наружу не проходят. Причины отказа — на языке страницы (`language`).
/// </summary>
public static class UiPaths
{
    /// <summary>Расширения, которые просмотрщик отдаёт системе: документы, данные, исходники и картинки.</summary>
    static readonly HashSet<string> OpenableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".txt", ".html", ".htm", ".pdf", ".json", ".xml", ".csv", ".log",
        ".cs", ".csproj", ".slnx", ".razor", ".js", ".css", ".sql",
        ".docx", ".xlsx", ".pptx", ".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp", ".bmp",
    };

    public static UiPathResult Resolve(
        IReadOnlyList<IndexTree> trees, string? treeId, string? relativePath, string? language = null)
    {
        var text = UiText.For(language);
        if (FindTree(trees, treeId, text, out var error) is not { } tree)
        {
            return new UiPathResult(null, null, null, error);
        }

        var result = ResolveInside(tree, relativePath, text);
        if (result.FullPath is not { } full)
        {
            return result;
        }

        if (!IsInside(full, Path.Combine(tree.Path, "Issues")))
        {
            return new UiPathResult(null, null, null, text.FileOutsideIssues);
        }

        if (!string.Equals(Path.GetExtension(full), ".md", StringComparison.OrdinalIgnoreCase))
        {
            return new UiPathResult(null, null, null, text.OnlyMarkdown);
        }

        return result;
    }

    /// <summary>Файл для открытия системным приложением: внутри дерева, расширение — из безопасного списка.</summary>
    public static UiPathResult ResolveOpen(
        IReadOnlyList<IndexTree> trees, string? treeId, string? relativePath, string? language = null)
    {
        var text = UiText.For(language);
        if (FindTree(trees, treeId, text, out var error) is not { } tree)
        {
            return new UiPathResult(null, null, null, error);
        }

        var result = ResolveInside(tree, relativePath, text);
        if (result.FullPath is not { } full)
        {
            return result;
        }

        var extension = Path.GetExtension(full);
        if (!OpenableExtensions.Contains(extension))
        {
            return new UiPathResult(null, null, null, text.ExtensionNotOpenable(extension));
        }

        return result;
    }

    static IndexTree? FindTree(IReadOnlyList<IndexTree> trees, string? treeId, UiText text, out string? error)
    {
        error = treeId is { Length: > 0 } ? null : text.TreeNotSpecified;
        if (error is not null)
        {
            return null;
        }

        var tree = trees.FirstOrDefault(item => string.Equals(item.Id, treeId, StringComparison.OrdinalIgnoreCase));
        error = tree is null ? text.TreeNotFound(treeId!) : null;
        return tree;
    }

    static UiPathResult ResolveInside(IndexTree tree, string? relativePath, UiText text)
    {
        if (relativePath is not { Length: > 0 })
        {
            return new UiPathResult(null, null, null, text.PathNotSpecified);
        }

        if (Path.IsPathRooted(relativePath))
        {
            return new UiPathResult(null, null, null, text.PathMustBeRelative);
        }

        var full = Path.GetFullPath(Path.Combine(tree.Path, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!IsInside(full, tree.Path))
        {
            return new UiPathResult(null, null, null, text.FileOutsideTree);
        }

        if (!File.Exists(full))
        {
            return new UiPathResult(null, null, null, text.FileNotFound);
        }

        return new UiPathResult(tree.Id, Path.GetRelativePath(tree.Path, full).Replace('\\', '/'), full, null);
    }

    static bool IsInside(string path, string root)
    {
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
