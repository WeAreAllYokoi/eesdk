# InputControl

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Input`.

A physical control, a key or a gamepad button, that an [action](InputAction.md#inputaction) uses.

## `InputControl`

```csharp
public readonly record struct InputControl
```

A physical control, written `device:control`. The host names its devices' controls; the runtime only compares names.
The native host uses SDL's names:

- `key:` and the scancode's name, the physical key: `key:F6`, `key:X`, `key:Return`;
- `pad:` and the gamepad control's name: `pad:leftshoulder`, `pad:back`, or an axis direction such as `pad:lefty+`.

### `InputControl(string)`

```csharp
public InputControl(string Name)
```

Names a control.

| Parameter | Type | Meaning |
|---|---|---|
| `Name` | `string` | The control's name, such as `key:F6`. |

### `InputControl.ToString()`

```csharp
public override string ToString()
```

The control as text.

**Returns:** its [`Name`](#inputcontrolname).

### `InputControl.Name`

```csharp
public string Name { get; init; }
```

The control's name.

Set when the object is created (`init`), read-only after that.
