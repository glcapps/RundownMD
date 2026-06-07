using System.Text.Json.Nodes;
using RundownMD;

namespace RundownMD.Tests;

public class VersoNotebookJsonAdapterTests
{
    [Fact]
    public void WriteAndParse_VersoJson_PreservesCodeAndMetadata()
    {
        var document = new NotebookDocument(
        [
            new MarkdownBlock { Source = "# Report" },
            new CodeBlock
            {
                Id = "setup",
                LanguageRaw = "csharp",
                LanguageNormalized = "csharp",
                Source = "var x = 1;",
                Kernel = "dotnet",
                Editable = false,
                Role = "setup",
                ExtraSettings = new Dictionary<string, object?> { ["x-custom-mode"] = "careful" },
                Outputs =
                [
                    new CodeBlockOutput
                    {
                        ForId = "setup",
                        Kind = "value",
                        FormatRaw = "json",
                        Source = "{\"x\":1}"
                    }
                ]
            }
        ]);

        var json = VersoNotebookJsonAdapter.Write(document);
        var parsedJson = JsonNode.Parse(json)!.AsObject();
        Assert.NotNull(parsedJson["cells"]);

        var roundTrip = VersoNotebookJsonAdapter.Parse(json);
        Assert.True(roundTrip.Success);
        var code = Assert.IsType<CodeBlock>(roundTrip.Value!.Blocks[1]);
        Assert.Equal("setup", code.Id);
        Assert.Equal("dotnet", code.Kernel);
        Assert.False(code.Editable);
        Assert.Equal("setup", code.Role);
        Assert.Equal("careful", code.ExtraSettings["x-custom-mode"]);
        Assert.Equal("json", Assert.Single(code.Outputs).FormatRaw);
    }

    [Fact]
    public void Write_VersoJson_NormalizesLanguageAliasesForRuntimeCompatibility()
    {
        var document = new NotebookDocument(
        [
            new CodeBlock
            {
                Id = "js-cell",
                LanguageRaw = "js",
                LanguageNormalized = "javascript",
                Source = "1 + 1"
            }
        ]);

        var json = VersoNotebookJsonAdapter.Write(document);

        Assert.Contains("\"language\": \"javascript\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"language\": \"js\"", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fsx", "fsharp")]
    [InlineData("py", "python")]
    [InlineData("ts", "typescript")]
    public void Write_VersoJson_NormalizesRemainingKernelAliasesForRuntimeCompatibility(string rawLanguage, string normalizedLanguage)
    {
        var document = new NotebookDocument(
        [
            new CodeBlock
            {
                Id = "kernel-cell",
                LanguageRaw = rawLanguage,
                LanguageNormalized = normalizedLanguage,
                Source = "sample"
            }
        ]);

        var json = VersoNotebookJsonAdapter.Write(document);

        Assert.Contains($"\"language\": \"{normalizedLanguage}\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain($"\"language\": \"{rawLanguage}\"", json, StringComparison.Ordinal);
    }
}
