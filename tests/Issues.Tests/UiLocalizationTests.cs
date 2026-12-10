using System.Text.Json;
using System.Text.RegularExpressions;
using Issues.Features.Index;
using Issues.Features.Ui;
using TUnit.Assertions;
using TUnit.Core;

namespace Issues.Tests;

public sealed class UiLocalizationTests
{
    [Test]
    public async Task UiPaths_Reports_Reason_In_English_By_Default()
    {
        using var repo = new TempRepo();

        var result = UiPaths.ResolveOpen(Trees(repo.Root), "default", "Temp/acts/missing.html");

        await Assert.That(result.Error).IsEqualTo("file not found");
    }

    [Test]
    public async Task UiPaths_Reports_Reason_In_Russian()
    {
        using var repo = new TempRepo();

        var result = UiPaths.ResolveOpen(Trees(repo.Root), "default", "Temp/acts/missing.html", "ru");

        await Assert.That(result.Error).IsEqualTo("файл не найден");
    }

    [Test]
    public async Task MarkdownRenderer_Uses_Language_For_Missing_Link()
    {
        using var repo = new TempRepo();
        const string markdown = "[акт](<Temp/acts/missing.html>)";

        var english = MarkdownRenderer.Render(markdown, repo.Root);
        var russian = MarkdownRenderer.Render(markdown, repo.Root, "ru");

        await Assert.That(english.Contains("<span class=\"link-state\" title=\"file not found\">")).IsTrue();
        await Assert.That(english.Contains("(file not found)")).IsTrue();
        await Assert.That(russian.Contains("<span class=\"link-state\" title=\"файл не найден\">")).IsTrue();
        await Assert.That(russian.Contains("(файл не найден)")).IsTrue();
    }

    [Test]
    public async Task Dictionaries_Have_Same_Keys_And_Placeholders()
    {
        var (en, ru) = ReadDictionaries();

        await Assert.That(string.Join(",", en.Keys.OrderBy(key => key, StringComparer.Ordinal)))
            .IsEqualTo(string.Join(",", ru.Keys.OrderBy(key => key, StringComparer.Ordinal)));

        foreach (var (key, value) in en)
        {
            await Assert.That(value.Length > 0).IsTrue();
            await Assert.That(ru[key].Length > 0).IsTrue();
            await Assert.That(string.Join(",", Placeholders(value)))
                .IsEqualTo(string.Join(",", Placeholders(ru[key])));
        }
    }

    [Test]
    public async Task Every_Data_Attribute_Key_Exists_In_Dictionaries()
    {
        var (en, ru) = ReadDictionaries();
        var html = File.ReadAllText(Path.Combine(WebRoot(), "index.html"));
        var keys = Regex.Matches(html, "data-i18n(?:-title|-aria-label|-placeholder)?=\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await Assert.That(keys.Count).IsGreaterThan(0);
        foreach (var key in keys)
        {
            await Assert.That(en.ContainsKey(key)).IsTrue();
            await Assert.That(ru.ContainsKey(key)).IsTrue();
        }
    }

    [Test]
    public async Task Every_Translation_Key_Is_Used()
    {
        var (en, ru) = ReadDictionaries();
        var sources = File.ReadAllText(Path.Combine(WebRoot(), "index.html"))
            + File.ReadAllText(Path.Combine(WebRoot(), "app.js"))
            + File.ReadAllText(Path.Combine(WebRoot(), "view-model.js"));

        foreach (var key in en.Keys)
        {
            await Assert.That(ru.ContainsKey(key)).IsTrue();
            if (key.StartsWith("warning.", StringComparison.Ordinal))
            {
                continue; // ключ собирается из кода: `'warning.' + warning.kind`
            }

            var used = sources.Contains('"' + key + '"', StringComparison.Ordinal)
                || sources.Contains('\'' + key + '\'', StringComparison.Ordinal);
            await Assert.That(used).IsTrue();
        }
    }

    [Test]
    public async Task Every_Translation_Literal_Exists_In_Dictionaries()
    {
        var (en, ru) = ReadDictionaries();
        string[] prefixes =
        [
            "header.", "list.", "splitter.", "reader.", "summary.", "toast.", "meta.", "menu.",
            "categories.", "sort.", "view.", "preset.", "chips.", "tree.", "node.", "relative.",
        ];

        foreach (var file in new[] { "app.js", "view-model.js" })
        {
            var source = File.ReadAllText(Path.Combine(WebRoot(), file));
            foreach (Match match in Regex.Matches(source, "'([a-z][a-z0-9-]*(?:\\.[a-z0-9-]+)+)'"))
            {
                var key = match.Groups[1].Value;
                if (!prefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    continue;
                }

                await Assert.That(en.ContainsKey(key)).IsTrue();
                await Assert.That(ru.ContainsKey(key)).IsTrue();
            }
        }
    }

    [Test]
    public async Task Warning_Kinds_Have_Translation_Keys()
    {
        var (en, ru) = ReadDictionaries();

        foreach (var kind in IndexWarningKind.All)
        {
            var key = "warning." + kind;
            await Assert.That(en.ContainsKey(key)).IsTrue();
            await Assert.That(ru.ContainsKey(key)).IsTrue();
        }
    }

    [Test]
    public async Task Language_Change_Notifies_The_Page()
    {
        var scripts = File.ReadAllText(Path.Combine(WebRoot(), "i18n.js"));
        var app = File.ReadAllText(Path.Combine(WebRoot(), "app.js"));

        // Ошибка 09.12.2026: событие уходило в window, а слушатель стоял на document —
        // кнопка языка и динамические подписи не обновлялись после переключения.
        await Assert.That(scripts.Contains("document.dispatchEvent(new CustomEvent('i18n:changed'))")).IsTrue();
        await Assert.That(app.Contains("document.addEventListener('i18n:changed'")).IsTrue();
    }

    [Test]
    public async Task Default_Language_Is_English()
    {
        var scripts = File.ReadAllText(Path.Combine(WebRoot(), "i18n.js"));

        await Assert.That(scripts.Contains("const DEFAULT_LANG = 'en';")).IsTrue();
        await Assert.That(scripts.Contains("navigator.language")).IsFalse();
    }

    static (Dictionary<string, string> En, Dictionary<string, string> Ru) ReadDictionaries()
    {
        var root = Path.Combine(WebRoot(), "i18n");
        return (Read(Path.Combine(root, "en.json")), Read(Path.Combine(root, "ru.json")));
    }

    static Dictionary<string, string> Read(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.EnumerateObject()
            .ToDictionary(
                property => property.Name,
                property => property.Value.GetString() ?? string.Empty,
                StringComparer.Ordinal);
    }

    static IReadOnlyList<string> Placeholders(string value)
        => Regex.Matches(value, "\\{(\\w+)\\}")
            .Select(match => match.Groups[1].Value)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

    static string WebRoot() => Path.Combine(AppContext.BaseDirectory, "wwwroot");

    static IReadOnlyList<IndexTree> Trees(string root)
        => [new IndexTree("default", root, "dev", true, [])];
}
