using System.Collections.ObjectModel;

namespace RundownMD;

public sealed class NotebookDocument
{
    public NotebookDocument(IReadOnlyList<NotebookBlock>? blocks = null, IReadOnlyDictionary<string, object?>? metadata = null)
    {
        Blocks = blocks ?? Array.Empty<NotebookBlock>();
        Metadata = metadata ?? new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
    }

    public IReadOnlyList<NotebookBlock> Blocks { get; init; }

    public IReadOnlyDictionary<string, object?> Metadata { get; init; }
}

public abstract class NotebookBlock
{
}

public sealed class MarkdownBlock : NotebookBlock
{
    public string Source { get; init; } = string.Empty;
}

public sealed class CodeBlock : NotebookBlock
{
    public string Id { get; init; } = string.Empty;

    public bool IsGeneratedId { get; init; }

    public string LanguageRaw { get; init; } = string.Empty;

    public string LanguageNormalized { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;

    public string? Kernel { get; init; }

    public bool Editable { get; init; } = true;

    public bool Runnable { get; init; } = true;

    public string? Session { get; init; }

    public string? Role { get; init; }

    public string? Timeout { get; init; }

    public string? OnError { get; init; }

    public IReadOnlyList<string> DependsOn { get; init; } = Array.Empty<string>();

    public IReadOnlyList<CodeBlockOutput> Outputs { get; init; } = Array.Empty<CodeBlockOutput>();

    public IReadOnlyDictionary<string, object?> ExtraSettings { get; init; } =
        new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
}

public sealed class CodeBlockOutput
{
    public string? ForId { get; init; }

    public string Kind { get; init; } = "value";

    public string FormatRaw { get; init; } = "text";

    public string Source { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, object?> ExtraSettings { get; init; } =
        new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
}
