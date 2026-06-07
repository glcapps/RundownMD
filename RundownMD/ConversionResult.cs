namespace RundownMD;

public sealed class ConversionResult<T>
{
    public T? Value { get; init; }

    public IReadOnlyList<ConversionDiagnostic> Diagnostics { get; init; } = Array.Empty<ConversionDiagnostic>();

    public bool Success => Diagnostics.All(static diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);
}

public sealed class ConversionDiagnostic
{
    public DiagnosticSeverity Severity { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public SourceSpan? Span { get; init; }
}

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error,
}

public readonly record struct SourceSpan(int StartLine, int EndLine);
