# Simple Query

```codeblock-settings-yaml
id: cs-linq
kernel: dotnet
session: main
role: analysis
```

```csharp
var numbers = new[] { 1, 2, 3, 4, 5 };
var even = numbers.Where(n => n % 2 == 0).ToArray();
string.Join(",", even)
```

```codeblock-output-yaml
for: cs-linq
kind: value
```

```text
2,4
```