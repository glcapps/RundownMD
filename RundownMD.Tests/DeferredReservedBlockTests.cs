using RundownMD;

namespace RundownMD.Tests;

public class DeferredReservedBlockTests
{
    [Fact]
    public void Parse_DocumentSettingsYaml_IsPreservedAsCodeBlockWhenFeatureIsDeferred()
    {
        const string markdown = """
        # Demo

        ```document-settings-yaml
        default_kernel: dotnet
        default_run: true
        ```
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var document = result.Value!;
        Assert.Equal(2, document.Blocks.Count);

        var code = Assert.IsType<CodeBlock>(document.Blocks[1]);
        Assert.Equal("document-settings-yaml", code.LanguageRaw);
        Assert.Equal("default_kernel: dotnet\ndefault_run: true", code.Source);

        var roundTrip = MarkdownNotebookWriter.Write(document);
        Assert.Contains("```document-settings-yaml", roundTrip, StringComparison.Ordinal);
        Assert.Contains("default_kernel: dotnet", roundTrip, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_OutputMetadata_AppliesToNextFenceRegardlessOfFenceLanguage()
    {
        const string markdown = """
        ```csharp
        1 + 1
        ```
        ```codeblock-output-yaml
        kind: diagnostic
        ```
        ```document-settings-yaml
        note: preserved as payload here
        ```
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var code = Assert.IsType<CodeBlock>(Assert.Single(result.Value!.Blocks));
        var output = Assert.Single(code.Outputs);
        Assert.Equal("diagnostic", output.Kind);
        Assert.Equal("document-settings-yaml", output.FormatRaw);
        Assert.Equal("note: preserved as payload here", output.Source);
    }
}
