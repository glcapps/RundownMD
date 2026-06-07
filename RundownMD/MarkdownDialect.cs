namespace RundownMD;

public static class MarkdownDialect
{
    public const string CodeblockSettingsYaml = "codeblock-settings-yaml";
    public const string CodeblockOutputYaml = "codeblock-output-yaml";
    public const string DocumentSettingsYaml = "document-settings-yaml";

    private static readonly Dictionary<string, string> LanguageAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cs"] = "csharp",
        ["c#"] = "csharp",
        ["csharp"] = "csharp",
        ["js"] = "javascript",
        ["javascript"] = "javascript",
        ["py"] = "python",
        ["python"] = "python",
        ["fs"] = "fsharp",
        ["fsx"] = "fsharp",
        ["fsharp"] = "fsharp",
        ["ts"] = "typescript",
        ["typescript"] = "typescript",
        ["sh"] = "bash",
        ["bash"] = "bash",
        ["ps1"] = "powershell",
        ["pwsh"] = "powershell",
        ["powershell"] = "powershell",
        ["md"] = "markdown",
        ["markdown"] = "markdown",
    };

    public static bool IsMetadataFence(string language) =>
        language.Equals(CodeblockSettingsYaml, StringComparison.OrdinalIgnoreCase) ||
        language.Equals(CodeblockOutputYaml, StringComparison.OrdinalIgnoreCase) ||
        language.Equals(DocumentSettingsYaml, StringComparison.OrdinalIgnoreCase);

    public static string NormalizeLanguage(string language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return string.Empty;
        }

        return LanguageAliases.TryGetValue(language.Trim(), out var normalized)
            ? normalized
            : language.Trim();
    }

    public static IReadOnlyDictionary<string, string> GetLanguageAliases() => LanguageAliases;
}
