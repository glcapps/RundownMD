namespace RundownMD;

public sealed class MarkdownWriterOptions
{
    public bool EmitGeneratedIdsWhenNeeded { get; init; } = true;

    public bool NormalizeFenceLanguages { get; init; }
}
