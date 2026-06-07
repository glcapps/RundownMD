using System.Diagnostics;
using System.Text;
using RundownMD;

return await CliProgram.RunAsync(args);

internal static class CliProgram
{
    public static async Task<int> RunAsync(string[] args)
    {
        var parseResult = CliArguments.Parse(args);
        if (!parseResult.Success)
        {
            if (!string.IsNullOrWhiteSpace(parseResult.ErrorMessage))
            {
                await Console.Error.WriteLineAsync(parseResult.ErrorMessage);
                await Console.Error.WriteLineAsync();
            }

            await Console.Error.WriteLineAsync(CliArguments.UsageText);
            return parseResult.IsHelp ? 0 : 1;
        }

        var arguments = parseResult.Value!;
        return arguments.Command switch
        {
            CliCommand.Convert => await RunConvertAsync(arguments),
            CliCommand.RunMarkdown => await RunMarkdownAsync(arguments),
            _ => 1,
        };
    }

    private static async Task<int> RunConvertAsync(CliArguments arguments)
    {
        if (!File.Exists(arguments.InputPath))
        {
            await Console.Error.WriteLineAsync($"Input file not found: {arguments.InputPath}");
            return 1;
        }

        string inputText;
        try
        {
            inputText = await File.ReadAllTextAsync(arguments.InputPath, Encoding.UTF8);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Failed to read input file: {exception.Message}");
            return 1;
        }

        ConversionResult<NotebookDocument> parseConversion;
        string outputText;

        switch (arguments.Direction)
        {
            case ConversionDirection.MarkdownToVerso:
                parseConversion = NotebookConverters.ParseMarkdown(inputText);
                if (!parseConversion.Success || parseConversion.Value is null)
                {
                    WriteDiagnostics(parseConversion.Diagnostics);
                    return 1;
                }

                outputText = NotebookConverters.WriteVersoJson(parseConversion.Value);
                break;

            case ConversionDirection.VersoToMarkdown:
                parseConversion = NotebookConverters.ParseVersoJson(inputText);
                if (!parseConversion.Success || parseConversion.Value is null)
                {
                    WriteDiagnostics(parseConversion.Diagnostics);
                    return 1;
                }

                outputText = NotebookConverters.WriteMarkdown(parseConversion.Value);
                break;

            default:
                await Console.Error.WriteLineAsync($"Unsupported conversion direction: {arguments.Direction}");
                return 1;
        }

        WriteDiagnostics(parseConversion.Diagnostics);
        return await WriteOutputAsync(arguments.OutputPath, outputText);
    }

    private static async Task<int> RunMarkdownAsync(CliArguments arguments)
    {
        if (!File.Exists(arguments.InputPath))
        {
            await Console.Error.WriteLineAsync($"Input file not found: {arguments.InputPath}");
            return 1;
        }

        string markdownText;
        try
        {
            markdownText = await File.ReadAllTextAsync(arguments.InputPath, Encoding.UTF8);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Failed to read input file: {exception.Message}");
            return 1;
        }

        var parseConversion = NotebookConverters.ParseMarkdown(markdownText);
        if (!parseConversion.Success || parseConversion.Value is null)
        {
            WriteDiagnostics(parseConversion.Diagnostics);
            return 1;
        }

        WriteDiagnostics(parseConversion.Diagnostics);

        var tempPath = arguments.TempNotebookPath ?? Path.Combine(Path.GetTempPath(), $"rundownmd-{Guid.NewGuid():N}.verso");

        try
        {
            await File.WriteAllTextAsync(tempPath, NotebookConverters.WriteVersoJson(parseConversion.Value), Encoding.UTF8);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Failed to write temp notebook: {exception.Message}");
            return 1;
        }

        try
        {
            var versoExitCode = await RunVersoAsync(tempPath, arguments.TimeoutSeconds, arguments.Verbose);
            if (versoExitCode != 0)
            {
                await Console.Error.WriteLineAsync($"Verso execution failed with exit code {versoExitCode}.");
                if (!arguments.KeepTempNotebook)
                {
                    await Console.Error.WriteLineAsync($"Temp notebook preserved for inspection: {tempPath}");
                    arguments = arguments with { KeepTempNotebook = true };
                }

                return versoExitCode;
            }

            var executedVersoText = await File.ReadAllTextAsync(tempPath, Encoding.UTF8);
            var versoToMarkdown = NotebookConverters.ParseVersoJson(executedVersoText);
            if (!versoToMarkdown.Success || versoToMarkdown.Value is null)
            {
                WriteDiagnostics(versoToMarkdown.Diagnostics);
                return 1;
            }

            WriteDiagnostics(versoToMarkdown.Diagnostics);
            var outputMarkdown = NotebookConverters.WriteMarkdown(versoToMarkdown.Value);
            return await WriteOutputAsync(arguments.OutputPath, outputMarkdown);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Round-trip execution failed: {exception.Message}");
            return 1;
        }
        finally
        {
            if (!arguments.KeepTempNotebook && File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                }
            }
        }
    }

    private static async Task<int> RunVersoAsync(string notebookPath, int timeoutSeconds, bool verbose)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "verso",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add(notebookPath);
        startInfo.ArgumentList.Add("--save");
        startInfo.ArgumentList.Add("--output");
        startInfo.ArgumentList.Add("text");
        startInfo.ArgumentList.Add("--timeout");
        startInfo.ArgumentList.Add(timeoutSeconds.ToString());
        if (verbose)
        {
            startInfo.ArgumentList.Add("--verbose");
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        var stdoutTask = PipeAsync(process.StandardOutput, Console.Out);
        var stderrTask = PipeAsync(process.StandardError, Console.Error);
        await Task.WhenAll(stdoutTask, stderrTask, process.WaitForExitAsync());
        return process.ExitCode;
    }

    private static async Task PipeAsync(StreamReader reader, TextWriter writer)
    {
        string? line;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            await writer.WriteLineAsync(line);
        }
    }

    private static async Task<int> WriteOutputAsync(string outputPath, string outputText)
    {
        try
        {
            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            await File.WriteAllTextAsync(outputPath, outputText, Encoding.UTF8);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Failed to write output file: {exception.Message}");
            return 1;
        }

        await Console.Out.WriteLineAsync(outputPath);
        return 0;
    }

    private static void WriteDiagnostics(IReadOnlyList<ConversionDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            var location = diagnostic.Span is { } span
                ? $" ({span.StartLine}-{span.EndLine})"
                : string.Empty;
            Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code}{location}: {diagnostic.Message}");
        }
    }
}

internal sealed record CliArguments
{
    public static string UsageText =>
        """
        Usage:
          rundown <input-path> [--output <output-path>] [--to markdown|verso]
          rundown run-md <input-md> [--output <output-md>] [--temp <temp-verso-path>] [--timeout <seconds>] [--keep-temp] [--verbose]

        Direction inference:
          .md, .markdown -> verso
          .verso, .json  -> markdown
        """;

    public required CliCommand Command { get; init; }

    public required string InputPath { get; init; }

    public required string OutputPath { get; init; }

    public ConversionDirection Direction { get; init; }

    public string? TempNotebookPath { get; init; }

    public int TimeoutSeconds { get; init; } = 300;

    public bool KeepTempNotebook { get; init; }

    public bool Verbose { get; init; }

    public static CliParseResult Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return CliParseResult.Fail("Missing input path.");
        }

        if (args[0] is "--help" or "-h")
        {
            return CliParseResult.Help();
        }

        return string.Equals(args[0], "run-md", StringComparison.OrdinalIgnoreCase)
            ? ParseRunMarkdown(args[1..])
            : ParseConvert(args);
    }

    private static CliParseResult ParseConvert(string[] args)
    {
        string? inputPath = null;
        string? outputPath = null;
        string? target = null;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];

            if (argument is "--help" or "-h")
            {
                return CliParseResult.Help();
            }

            if (argument is "--output" or "-o")
            {
                if (index + 1 >= args.Length)
                {
                    return CliParseResult.Fail("Missing value for --output.");
                }

                outputPath = args[++index];
                continue;
            }

            if (argument == "--to")
            {
                if (index + 1 >= args.Length)
                {
                    return CliParseResult.Fail("Missing value for --to.");
                }

                target = args[++index];
                continue;
            }

            if (argument.StartsWith('-'))
            {
                return CliParseResult.Fail($"Unknown option: {argument}");
            }

            if (inputPath is not null)
            {
                return CliParseResult.Fail("Only one input path may be provided.");
            }

            inputPath = argument;
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            return CliParseResult.Fail("Missing input path.");
        }

        if (!TryResolveDirection(inputPath, target, out var direction, out var errorMessage))
        {
            return CliParseResult.Fail(errorMessage!);
        }

        outputPath ??= GetDefaultOutputPath(inputPath, direction);
        return CliParseResult.Ok(new CliArguments
        {
            Command = CliCommand.Convert,
            InputPath = Path.GetFullPath(inputPath),
            OutputPath = Path.GetFullPath(outputPath),
            Direction = direction,
        });
    }

    private static CliParseResult ParseRunMarkdown(string[] args)
    {
        string? inputPath = null;
        string? outputPath = null;
        string? tempPath = null;
        var timeoutSeconds = 300;
        var keepTemp = false;
        var verbose = false;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];

            if (argument is "--help" or "-h")
            {
                return CliParseResult.Help();
            }

            if (argument is "--output" or "-o")
            {
                if (index + 1 >= args.Length)
                {
                    return CliParseResult.Fail("Missing value for --output.");
                }

                outputPath = args[++index];
                continue;
            }

            if (argument == "--temp")
            {
                if (index + 1 >= args.Length)
                {
                    return CliParseResult.Fail("Missing value for --temp.");
                }

                tempPath = args[++index];
                continue;
            }

            if (argument == "--timeout")
            {
                if (index + 1 >= args.Length || !int.TryParse(args[++index], out timeoutSeconds) || timeoutSeconds <= 0)
                {
                    return CliParseResult.Fail("Invalid value for --timeout.");
                }

                continue;
            }

            if (argument == "--keep-temp")
            {
                keepTemp = true;
                continue;
            }

            if (argument == "--verbose")
            {
                verbose = true;
                continue;
            }

            if (argument.StartsWith('-'))
            {
                return CliParseResult.Fail($"Unknown option: {argument}");
            }

            if (inputPath is not null)
            {
                return CliParseResult.Fail("Only one input path may be provided.");
            }

            inputPath = argument;
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            return CliParseResult.Fail("Missing input path.");
        }

        var extension = Path.GetExtension(inputPath).ToLowerInvariant();
        if (extension is not ".md" and not ".markdown")
        {
            return CliParseResult.Fail("run-md requires a Markdown input file.");
        }

        outputPath ??= GetExecutedMarkdownOutputPath(inputPath);
        return CliParseResult.Ok(new CliArguments
        {
            Command = CliCommand.RunMarkdown,
            InputPath = Path.GetFullPath(inputPath),
            OutputPath = Path.GetFullPath(outputPath),
            Direction = ConversionDirection.MarkdownToVerso,
            TempNotebookPath = string.IsNullOrWhiteSpace(tempPath) ? null : Path.GetFullPath(tempPath),
            TimeoutSeconds = timeoutSeconds,
            KeepTempNotebook = keepTemp,
            Verbose = verbose,
        });
    }

    private static bool TryResolveDirection(string inputPath, string? target, out ConversionDirection direction, out string? errorMessage)
    {
        errorMessage = null;

        if (!string.IsNullOrWhiteSpace(target))
        {
            switch (target.Trim().ToLowerInvariant())
            {
                case "markdown":
                case "md":
                    direction = ConversionDirection.VersoToMarkdown;
                    return true;
                case "verso":
                    direction = ConversionDirection.MarkdownToVerso;
                    return true;
                default:
                    direction = default;
                    errorMessage = $"Unknown target format: {target}";
                    return false;
            }
        }

        var extension = Path.GetExtension(inputPath).ToLowerInvariant();
        switch (extension)
        {
            case ".md":
            case ".markdown":
                direction = ConversionDirection.MarkdownToVerso;
                return true;
            case ".verso":
            case ".json":
                direction = ConversionDirection.VersoToMarkdown;
                return true;
            default:
                direction = default;
                errorMessage = $"Cannot infer conversion direction from extension '{extension}'. Use --to markdown or --to verso.";
                return false;
        }
    }

    private static string GetDefaultOutputPath(string inputPath, ConversionDirection direction)
    {
        var directory = Path.GetDirectoryName(inputPath) ?? Directory.GetCurrentDirectory();
        var baseName = Path.GetFileNameWithoutExtension(inputPath);

        return direction switch
        {
            ConversionDirection.MarkdownToVerso => Path.Combine(directory, $"{baseName}.verso"),
            ConversionDirection.VersoToMarkdown => Path.Combine(directory, $"{baseName}.md"),
            _ => throw new InvalidOperationException($"Unsupported conversion direction: {direction}"),
        };
    }

    private static string GetExecutedMarkdownOutputPath(string inputPath)
    {
        var directory = Path.GetDirectoryName(inputPath) ?? Directory.GetCurrentDirectory();
        var baseName = Path.GetFileNameWithoutExtension(inputPath);
        return Path.Combine(directory, $"{baseName}.executed.md");
    }
}

internal readonly record struct CliParseResult(CliArguments? Value, string? ErrorMessage, bool IsHelp)
{
    public bool Success => Value is not null;

    public static CliParseResult Ok(CliArguments value) => new(value, null, false);

    public static CliParseResult Fail(string errorMessage) => new(null, errorMessage, false);

    public static CliParseResult Help() => new(null, null, true);
}

internal enum CliCommand
{
    Convert,
    RunMarkdown,
}

internal enum ConversionDirection
{
    MarkdownToVerso,
    VersoToMarkdown,
}
