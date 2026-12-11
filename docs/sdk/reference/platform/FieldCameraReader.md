# FieldCameraReader

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

Reads the overworld camera. Get it from [`FieldPresentation.Camera`](FieldPresentation.md#fieldpresentationcamera).

## `FieldCameraReader`

```csharp
public sealed class FieldCameraReader
```

Reads the field camera. `struct FieldCameraOffset` and `struct CameraObject` are the same in every Gen III
decompilation. When the descriptor doesn't measure them, their offsets are pinned to the source and checked on each
read: the tile offsets must be ring tiles, below 32, and the camera's callback 0 or a function the build names.
`SaveBlock1.pos` comes from the descriptor.

### `FieldCameraReader.TryRead(string?)`

```csharp
public FieldCamera? TryRead(out string? reason)
```

The camera now.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string?` | Set to why it can't be read, or `null`. |

**Returns:** the camera, or `null` when a symbol or member is missing, the save blocks aren't set up, or a check fails.

### `FieldCameraReader.LayoutSources`

```csharp
public IReadOnlyDictionary<string, string> LayoutSources { get; }
```

Where each struct's offsets come from, by struct name.

Read-only.
