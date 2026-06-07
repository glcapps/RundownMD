# Mixed Languages

This one exercises several ordinary code cells in one document.

```codeblock-settings-yaml
id: cb-0001
```

```powershell
"alpha","beta","gamma" -join ","
```

```codeblock-settings-yaml
id: cb-0002
```

```csharp
var today = new DateOnly(2026, 6, 6);
today.DayOfWeek.ToString()
```

```codeblock-settings-yaml
id: cb-0003
```

```javascript
["north", "south"].map(x => x.toUpperCase()).join(" | ");
```