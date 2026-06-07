using System.Collections;
using System.Globalization;

namespace RundownMD.Internal;

internal static class SimpleYaml
{
    public static ConversionResult<IReadOnlyDictionary<string, object?>> Parse(string yaml, int startLine)
    {
        var diagnostics = new List<ConversionDiagnostic>();
        var lines = yaml.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var cleaned = new List<YamlLine>();

        for (var index = 0; index < lines.Length; index++)
        {
            var raw = lines[index];
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var trimmed = raw.Trim();
            if (trimmed.StartsWith('#'))
            {
                continue;
            }

            var indent = raw.Length - raw.TrimStart(' ').Length;
            if (raw.Contains('&') || raw.Contains('*'))
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "YAML001",
                    Message = "YAML anchors and aliases are not supported.",
                    Span = new SourceSpan(startLine + index, startLine + index),
                });
            }

            cleaned.Add(new YamlLine(index, indent, raw.TrimEnd()));
        }

        if (diagnostics.Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            return new ConversionResult<IReadOnlyDictionary<string, object?>>
            {
                Diagnostics = diagnostics,
                Value = new Dictionary<string, object?>(),
            };
        }

        var position = 0;
        var root = ParseMapping(cleaned, ref position, 0, startLine, diagnostics);
        return new ConversionResult<IReadOnlyDictionary<string, object?>>
        {
            Value = root,
            Diagnostics = diagnostics,
        };
    }

    private static Dictionary<string, object?> ParseMapping(
        IReadOnlyList<YamlLine> lines,
        ref int position,
        int indent,
        int startLine,
        List<ConversionDiagnostic> diagnostics)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);

        while (position < lines.Count)
        {
            var line = lines[position];
            if (line.Indent < indent)
            {
                break;
            }

            if (line.Indent > indent)
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "YAML002",
                    Message = "Invalid indentation in YAML mapping.",
                    Span = new SourceSpan(startLine + line.Index, startLine + line.Index),
                });
                position++;
                continue;
            }

            var trimmed = line.Text.Trim();
            if (trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "YAML003",
                    Message = "Top-level YAML sequence items are not allowed here.",
                    Span = new SourceSpan(startLine + line.Index, startLine + line.Index),
                });
                position++;
                continue;
            }

            var separator = trimmed.IndexOf(':');
            if (separator < 0)
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "YAML004",
                    Message = "Expected a mapping key.",
                    Span = new SourceSpan(startLine + line.Index, startLine + line.Index),
                });
                position++;
                continue;
            }

            var key = trimmed[..separator].Trim();
            var valuePortion = trimmed[(separator + 1)..].Trim();
            if (!result.TryAdd(key, null))
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "YAML005",
                    Message = $"Duplicate YAML key '{key}'.",
                    Span = new SourceSpan(startLine + line.Index, startLine + line.Index),
                });
            }

            position++;

            if (string.IsNullOrEmpty(valuePortion))
            {
                if (position < lines.Count && lines[position].Indent > indent)
                {
                    result[key] = lines[position].Text.TrimStart().StartsWith("- ", StringComparison.Ordinal)
                        ? ParseSequence(lines, ref position, lines[position].Indent, startLine, diagnostics)
                        : ParseMapping(lines, ref position, lines[position].Indent, startLine, diagnostics);
                }
                else
                {
                    result[key] = string.Empty;
                }

                continue;
            }

            result[key] = ParseScalar(valuePortion);
        }

        return result;
    }

    private static List<object?> ParseSequence(
        IReadOnlyList<YamlLine> lines,
        ref int position,
        int indent,
        int startLine,
        List<ConversionDiagnostic> diagnostics)
    {
        var result = new List<object?>();

        while (position < lines.Count)
        {
            var line = lines[position];
            if (line.Indent < indent)
            {
                break;
            }

            if (line.Indent != indent)
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Error,
                    Code = "YAML006",
                    Message = "Invalid indentation in YAML sequence.",
                    Span = new SourceSpan(startLine + line.Index, startLine + line.Index),
                });
                position++;
                continue;
            }

            var trimmed = line.Text.Trim();
            if (!trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                break;
            }

            var itemValue = trimmed[2..].Trim();
            position++;

            if (string.IsNullOrEmpty(itemValue))
            {
                if (position < lines.Count && lines[position].Indent > indent)
                {
                    result.Add(lines[position].Text.TrimStart().StartsWith("- ", StringComparison.Ordinal)
                        ? ParseSequence(lines, ref position, lines[position].Indent, startLine, diagnostics)
                        : ParseMapping(lines, ref position, lines[position].Indent, startLine, diagnostics));
                }
                else
                {
                    result.Add(string.Empty);
                }

                continue;
            }

            result.Add(ParseScalar(itemValue));
        }

        return result;
    }

    private static object? ParseScalar(string value)
    {
        if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
        {
            return intValue;
        }

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
        {
            return doubleValue;
        }

        if ((value.StartsWith('"') && value.EndsWith('"')) || (value.StartsWith('\'') && value.EndsWith('\'')))
        {
            return value[1..^1];
        }

        return value;
    }

    public static string Write(IReadOnlyDictionary<string, object?> values)
    {
        var lines = new List<string>();
        WriteMapping(lines, values, 0);
        return string.Join("\n", lines);
    }

    private static void WriteMapping(List<string> lines, IReadOnlyDictionary<string, object?> values, int indent)
    {
        foreach (var pair in values)
        {
            var prefix = new string(' ', indent);
            switch (pair.Value)
            {
                case IReadOnlyDictionary<string, object?> nested:
                    lines.Add($"{prefix}{pair.Key}:");
                    WriteMapping(lines, nested, indent + 2);
                    break;
                case IDictionary<string, object?> mutableNested:
                    lines.Add($"{prefix}{pair.Key}:");
                    WriteMapping(lines, mutableNested.ToDictionary(static kvp => kvp.Key, static kvp => kvp.Value), indent + 2);
                    break;
                case IEnumerable enumerable when pair.Value is not string:
                    lines.Add($"{prefix}{pair.Key}:");
                    WriteSequence(lines, enumerable, indent + 2);
                    break;
                default:
                    lines.Add($"{prefix}{pair.Key}: {FormatScalar(pair.Value)}");
                    break;
            }
        }
    }

    private static void WriteSequence(List<string> lines, IEnumerable values, int indent)
    {
        foreach (var value in values)
        {
            var prefix = new string(' ', indent);
            switch (value)
            {
                case IReadOnlyDictionary<string, object?> nested:
                    lines.Add($"{prefix}-");
                    WriteMapping(lines, nested, indent + 2);
                    break;
                case IDictionary<string, object?> mutableNested:
                    lines.Add($"{prefix}-");
                    WriteMapping(lines, mutableNested.ToDictionary(static kvp => kvp.Key, static kvp => kvp.Value), indent + 2);
                    break;
                case IEnumerable enumerable when value is not string:
                    lines.Add($"{prefix}-");
                    WriteSequence(lines, enumerable, indent + 2);
                    break;
                default:
                    lines.Add($"{prefix}- {FormatScalar(value)}");
                    break;
            }
        }
    }

    private static string FormatScalar(object? value) =>
        value switch
        {
            null => "\"\"",
            bool boolValue => boolValue ? "true" : "false",
            string stringValue when stringValue.Length == 0 => "\"\"",
            string stringValue when NeedsQuotes(stringValue) => $"\"{stringValue.Replace("\"", "\\\"", StringComparison.Ordinal)}\"",
            string stringValue => stringValue,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "\"\"",
        };

    private static bool NeedsQuotes(string value) =>
        value.Contains(':') || value.StartsWith(' ') || value.EndsWith(' ') || value.Contains('#');

    private readonly record struct YamlLine(int Index, int Indent, string Text);
}
