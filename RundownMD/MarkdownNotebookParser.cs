using System.Collections.ObjectModel;
using RundownMD.Internal;

namespace RundownMD;

public static class MarkdownNotebookParser
{
    public static ConversionResult<NotebookDocument> Parse(string markdown, MarkdownParserOptions? options = null)
    {
        options ??= new MarkdownParserOptions();

        var normalized = markdown.Replace("\r\n", "\n", StringComparison.Ordinal);
        var lines = normalized.Split('\n');
        var diagnostics = new List<ConversionDiagnostic>();
        var blocks = new List<NotebookBlock>();
        var codeBlocks = new List<CodeBlock>();
        var markdownBuffer = new List<string>();
        Dictionary<string, object?>? pendingSettings = null;
        Dictionary<string, object?>? documentSettings = null;
        Dictionary<string, object?>? pendingOutputSettings = null;
        var nextGeneratedId = 1;

        for (var index = 0; index < lines.Length; index++)
        {
            if (!TryParseFence(lines[index], out var fence))
            {
                markdownBuffer.Add(lines[index]);
                continue;
            }

            FlushMarkdown(markdownBuffer, blocks);

            var contentLines = new List<string>();
            var contentStartLine = index + 2;
            var closed = false;

            for (index++; index < lines.Length; index++)
            {
                if (IsClosingFence(lines[index], fence.MarkerLength))
                {
                    closed = true;
                    break;
                }

                contentLines.Add(lines[index]);
            }

            if (!closed)
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "MD001",
                    Message = $"Unclosed fenced block for '{fence.Info}'.",
                    Span = new SourceSpan(contentStartLine - 1, lines.Length),
                });
            }

            var content = string.Join("\n", contentLines);
            var language = fence.Info;

            if (pendingOutputSettings is not null)
            {
                var output = CreateOutput(pendingOutputSettings, language, content, codeBlocks, diagnostics, contentStartLine, index + 1);
                if (output is not null)
                {
                    AttachOutput(blocks, output);
                }

                pendingOutputSettings = null;
                continue;
            }

            if (language.Equals(MarkdownDialect.CodeblockSettingsYaml, StringComparison.OrdinalIgnoreCase))
            {
                if (pendingSettings is not null)
                {
                    diagnostics.Add(new ConversionDiagnostic
                    {
                        Severity = DiagnosticSeverity.Error,
                        Code = "MD002",
                        Message = "Repeated codeblock-settings-yaml blocks before a code cell are not allowed.",
                        Span = new SourceSpan(contentStartLine - 1, index + 1),
                    });
                }

                var parsed = SimpleYaml.Parse(content, contentStartLine);
                diagnostics.AddRange(parsed.Diagnostics);
                pendingSettings = parsed.Value?.ToDictionary(static kvp => kvp.Key, static kvp => kvp.Value, StringComparer.Ordinal)
                    ?? new Dictionary<string, object?>(StringComparer.Ordinal);
                continue;
            }

            if (language.Equals(MarkdownDialect.CodeblockOutputYaml, StringComparison.OrdinalIgnoreCase))
            {
                var parsed = SimpleYaml.Parse(content, contentStartLine);
                diagnostics.AddRange(parsed.Diagnostics);
                pendingOutputSettings = parsed.Value?.ToDictionary(static kvp => kvp.Key, static kvp => kvp.Value, StringComparer.Ordinal)
                    ?? new Dictionary<string, object?>(StringComparer.Ordinal);
                continue;
            }

            if (language.Equals(MarkdownDialect.DocumentSettingsYaml, StringComparison.OrdinalIgnoreCase))
            {
                if (options.IncludeDocumentSettings)
                {
                    if (documentSettings is not null)
                    {
                        diagnostics.Add(new ConversionDiagnostic
                        {
                            Severity = DiagnosticSeverity.Error,
                            Code = "MD004",
                            Message = "Only one document-settings-yaml block is allowed.",
                            Span = new SourceSpan(contentStartLine - 1, index + 1),
                        });
                    }

                    var parsed = SimpleYaml.Parse(content, contentStartLine);
                    diagnostics.AddRange(parsed.Diagnostics);
                    documentSettings = parsed.Value?.ToDictionary(static kvp => kvp.Key, static kvp => kvp.Value, StringComparer.Ordinal)
                        ?? new Dictionary<string, object?>(StringComparer.Ordinal);
                    continue;
                }
            }

            var codeBlock = CreateCodeBlock(language, content, pendingSettings, documentSettings, ref nextGeneratedId);
            pendingSettings = null;
            blocks.Add(codeBlock);
            codeBlocks.Add(codeBlock);
        }

        FlushMarkdown(markdownBuffer, blocks);

        if (pendingSettings is not null)
        {
            diagnostics.Add(new ConversionDiagnostic
            {
                Severity = DiagnosticSeverity.Error,
                Code = "MD005",
                Message = "Trailing codeblock-settings-yaml block was not applied to a code cell.",
            });
        }

        if (pendingOutputSettings is not null)
        {
            diagnostics.Add(new ConversionDiagnostic
            {
                Severity = DiagnosticSeverity.Error,
                Code = "MD006",
                Message = "Trailing codeblock-output-yaml block was not applied to an output payload.",
            });
        }

        var metadata = documentSettings is null
            ? new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>())
            : new ReadOnlyDictionary<string, object?>(documentSettings);

        return new ConversionResult<NotebookDocument>
        {
            Value = new NotebookDocument(blocks, metadata),
            Diagnostics = diagnostics,
        };
    }

    private static void AttachOutput(List<NotebookBlock> blocks, CodeBlockOutput output)
    {
        for (var index = blocks.Count - 1; index >= 0; index--)
        {
            if (blocks[index] is not CodeBlock codeBlock)
            {
                continue;
            }

            if (output.ForId is not null && !string.Equals(codeBlock.Id, output.ForId, StringComparison.Ordinal))
            {
                continue;
            }

            var outputs = codeBlock.Outputs.Concat(new[] { output }).ToArray();
            blocks[index] = new CodeBlock
            {
                Id = codeBlock.Id,
                IsGeneratedId = codeBlock.IsGeneratedId,
                LanguageRaw = codeBlock.LanguageRaw,
                LanguageNormalized = codeBlock.LanguageNormalized,
                Source = codeBlock.Source,
                Kernel = codeBlock.Kernel,
                Editable = codeBlock.Editable,
                Runnable = codeBlock.Runnable,
                Session = codeBlock.Session,
                Role = codeBlock.Role,
                Timeout = codeBlock.Timeout,
                OnError = codeBlock.OnError,
                DependsOn = codeBlock.DependsOn,
                ExtraSettings = codeBlock.ExtraSettings,
                Outputs = outputs,
            };
            return;
        }
    }

    private static CodeBlockOutput? CreateOutput(
        Dictionary<string, object?> settings,
        string language,
        string content,
        IReadOnlyList<CodeBlock> codeBlocks,
        List<ConversionDiagnostic> diagnostics,
        int startLine,
        int endLine)
    {
        string? forId = settings.TryGetValue("for", out var forValue) ? Convert.ToString(forValue) : null;
        var kind = settings.TryGetValue("kind", out var kindValue) ? Convert.ToString(kindValue) ?? "value" : "value";

        if (forId is null)
        {
            var nearest = codeBlocks.LastOrDefault();
            if (nearest is null)
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "MD007",
                    Message = "Output payload has no preceding code block to attach to.",
                    Span = new SourceSpan(startLine, endLine),
                });
                return null;
            }

            forId = nearest.Id;
        }

        if (codeBlocks.All(block => !string.Equals(block.Id, forId, StringComparison.Ordinal)))
        {
            diagnostics.Add(new ConversionDiagnostic
            {
                Severity = DiagnosticSeverity.Error,
                Code = "MD008",
                Message = $"Output payload references missing code block id '{forId}'.",
                Span = new SourceSpan(startLine, endLine),
            });
            return null;
        }

        var extraSettings = settings
            .Where(static pair => pair.Key is not "for" and not "kind")
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);

        return new CodeBlockOutput
        {
            ForId = forId,
            Kind = kind,
            FormatRaw = string.IsNullOrWhiteSpace(language) ? "text" : language,
            Source = content,
            ExtraSettings = new ReadOnlyDictionary<string, object?>(extraSettings),
        };
    }

    private static CodeBlock CreateCodeBlock(
        string language,
        string content,
        Dictionary<string, object?>? localSettings,
        Dictionary<string, object?>? documentSettings,
        ref int nextGeneratedId)
    {
        var merged = new Dictionary<string, object?>(StringComparer.Ordinal);

        if (documentSettings is not null)
        {
            foreach (var setting in documentSettings)
            {
                merged[setting.Key] = setting.Value;
            }
        }

        if (localSettings is not null)
        {
            foreach (var setting in localSettings)
            {
                merged[setting.Key] = setting.Value;
            }
        }

        var hasExplicitId = merged.TryGetValue("id", out var idValue) && !string.IsNullOrWhiteSpace(Convert.ToString(idValue));
        var id = hasExplicitId ? Convert.ToString(idValue)! : $"cb-{nextGeneratedId++:0000}";
        var depends = ExtractStringList(merged, "depends");
        var extraSettings = merged
            .Where(static pair => pair.Key is not "id" and not "kernel" and not "edit" and not "run" and not "session" and not "role" and not "depends" and not "timeout" and not "on_error")
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);

        return new CodeBlock
        {
            Id = id,
            IsGeneratedId = !hasExplicitId,
            LanguageRaw = language,
            LanguageNormalized = MarkdownDialect.NormalizeLanguage(language),
            Source = content,
            Kernel = GetString(merged, "kernel"),
            Editable = GetBool(merged, "edit", defaultValue: true),
            Runnable = GetBool(merged, "run", defaultValue: true),
            Session = GetString(merged, "session"),
            Role = GetString(merged, "role"),
            Timeout = GetString(merged, "timeout"),
            OnError = GetString(merged, "on_error"),
            DependsOn = depends,
            ExtraSettings = new ReadOnlyDictionary<string, object?>(extraSettings),
        };
    }

    private static IReadOnlyList<string> ExtractStringList(Dictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out var raw) || raw is null)
        {
            return Array.Empty<string>();
        }

        return raw switch
        {
            IEnumerable<object?> objects => objects.Select(static item => Convert.ToString(item) ?? string.Empty).ToArray(),
            _ => new[] { Convert.ToString(raw) ?? string.Empty },
        };
    }

    private static string? GetString(Dictionary<string, object?> values, string key) =>
        values.TryGetValue(key, out var value) ? Convert.ToString(value) : null;

    private static bool GetBool(Dictionary<string, object?> values, string key, bool defaultValue)
    {
        if (!values.TryGetValue(key, out var value) || value is null)
        {
            return defaultValue;
        }

        return value switch
        {
            bool boolValue => boolValue,
            string stringValue when bool.TryParse(stringValue, out var parsed) => parsed,
            _ => defaultValue,
        };
    }

    private static void FlushMarkdown(List<string> markdownBuffer, List<NotebookBlock> blocks)
    {
        if (markdownBuffer.Count == 0)
        {
            return;
        }

        var source = string.Join("\n", markdownBuffer);
        source = source.Trim('\n');
        if (!string.IsNullOrWhiteSpace(source))
        {
            blocks.Add(new MarkdownBlock { Source = source });
        }

        markdownBuffer.Clear();
    }

    private static bool TryParseFence(string line, out Fence fence)
    {
        fence = default;
        var trimmed = line.TrimStart(' ');
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return false;
        }

        var markerLength = 0;
        while (markerLength < trimmed.Length && trimmed[markerLength] == '`')
        {
            markerLength++;
        }

        if (markerLength < 3)
        {
            return false;
        }

        fence = new Fence(markerLength, trimmed[markerLength..].Trim());
        return true;
    }

    private static bool IsClosingFence(string line, int requiredLength)
    {
        var trimmed = line.TrimStart(' ');
        if (!trimmed.StartsWith('`'))
        {
            return false;
        }

        var markerLength = 0;
        while (markerLength < trimmed.Length && trimmed[markerLength] == '`')
        {
            markerLength++;
        }

        return markerLength >= requiredLength && string.IsNullOrWhiteSpace(trimmed[markerLength..]);
    }

    private readonly record struct Fence(int MarkerLength, string Info);
}
