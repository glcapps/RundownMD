# RundownMD

`RundownMD` is a Markdown-first notebook conversion library and CLI for moving between fenced-code Markdown documents and notebook formats.

The durable source artifact is Markdown. Notebook runtimes and file formats are treated as adapters, not the canonical authoring format. Verso is the first implemented adapter target, but not the intended limit of the project.

## What It Does

- Parses ordinary fenced code blocks into a neutral notebook model
- Converts Markdown to notebook formats
- Converts notebook formats back to Markdown
- Preserves `codeblock-settings-yaml` and `codeblock-output-yaml` semantics
- Provides a `run-md` CLI workflow that:
  - converts Markdown to a temporary notebook file
  - executes it with the configured notebook runtime
  - saves outputs back into the notebook
  - converts the executed notebook back to Markdown

## Markdown Dialect

Plain Markdown with fenced code blocks is already valid input.

````md
# Demo

```csharp
Console.WriteLine("hello");
```
````

Metadata blocks refine behavior but are not required.

````md
```codeblock-settings-yaml
id: setup
kernel: dotnet
edit: false
```
```csharp
Console.WriteLine("hello");
```

```codeblock-output-yaml
for: setup
kind: stdout
```
```text
hello
```
````

## Current Behavior

- All ordinary fenced code blocks become notebook code cells unless structurally interpreted as output payloads.
- `codeblock-settings-yaml` annotates the next ordinary fenced block.
- `codeblock-output-yaml` annotates the next fenced block regardless of that block's fence language.
- Deferred reserved blocks such as `document-settings-yaml` are preserved as content unless explicitly enabled and interpreted.
- Raw Markdown prose is preserved as Markdown blocks between cell groups.
- Prose inserted between a code cell and its attached outputs is not preserved as a distinct positional concept in the neutral model. Outputs are attached directly to the code cell.

## CLI

Build or run the CLI project:

```bash
dotnet run --project RundownMD.Cli -- samples/demo.md
```

Convert Markdown to a notebook file:

```bash
dotnet run --project RundownMD.Cli -- samples/demo.md
```

Convert a notebook file back to Markdown:

```bash
dotnet run --project RundownMD.Cli -- samples/demo.verso --output samples/demo.md
```

Execute Markdown through a notebook runtime and round-trip back:

```bash
dotnet run --project RundownMD.Cli -- run-md samples/corpus/005-javascript-basic.md --output samples/corpus/005-javascript-basic.executed.md --verbose
```

`run-md` prerequisites in the current implementation:

- `verso` installed and on `PATH`
- the target kernel available in the current Verso install
- write access to the output path and temporary notebook path

## Self-Contained CLI Publish

The CLI can be published self-contained.

Example:

```bash
dotnet publish RundownMD.Cli/RundownMD.Cli.csproj -c Release -r osx-arm64 --self-contained true
```

Single-file example:

```bash
dotnet publish RundownMD.Cli/RundownMD.Cli.csproj -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true
```

## Samples

Authored Markdown samples live in [samples/corpus](samples/corpus). Generated `.verso`, `.roundtrip.md`, and `.executed.md` files are ignored by Git.

## Tests

Run the test suite with:

```bash
env DOTNET_CLI_HOME=/tmp/dotnet DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 dotnet test RundownMD.slnx --no-restore
```

## Scope and Non-Goals

This project is not trying to be a full-fidelity serializer for every notebook runtime or file format.

Out of scope or adapter-specific for now:

- adapter-specific layout metadata
- embedded binary outputs
- exact Markdown whitespace preservation
- exact YAML textual preservation
- full notebook-native metadata fidelity beyond the Markdown-first subset

## License

MIT
