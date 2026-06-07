using RundownMD;

namespace RundownMD.Tests;

public class CliRoundTripPolicyTests
{
    [Fact]
    public void VersoParse_DoesNotExposeLockedSourceHashToMarkdownSettings()
    {
        var document = new NotebookDocument(
        [
            new CodeBlock
            {
                Id = "validation",
                LanguageRaw = "csharp",
                LanguageNormalized = "csharp",
                Source = "Console.WriteLine(\"ok\");",
                Editable = false
            }
        ]);

        var versoJson = VersoNotebookJsonAdapter.Write(document);
        var parsed = VersoNotebookJsonAdapter.Parse(versoJson);

        Assert.True(parsed.Success);
        var markdown = MarkdownNotebookWriter.Write(parsed.Value!);
        Assert.DoesNotContain("lockedSourceHash", markdown, StringComparison.Ordinal);
        Assert.Contains("edit: false", markdown, StringComparison.Ordinal);
    }
}
