# JavaScript Object

```codeblock-settings-yaml
id: js-json
kernel: node
run: true
```
```js
const order = { id: 42, customer: "Ada", total: 19.95 };
console.log(JSON.stringify(order, null, 2));
```

```codeblock-output-yaml
for: js-json
kind: stdout
```
```json
{
  "id": 42,
  "customer": "Ada",
  "total": 19.95
}
```
