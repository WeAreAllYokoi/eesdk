# TableLayout

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

What a table symbol holds. Get one from [`GameApiDescriptor.Table`](GameApiDescriptor.md#gameapidescriptortablestring).

## `TableLayout`

```csharp
public sealed class TableLayout
```

What a table symbol holds. Its address is found in the loaded game, and never kept here.

### `TableLayout.Symbol`

```csharp
public string Symbol { get; }
```

The symbol, such as `gSpeciesInfo`.

Read-only.

### `TableLayout.Element`

```csharp
public string? Element { get; }
```

The element: a struct tag, or `u8`, `u16`, `u32`, `s8`, `s16` or `s32`; `null` for a pointer variable.

Read-only.

### `TableLayout.PointerTo`

```csharp
public string? PointerTo { get; }
```

For a pointer variable, such as `gSaveBlock1Ptr`, the struct it points at; otherwise `null`.

Read-only.

### `TableLayout.Dimensions`

```csharp
public IReadOnlyList<int> Dimensions { get; }
```

The dimensions, outermost first; empty for a single object or a table that ends with a terminator.

Read-only.

### `TableLayout.Until`

```csharp
public Terminator? Until { get; }
```

For a table whose length isn't declared, the row that ends it. See [`Terminator`](Terminator.md).

Read-only.

### `TableLayout.IsScalar(string)`

```csharp
public static bool IsScalar(string element)
```

Whether a list element type is a primitive integer (`u8` to `s32`) rather than a struct.

| Parameter | Type | Meaning |
|---|---|---|
| `element` | `string` | The element type, as the descriptor names it. |

**Returns:** true for `u8`, `u16`, `u32`, `s8`, `s16` and `s32`.
