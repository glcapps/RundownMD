using RundownMD;

namespace RundownMD.Tests;

public class MarkdownNotebookParserTests
{
    [Fact]
    public void Parse_BasicMarkdownAndCodeBlock_ProducesExpectedBlocks()
    {
        const string markdown = """
        # Demo

        ```csharp
        Console.WriteLine("hello");
        ```
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var document = Assert.IsType<NotebookDocument>(result.Value);
        Assert.Equal(2, document.Blocks.Count);

        var prose = Assert.IsType<MarkdownBlock>(document.Blocks[0]);
        Assert.Equal("# Demo", prose.Source);

        var code = Assert.IsType<CodeBlock>(document.Blocks[1]);
        Assert.Equal("csharp", code.LanguageRaw);
        Assert.Equal("csharp", code.LanguageNormalized);
        Assert.True(code.IsGeneratedId);
        Assert.Equal("Console.WriteLine(\"hello\");", code.Source);
    }

    [Fact]
    public void Parse_SettingsAndOutputs_AttachesOutputToCodeBlock()
    {
        const string markdown = """
        ```codeblock-settings-yaml
        id: query
        kernel: duckdb
        edit: false
        depends:
          - setup
        ```
        ```sql
        select 1;
        ```
        ```codeblock-output-yaml
        for: query
        kind: table
        ```
        ```json
        [{"value":1}]
        ```
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var document = Assert.IsType<NotebookDocument>(result.Value);
        var code = Assert.IsType<CodeBlock>(Assert.Single(document.Blocks));
        Assert.Equal("query", code.Id);
        Assert.Equal("duckdb", code.Kernel);
        Assert.False(code.Editable);
        Assert.Equal(new[] { "setup" }, code.DependsOn);

        var output = Assert.Single(code.Outputs);
        Assert.Equal("query", output.ForId);
        Assert.Equal("table", output.Kind);
        Assert.Equal("json", output.FormatRaw);
        Assert.Equal("""[{"value":1}]""", output.Source);
    }

    [Theory]
    [InlineData("fsx", "fsharp")]
    [InlineData("py", "python")]
    [InlineData("ts", "typescript")]
    public void Parse_RemainingKernelLanguages_NormalizesAliases(string rawLanguage, string normalizedLanguage)
    {
        var markdown = $$"""
        # Kernel Coverage

        ```{{rawLanguage}}
        // sample
        ```
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var code = Assert.IsType<CodeBlock>(result.Value!.Blocks[1]);
        Assert.Equal(rawLanguage, code.LanguageRaw);
        Assert.Equal(normalizedLanguage, code.LanguageNormalized);
    }

    [Fact]
    public void Parse_RichMarkdownCommentary_PreservesCommonMarkdownStructures()
    {
        const string markdown = """
        # Project Notes

        This paragraph includes `inline code`, **bold text**, and a [link](https://example.com).

        > This blockquote should remain in the markdown block.

        - first bullet
        - second bullet

        1. numbered item
        2. another numbered item

        | Name | Value |
        | --- | --- |
        | alpha | 1 |
        | beta | 2 |

        ---

        ```csharp
        Console.WriteLine("ok");
        ```
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var document = result.Value!;
        Assert.Equal(2, document.Blocks.Count);

        var prose = Assert.IsType<MarkdownBlock>(document.Blocks[0]);
        Assert.Contains("`inline code`", prose.Source, StringComparison.Ordinal);
        Assert.Contains("[link](https://example.com)", prose.Source, StringComparison.Ordinal);
        Assert.Contains("> This blockquote", prose.Source, StringComparison.Ordinal);
        Assert.Contains("- first bullet", prose.Source, StringComparison.Ordinal);
        Assert.Contains("1. numbered item", prose.Source, StringComparison.Ordinal);
        Assert.Contains("| Name | Value |", prose.Source, StringComparison.Ordinal);
        Assert.Contains("---", prose.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_RoundTripsAndUsesLongerFenceWhenNeeded()
    {
        var document = new NotebookDocument(
        [
            new MarkdownBlock { Source = "# Demo" },
            new CodeBlock
            {
                Id = "cb-0001",
                LanguageRaw = "csharp",
                LanguageNormalized = "csharp",
                Source = """
                Console.WriteLine("```");
                """,
                IsGeneratedId = false,
                Outputs =
                [
                    new CodeBlockOutput
                    {
                        ForId = "cb-0001",
                        Kind = "stdout",
                        FormatRaw = "text",
                        Source = "```"
                    }
                ]
            }
        ]);

        var markdown = MarkdownNotebookWriter.Write(document);

        Assert.Contains("````csharp", markdown);
        Assert.Contains("````text", markdown);

        var reparsed = MarkdownNotebookParser.Parse(markdown);
        Assert.True(reparsed.Success);
        var reparsedCode = Assert.IsType<CodeBlock>(reparsed.Value!.Blocks[1]);
        Assert.Equal("""Console.WriteLine("```");""", reparsedCode.Source);
        Assert.Equal("```", Assert.Single(reparsedCode.Outputs).Source);
    }

    [Fact]
    public void Parse_ProseHeavyNotebook_PreservesCommentaryBlocksBetweenCells()
    {
        const string markdown = """
        # Sales Notes

        This notebook mixes explanation with executable cells.
        The prose before the first code block should stay together.

        ```powershell
        "north","south","west" -join ", "
        ```

        The next paragraph explains why a second code cell exists.

        It should become its own markdown block between the two cells.

        ```csharp
        var total = 12 + 30;
        Console.WriteLine(total);
        ```

        Closing thoughts live after the last cell.
        """;

        var result = MarkdownNotebookParser.Parse(markdown);

        Assert.True(result.Success);
        var document = result.Value!;
        Assert.Equal(5, document.Blocks.Count);

        Assert.IsType<MarkdownBlock>(document.Blocks[0]);
        Assert.IsType<CodeBlock>(document.Blocks[1]);
        Assert.IsType<MarkdownBlock>(document.Blocks[2]);
        Assert.IsType<CodeBlock>(document.Blocks[3]);
        Assert.IsType<MarkdownBlock>(document.Blocks[4]);

        var middleProse = Assert.IsType<MarkdownBlock>(document.Blocks[2]);
        Assert.Contains("second code cell", middleProse.Source, StringComparison.Ordinal);

        var trailingProse = Assert.IsType<MarkdownBlock>(document.Blocks[4]);
        Assert.Equal("Closing thoughts live after the last cell.", trailingProse.Source);
    }

    [Fact]
    public void Write_RoundTripsNotebookWithNarrativeMarkdownAroundCellsAndOutputs()
    {
        const string markdown = """
        # Report

        Intro commentary before execution.

        ```codeblock-settings-yaml
        id: calc
        kernel: dotnet
        ```
        ```csharp
        Console.WriteLine(42);
        ```

        ```codeblock-output-yaml
        for: calc
        kind: stdout
        ```
        ```text
        42
        ```

        Final commentary after the output.
        """;

        var parsed = MarkdownNotebookParser.Parse(markdown);
        Assert.True(parsed.Success);

        var written = MarkdownNotebookWriter.Write(parsed.Value!);
        var reparsed = MarkdownNotebookParser.Parse(written);

        Assert.True(reparsed.Success);
        Assert.Equal(3, reparsed.Value!.Blocks.Count);

        var firstProse = Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[0]);
        Assert.Contains("Intro commentary", firstProse.Source, StringComparison.Ordinal);

        var lastProse = Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[2]);
        Assert.Contains("Final commentary", lastProse.Source, StringComparison.Ordinal);

        var code = Assert.IsType<CodeBlock>(reparsed.Value.Blocks[1]);
        var output = Assert.Single(code.Outputs);
        Assert.Equal("stdout", output.Kind);
        Assert.Equal("42", output.Source);
    }

    [Fact]
    public void Write_RoundTripsMultiSectionMarkdownAroundCells()
    {
        const string markdown = """
        # Analysis

        ## Context

        We are checking a more realistic markdown file shape.

        - includes bullets
        - includes emphasis like *this*

        ```powershell
        "ready"
        ```

        ## Interpretation

        The next section remains markdown, not metadata.

        > Keep this quote with the surrounding commentary.

        ```javascript
        console.log("done");
        ```

        ## Closing

        Final paragraph with a [reference](https://example.com/ref).
        """;

        var parsed = MarkdownNotebookParser.Parse(markdown);
        Assert.True(parsed.Success);

        var written = MarkdownNotebookWriter.Write(parsed.Value!);
        var reparsed = MarkdownNotebookParser.Parse(written);
        Assert.True(reparsed.Success);

        Assert.Equal(5, reparsed.Value!.Blocks.Count);
        Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[0]);
        Assert.IsType<CodeBlock>(reparsed.Value.Blocks[1]);
        Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[2]);
        Assert.IsType<CodeBlock>(reparsed.Value.Blocks[3]);
        Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[4]);

        var intro = Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[0]);
        Assert.Contains("## Context", intro.Source, StringComparison.Ordinal);
        Assert.Contains("- includes bullets", intro.Source, StringComparison.Ordinal);

        var middle = Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[2]);
        Assert.Contains("## Interpretation", middle.Source, StringComparison.Ordinal);
        Assert.Contains("> Keep this quote", middle.Source, StringComparison.Ordinal);

        var ending = Assert.IsType<MarkdownBlock>(reparsed.Value.Blocks[4]);
        Assert.Contains("## Closing", ending.Source, StringComparison.Ordinal);
        Assert.Contains("[reference](https://example.com/ref)", ending.Source, StringComparison.Ordinal);
    }
}
