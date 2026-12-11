# DurableRegionLayout

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

One region a native-save build keeps. Get them from [`GameApiDescriptor.Durable`](GameApiDescriptor.md#gameapidescriptordurable).

## `DurableRegionLayout`

```csharp
public sealed record DurableRegionLayout
```

One region a build with a native save boundary keeps.

### `DurableRegionLayout(string, uint, string, bool)`

```csharp
public DurableRegionLayout(string Section, uint Value, string Struct, bool IsArray)
```

Describes a region. The descriptor makes these when it's read.

| Parameter | Type | Meaning |
|---|---|---|
| `Section` | `string` | The section's enumerator. |
| `Value` | `uint` | Its value. |
| `Struct` | `string` | The struct the region holds. |
| `IsArray` | `bool` | Whether it holds any number of the struct. |

### `DurableRegionLayout.Section`

```csharp
public string Section { get; init; }
```

The section's `enum ADMG_SaveSection` enumerator, such as `ADMG_SAVE_SECTION_SAVEBLOCK1`.

Set when the object is created (`init`), read-only after that.

### `DurableRegionLayout.Value`

```csharp
public uint Value { get; init; }
```

The enumerator's value, as the game passes it to the save boundary.

Set when the object is created (`init`), read-only after that.

### `DurableRegionLayout.Struct`

```csharp
public string Struct { get; init; }
```

The struct the region holds.

Set when the object is created (`init`), read-only after that.

### `DurableRegionLayout.IsArray`

```csharp
public bool IsArray { get; init; }
```

Whether the region holds any number of the struct, rather than exactly one.

Set when the object is created (`init`), read-only after that.
