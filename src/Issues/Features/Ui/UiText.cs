namespace Issues.Features.Ui;

/// <summary>
/// Тексты просмотрщика, которые готовит сервер: причины отказа путей и подписи markdown.
/// Язык выбирает страница полем `lang`; пустое или неизвестное значение — английский.
/// </summary>
public sealed class UiText
{
    public static readonly UiText English = new()
    {
        PathUnresolved = "could not parse the file path",
        FileOutsideIssues = "file is outside the Issues directory of this tree",
        OnlyMarkdown = "only .md files can be viewed",
        ExtensionNotOpenableFormat = "extension \"{0}\" cannot be opened from the viewer",
        TreeNotSpecified = "tree is not specified",
        TreeNotFoundFormat = "tree \"{0}\" was not found",
        PathNotSpecified = "file path is not specified",
        PathMustBeRelative = "path must be relative to the tree root",
        FileOutsideTree = "file is outside the tree",
        FileNotFound = "file not found",
    };

    public static readonly UiText Russian = new()
    {
        PathUnresolved = "не удалось разобрать путь",
        FileOutsideIssues = "файл вне каталога Issues этого дерева",
        OnlyMarkdown = "просматриваются только файлы .md",
        ExtensionNotOpenableFormat = "расширение «{0}» не открывается из просмотрщика",
        TreeNotSpecified = "не указано дерево",
        TreeNotFoundFormat = "дерево «{0}» не найдено",
        PathNotSpecified = "не указан путь файла",
        PathMustBeRelative = "путь должен быть относительным от корня дерева",
        FileOutsideTree = "файл вне дерева",
        FileNotFound = "файл не найден",
    };

    public required string PathUnresolved { get; init; }

    public required string FileOutsideIssues { get; init; }

    public required string OnlyMarkdown { get; init; }

    public required string ExtensionNotOpenableFormat { get; init; }

    public required string TreeNotSpecified { get; init; }

    public required string TreeNotFoundFormat { get; init; }

    public required string PathNotSpecified { get; init; }

    public required string PathMustBeRelative { get; init; }

    public required string FileOutsideTree { get; init; }

    public required string FileNotFound { get; init; }

    /// <summary>Тексты для языка страницы: `ru` — русский, всё остальное — английский.</summary>
    public static UiText For(string? language)
        => string.Equals(language, "ru", StringComparison.OrdinalIgnoreCase) ? Russian : English;

    public string TreeNotFound(string treeId) => string.Format(TreeNotFoundFormat, treeId);

    public string ExtensionNotOpenable(string extension) => string.Format(ExtensionNotOpenableFormat, extension);
}
