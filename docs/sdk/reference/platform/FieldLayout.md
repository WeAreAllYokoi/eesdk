# FieldLayout

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

One member of one of the build's structs. Get one from a [`StructLayout`](StructLayout.md).

## `FieldLayout`

```csharp
public sealed class FieldLayout
```

One struct member, as the build's compiler laid it out. For a bit field, [`Offset`](#fieldlayoutoffset) and
[`Size`](#fieldlayoutsize) are the smallest aligned load that holds it.

### `FieldLayout.Name`

```csharp
public string Name { get; }
```

The member's C name, or its path inside anonymous structs and unions, such as `zMove.effect`.

Read-only.

### `FieldLayout.CType`

```csharp
public string CType { get; }
```

The member's declared C type, as the debug information spells it.

Read-only.

### `FieldLayout.Kind`

```csharp
public FieldKind Kind { get; }
```

What the member holds: an unsigned or signed integer, a bool, an enum, a pointer, a struct, a union, an array, a
floating-point value, or something else.

Read-only.

### `FieldLayout.Offset`

```csharp
public int Offset { get; }
```

Its offset in the struct, in bytes.

Read-only.

### `FieldLayout.Size`

```csharp
public int Size { get; }
```

Its size, in bytes.

Read-only.

### `FieldLayout.IsBitField`

```csharp
public bool IsBitField { get; }
```

Whether it's a bit field.

Read-only.

### `FieldLayout.BitShift`

```csharp
public int BitShift { get; }
```

For a bit field, where its lowest bit is in the little-endian load at [`Offset`](#fieldlayoutoffset).

Read-only.

### `FieldLayout.BitCount`

```csharp
public int BitCount { get; }
```

For a bit field, how many bits wide it is.

Read-only.

### `FieldLayout.IsSigned`

```csharp
public bool IsSigned { get; }
```

Whether its value is signed: a signed integer, or an enum with a signed underlying type.

Read-only.

### `FieldLayout.EnumName`

```csharp
public string? EnumName { get; }
```

For an enum, its tag, such as `Species`; otherwise `null`.

Read-only.

### `FieldLayout.StructName`

```csharp
public string? StructName { get; }
```

For a struct, or a pointer to one, the struct's tag; otherwise `null`.

Read-only.

### `FieldLayout.Element`

```csharp
public ElementLayout? Element { get; }
```

For an array, what one element is; otherwise `null`.

Read-only.

### `FieldLayout.Dimensions`

```csharp
public IReadOnlyList<int> Dimensions { get; }
```

For an array, its dimensions, so `u8 x[10][21]` is 10 and 21; otherwise empty.

Read-only.

### `FieldLayout.IsAggregate`

```csharp
public bool IsAggregate { get; }
```

Whether it's an anonymous struct or union, whose members follow it in the list, by path.

Read-only.

### `FieldLayout.Content`

```csharp
public string? Content { get; }
```

For a content ID, the kind it refers to, such as `species`, `moves` or `items`; otherwise `null`. An array says it on
its [`Element`](#fieldlayoutelement).

Read-only.

### `FieldLayout.Callback`

```csharp
public FunctionPrototype? Callback { get; }
```

For a function pointer, the measured prototype of the function it points at; `null` when there's none, or for a data
pointer. See [`FunctionPrototype`](FunctionPrototype.md).

Read-only.
