using System.Collections.ObjectModel;
using RundownMD.Internal;

namespace RundownMD;

public static class MarkdownNotebookWriter
{
    public static string Write(NotebookDocument document, MarkdownWriterOptions? options = null)
    {
        options ??= new MarkdownWriterOptions();
        var lines = new List<string>();

        for (var index = 0; index < document.Blocks.Count; index++)
        {
            if (index > 0)
            {
                lines.Add(string.Empty);
            }

            switch (document.Blocks[index])
            {
                case MarkdownBlock markdown:
                    lines.Add(markdown.Source);
                    break;
                case CodeBlock code:
                    WriteCodeBlock(lines, code, options);
                    break;
            }
        }

        return string.Join("\n", lines);
    }

    private static void WriteCodeBlock(List<string> lines, CodeBlock code, MarkdownWriterOptions options)
    {
        var settings = BuildSettings(code, options);
        if (settings.Count > 0)
        {
            WriteFence(lines, MarkdownDialect.CodeblockSettingsYaml, SimpleYaml.Write(settings));
            lines.Add(string.Empty);
        }

        var language = options.NormalizeFenceLanguages ? code.LanguageNormalized : code.LanguageRaw;
        WriteFence(lines, language, code.Source);

        foreach (var output in code.Outputs)
        {
            lines.Add(string.Empty);
            var outputSettings = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["for"] = code.Id,
                ["kind"] = output.Kind,
            };

            foreach (var setting in output.ExtraSettings)
            {
                outputSettings[setting.Key] = setting.Value;
            }

            WriteFence(lines, MarkdownDialect.CodeblockOutputYaml, SimpleYaml.Write(outputSettings));
            lines.Add(string.Empty);
            WriteFence(lines, output.FormatRaw, output.Source);
        }
    }

    private static Dictionary<string, object?> BuildSettings(CodeBlock code, MarkdownWriterOptions options)
    {
        var settings = new Dictionary<string, object?>(StringComparer.Ordinal);

        if (!code.IsGeneratedId || options.EmitGeneratedIdsWhenNeeded || code.Outputs.Count > 0)
        {
            settings["id"] = code.Id;
        }

        if (!string.IsNullOrWhiteSpace(code.Kernel))
        {
            settings["kernel"] = code.Kernel;
        }

        if (!code.Editable)
        {
            settings["edit"] = false;
        }

        if (!code.Runnable)
        {
            settings["run"] = false;
        }

        if (!string.IsNullOrWhiteSpace(code.Session))
        {
            settings["session"] = code.Session;
        }

        if (!string.IsNullOrWhiteSpace(code.Role))
        {
            settings["role"] = code.Role;
        }

        if (code.DependsOn.Count > 0)
        {
            settings["depends"] = code.DependsOn;
        }

        if (!string.IsNullOrWhiteSpace(code.Timeout))
        {
            settings["timeout"] = code.Timeout;
        }

        if (!string.IsNullOrWhiteSpace(code.OnError))
        {
            settings["on_error"] = code.OnError;
        }

        foreach (var extra in code.ExtraSettings)
        {
            settings[extra.Key] = extra.Value;
        }

        return settings;
    }

    private static void WriteFence(List<string> lines, string language, string content)
    {
        var fenceLength = Math.Max(3, LongestBacktickRun(content) + 1);
        var fence = new string('`', fenceLength);
        lines.Add(string.IsNullOrWhiteSpace(language) ? fence : $"{fence}{language}");
        lines.Add(content);
        lines.Add(fence);
    }

    private static int LongestBacktickRun(string content)
    {
        var longest = 0;
        var current = 0;

        foreach (var character in content)
        {
            if (character == '`')
            {
                current++;
                longest = Math.Max(longest, current);
            }
            else
            {
                current = 0;
            }
        }

        return longest;
    }
}
