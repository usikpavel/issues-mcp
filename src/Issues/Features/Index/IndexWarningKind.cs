namespace Issues.Features.Index;

/// <summary>
/// Коды предупреждений индекса. Страница переводит предупреждение по ключу `warning.{Kind}`,
/// поэтому коды — часть контракта UI: меняя код, правьте словари `wwwroot/i18n`.
/// </summary>
public static class IndexWarningKind
{
    public const string NoNumberFile = "no-number-file";
    public const string DuplicateInTree = "duplicate-in-tree";
    public const string QueueDiffers = "queue-differs";
    public const string CounterBehind = "counter-behind";

    public static readonly IReadOnlyList<string> All =
        [NoNumberFile, DuplicateInTree, QueueDiffers, CounterBehind];
}
