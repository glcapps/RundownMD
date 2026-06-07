# JavaScript Object

```codeblock-settings-yaml
id: js-json
kernel: node
```

```js
const order = { id: 42, customer: "Ada", total: 19.95 };
JSON.stringify(order, null, 2);
```

```codeblock-output-yaml
for: js-json
kind: value
```

```json
{
  "id": 42,
  "customer": "Ada",
  "total": 19.95
}
```