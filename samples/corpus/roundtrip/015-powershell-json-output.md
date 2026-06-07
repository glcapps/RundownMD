# PowerShell Json

```codeblock-settings-yaml
id: ps-json
kernel: powershell
```

```powershell
@{
    Name = "sam"
    Count = 3
} | ConvertTo-Json
```

```codeblock-output-yaml
for: ps-json
kind: value
```

```json
{
  "Name": "sam",
  "Count": 3
}
```