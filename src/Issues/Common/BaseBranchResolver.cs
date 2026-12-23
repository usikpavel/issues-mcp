using System.Text.Json;

namespace Issues.Common;

/// <summary>
/// Base branch of the project from `.solodotnetharness/harness.json` (`baseBranch`). An explicit `--base`
/// wins; a missing file or field means `dev` (the harness default). An empty or broken field is an error.
/// </summary>
public static class BaseBranchResolver
{
    public const string Default = "dev";

    private const string RelativePath = ".solodotnetharness/harness.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string Resolve(string repoRoot, string? explicitBase = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitBase))
            return explicitBase.Trim();

        var configured = ReadConfigured(repoRoot);
        if (configured is null)
            return Default;
        if (string.IsNullOrWhiteSpace(configured))
            throw new InvalidOperationException($"{RelativePath}: field baseBranch is empty");

        return configured.Trim();
    }

    private static string? ReadConfigured(string repoRoot)
    {
        var path = Path.Combine(repoRoot, ".solodotnetharness", "harness.json");
        if (!File.Exists(path))
            return null;

        try
        {
            return JsonSerializer.Deserialize<HarnessDto>(File.ReadAllText(path), JsonOptions)?.BaseBranch;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"{RelativePath}: invalid JSON - {ex.Message}", ex);
        }
    }

    private sealed class HarnessDto
    {
        public string? BaseBranch { get; set; }
    }
}
