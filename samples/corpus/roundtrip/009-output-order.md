# Output Order

```codeblock-settings-yaml
id: ordered
kernel: dotnet
```

```csharp
Console.WriteLine("before");
Console.Error.WriteLine("problem");
Console.WriteLine("after");
```

```codeblock-output-yaml
for: ordered
kind: stdout
```

```text
before
```

```codeblock-output-yaml
for: ordered
kind: stderr
```

```text
problem
```

```codeblock-output-yaml
for: ordered
kind: stdout
```

```text
after
```