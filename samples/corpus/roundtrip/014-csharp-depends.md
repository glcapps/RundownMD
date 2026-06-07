# Dependency Example

```codeblock-settings-yaml
id: setup
kernel: dotnet
role: setup
```

```csharp
var rows = new[] { 10, 20, 30 };
```

```codeblock-settings-yaml
id: compute
kernel: dotnet
role: analysis
depends:
  - setup
```

```csharp
rows.Sum()
```

```codeblock-output-yaml
for: compute
kind: value
```

```text
60
```