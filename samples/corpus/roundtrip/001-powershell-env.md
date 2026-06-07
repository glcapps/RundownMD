# Environment Check

```codeblock-settings-yaml
id: ps-env
kernel: powershell
role: setup
```

```powershell
$PSVersionTable.PSVersion.ToString()
Get-Date -Format "yyyy-MM-dd"
```

```codeblock-output-yaml
for: ps-env
kind: stdout
```

```text
7.4.0
2026-06-06
```