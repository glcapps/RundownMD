# Fence Escaping

```codeblock-settings-yaml
id: fence-demo
kernel: dotnet
```

````csharp
var embedded = "```";
Console.WriteLine(embedded);
````

```codeblock-output-yaml
for: fence-demo
kind: stdout
```

````text
```
````