using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RundownMD;

public static class VersoNotebookJsonAdapter
{
    public static ConversionResult<NotebookDocument> Parse(string json, VersoNotebookJsonOptions? options = null)
    {
        options ??= new VersoNotebookJsonOptions();
        var diagnostics = new List<ConversionDiagnostic>();
        var blocks = new List<NotebookBlock>();

        JsonNode? rootNode;
        try
        {
            rootNode = JsonNode.Parse(json);
        }
        catch (JsonException exception)
        {
            return new ConversionResult<NotebookDocument>
            {
                Diagnostics =
                [
                    new ConversionDiagnostic
                    {
                        Severity = DiagnosticSeverity.Error,
                        Code = "VERSO001",
                        Message = exception.Message,
                    },
                ],
            };
        }

        var root = rootNode?.AsObject() ?? new JsonObject();
        var metadata = ToObjectDictionary(root["metadata"]);
        var cells = root["cells"] as JsonArray ?? new JsonArray();

        foreach (var cellNode in cells)
        {
            if (cellNode is not JsonObject cell)
            {
                continue;
            }

            var type = cell["type"]?.GetValue<string>() ?? "code";
            if (string.Equals(type, "markdown", StringComparison.OrdinalIgnoreCase))
            {
                blocks.Add(new MarkdownBlock
                {
                    Source = cell["source"]?.GetValue<string>() ?? string.Empty,
                });
                continue;
            }

            if (!string.Equals(type, "code", StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(new ConversionDiagnostic
                {
                    Severity = DiagnosticSeverity.Warning,
                    Code = "VERSO002",
                    Message = $"Unsupported cell type '{type}' was skipped.",
                });
                continue;
            }

            var settings = ToObjectDictionary(cell["metadata"]);
            var id = cell["id"]?.GetValue<string>() ?? string.Empty;
            var rawLanguage = cell["language"]?.GetValue<string>() ?? string.Empty;
            var outputs = ParseOutputs(cell["outputs"] as JsonArray);
            _ = RemoveString(settings, "lockedSourceHash");
            blocks.Add(new CodeBlock
            {
                Id = string.IsNullOrWhiteSpace(id) ? $"cb-{blocks.OfType<CodeBlock>().Count() + 1:0000}" : id,
                IsGeneratedId = string.IsNullOrWhiteSpace(id),
                LanguageRaw = rawLanguage,
                LanguageNormalized = MarkdownDialect.NormalizeLanguage(rawLanguage),
                Source = cell["source"]?.GetValue<string>() ?? string.Empty,
                Kernel = RemoveString(settings, "kernel"),
                Editable = RemoveBool(settings, "edit", defaultValue: true),
                Runnable = RemoveBool(settings, "run", defaultValue: true),
                Session = RemoveString(settings, "session"),
                Role = RemoveString(settings, "role"),
                Timeout = RemoveString(settings, "timeout"),
                OnError = RemoveString(settings, "on_error"),
                DependsOn = RemoveStringList(settings, "depends"),
                Outputs = outputs,
                ExtraSettings = new ReadOnlyDictionary<string, object?>(settings),
            });
        }

        return new ConversionResult<NotebookDocument>
        {
            Value = new NotebookDocument(blocks, new ReadOnlyDictionary<string, object?>(metadata)),
            Diagnostics = diagnostics,
        };
    }

    public static string Write(NotebookDocument document, VersoNotebookJsonOptions? options = null)
    {
        options ??= new VersoNotebookJsonOptions();
        var root = new JsonObject
        {
            ["metadata"] = ToJsonNode(document.Metadata),
            ["cells"] = new JsonArray(document.Blocks.Select(BuildCell).ToArray()),
        };

        return root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
        });
    }

    private static JsonNode BuildCell(NotebookBlock block) =>
        block switch
        {
            MarkdownBlock markdown => new JsonObject
            {
                ["type"] = "markdown",
                ["source"] = markdown.Source,
            },
            CodeBlock code => new JsonObject
            {
                ["id"] = code.Id,
                ["type"] = "code",
                ["language"] = string.IsNullOrWhiteSpace(code.LanguageNormalized) ? code.LanguageRaw : code.LanguageNormalized,
                ["source"] = code.Source,
                ["metadata"] = BuildCodeMetadata(code),
                ["outputs"] = new JsonArray(code.Outputs.Select(BuildOutput).ToArray()),
            },
            _ => throw new InvalidOperationException($"Unsupported block type {block.GetType().Name}."),
        };

    private static JsonNode BuildCodeMetadata(CodeBlock code)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(code.Kernel))
        {
            metadata["kernel"] = code.Kernel;
        }

        if (!code.Editable)
        {
            metadata["edit"] = false;
        }

        if (!code.Runnable)
        {
            metadata["run"] = false;
        }

        if (!string.IsNullOrWhiteSpace(code.Session))
        {
            metadata["session"] = code.Session;
        }

        if (!string.IsNullOrWhiteSpace(code.Role))
        {
            metadata["role"] = code.Role;
        }

        if (code.DependsOn.Count > 0)
        {
            metadata["depends"] = code.DependsOn;
        }

        if (!string.IsNullOrWhiteSpace(code.Timeout))
        {
            metadata["timeout"] = code.Timeout;
        }

        if (!string.IsNullOrWhiteSpace(code.OnError))
        {
            metadata["on_error"] = code.OnError;
        }

        foreach (var extra in code.ExtraSettings)
        {
            metadata[extra.Key] = extra.Value;
        }

        if (!code.Editable)
        {
            metadata["lockedSourceHash"] = ComputeHash(code.Source);
        }

        return ToJsonNode(metadata);
    }

    private static JsonNode BuildOutput(CodeBlockOutput output)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["kind"] = output.Kind,
            ["format"] = output.FormatRaw,
        };

        if (!string.IsNullOrWhiteSpace(output.ForId))
        {
            metadata["for"] = output.ForId;
        }

        foreach (var extra in output.ExtraSettings)
        {
            metadata[extra.Key] = extra.Value;
        }

        return new JsonObject
        {
            ["source"] = output.Source,
            ["metadata"] = ToJsonNode(metadata),
        };
    }

    private static IReadOnlyList<CodeBlockOutput> ParseOutputs(JsonArray? outputs)
    {
        if (outputs is null)
        {
            return Array.Empty<CodeBlockOutput>();
        }

        return outputs
            .OfType<JsonObject>()
            .Select(ParseOutput)
            .ToArray();
    }

    private static CodeBlockOutput ParseOutput(JsonObject output)
    {
        var metadataNode = output["metadata"];
        if (metadataNode is JsonObject)
        {
            var metadata = ToObjectDictionary(metadataNode);
            var forId = RemoveString(metadata, "for");
            var kind = RemoveString(metadata, "kind") ?? "value";
            var format = RemoveString(metadata, "format") ?? "text";

            return new CodeBlockOutput
            {
                ForId = forId,
                Kind = kind,
                FormatRaw = format,
                Source = output["source"]?.GetValue<string>() ?? string.Empty,
                ExtraSettings = new ReadOnlyDictionary<string, object?>(metadata),
            };
        }

        var mimeType = output["mimeType"]?.GetValue<string>() ?? "text/plain";
        var kindFromMime = output["isError"]?.GetValue<bool>() == true ? "error" : "value";
        var extraSettings = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["mimeType"] = mimeType,
        };

        if (output["errorName"] is not null)
        {
            extraSettings["errorName"] = output["errorName"]?.GetValue<string>();
        }

        if (output["errorStackTrace"] is not null)
        {
            extraSettings["errorStackTrace"] = output["errorStackTrace"]?.GetValue<string>();
        }

        return new CodeBlockOutput
        {
            Kind = kindFromMime,
            FormatRaw = MimeTypeToFormat(mimeType),
            Source = output["content"]?.GetValue<string>() ?? string.Empty,
            ExtraSettings = new ReadOnlyDictionary<string, object?>(extraSettings),
        };
    }

    private static string MimeTypeToFormat(string mimeType) =>
        mimeType.ToLowerInvariant() switch
        {
            "text/plain" => "text",
            "text/html" => "html",
            "text/markdown" => "markdown",
            "application/json" => "json",
            "image/svg+xml" => "svg",
            _ => mimeType,
        };

    private static Dictionary<string, object?> ToObjectDictionary(JsonNode? node)
    {
        if (node is not JsonObject jsonObject)
        {
            return new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in jsonObject)
        {
            result[property.Key] = ConvertJsonNode(property.Value);
        }

        return result;
    }

    private static object? ConvertJsonNode(JsonNode? node) =>
        node switch
        {
            null => null,
            JsonValue value => value.TryGetValue<bool>(out var boolValue) ? boolValue :
                value.TryGetValue<long>(out var longValue) ? longValue :
                value.TryGetValue<double>(out var doubleValue) ? doubleValue :
                value.TryGetValue<string>(out var stringValue) ? stringValue :
                value.ToJsonString(),
            JsonObject jsonObject => jsonObject.ToDictionary(static property => property.Key, static property => ConvertJsonNode(property.Value), StringComparer.Ordinal),
            JsonArray jsonArray => jsonArray.Select(ConvertJsonNode).ToList(),
            _ => node.ToJsonString(),
        };

    private static JsonNode ToJsonNode(object? value) =>
        value switch
        {
            null => null!,
            JsonNode node => node,
            IReadOnlyDictionary<string, object?> dictionary => new JsonObject(dictionary.Select(static pair => new KeyValuePair<string, JsonNode?>(pair.Key, ToJsonNode(pair.Value))).ToArray()),
            IDictionary<string, object?> mutableDictionary => new JsonObject(mutableDictionary.Select(static pair => new KeyValuePair<string, JsonNode?>(pair.Key, ToJsonNode(pair.Value))).ToArray()),
            IEnumerable<string> strings => new JsonArray(strings.Select(static item => JsonValue.Create(item)).ToArray()),
            IEnumerable<object?> list when value is not string => new JsonArray(list.Select(ToJsonNode).ToArray()),
            bool boolValue => JsonValue.Create(boolValue)!,
            long longValue => JsonValue.Create(longValue)!,
            int intValue => JsonValue.Create(intValue)!,
            double doubleValue => JsonValue.Create(doubleValue)!,
            string stringValue => JsonValue.Create(stringValue)!,
            _ => JsonValue.Create(value.ToString())!,
        };

    private static string? RemoveString(Dictionary<string, object?> values, string key)
    {
        if (!values.Remove(key, out var value))
        {
            return null;
        }

        return Convert.ToString(value);
    }

    private static bool RemoveBool(Dictionary<string, object?> values, string key, bool defaultValue)
    {
        if (!values.Remove(key, out var value) || value is null)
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

    private static IReadOnlyList<string> RemoveStringList(Dictionary<string, object?> values, string key)
    {
        if (!values.Remove(key, out var value) || value is null)
        {
            return Array.Empty<string>();
        }

        return value switch
        {
            IEnumerable<string> strings => strings.ToArray(),
            IEnumerable<object?> objects => objects.Select(static item => Convert.ToString(item) ?? string.Empty).ToArray(),
            _ => new[] { Convert.ToString(value) ?? string.Empty },
        };
    }

    private static string ComputeHash(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(bytes);
    }
}
