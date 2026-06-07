namespace RundownMD;

public static class NotebookConverters
{
    public static ConversionResult<NotebookDocument> ParseMarkdown(string markdown, MarkdownParserOptions? options = null) =>
        MarkdownNotebookParser.Parse(markdown, options);

    public static string WriteMarkdown(NotebookDocument document, MarkdownWriterOptions? options = null) =>
        MarkdownNotebookWriter.Write(document, options);

    public static ConversionResult<NotebookDocument> ParseVersoJson(string json, VersoNotebookJsonOptions? options = null) =>
        VersoNotebookJsonAdapter.Parse(json, options);

    public static string WriteVersoJson(NotebookDocument document, VersoNotebookJsonOptions? options = null) =>
        VersoNotebookJsonAdapter.Write(document, options);
}
