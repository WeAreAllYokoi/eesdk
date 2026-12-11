# FieldAccess

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

A ready-made reader for one struct member. Get one from `game.Layout.Access`, or from
[`StructLayout.Access`](StructLayout.md#structlayoutaccessstring).

## `FieldAccess`

```csharp
public sealed class FieldAccess
```

Reads one struct member out of the game's memory, with its offset, width, bit position and sign worked out once, when
the layout loads. Reads peek at memory, so they cost the game no cycles; they work on RAM and ROM only.

A reader can be for a member the active layout doesn't have: then [`IsAvailable`](#fieldaccessisavailable) is
`false`, and every read throws `NotSupportedException`.

**Example:**

```csharp
var hp = game.Layout.Access("BattlePokemon", "hp");
uint battler0 = game.Symbols.Address("gBattleMons");
uint current = hp.ReadUInt(battler0);
```

### `FieldAccess.AddressIn(uint)`

```csharp
public uint AddressIn(uint structAddress)
```

The member's address in a struct.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |

**Returns:** the member's address.

**Warnings.** Throws `NotSupportedException` if the layout doesn't have the member.

### `FieldAccess.ReadUInt(uint)`

```csharp
public uint ReadUInt(uint structAddress)
```

The member's value, without its sign; a bit field is shifted down and masked. It works for members of up to 4 bytes,
and bit fields of up to 32 bits.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |

**Returns:** the value.

**Warnings.** Throws `NotSupportedException` if the layout doesn't have the member, and `InvalidOperationException` if
it's wider than 32 bits.

### `FieldAccess.ReadInt(uint)`

```csharp
public int ReadInt(uint structAddress)
```

The member's value, extended by its sign from its width. It works for members of up to 4 bytes, and bit fields of up
to 32 bits.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |

**Returns:** the value.

**Warnings.** The same as [`ReadUInt`](#fieldaccessreaduintuint).

### `FieldAccess.ReadUInt64(uint)`

```csharp
public ulong ReadUInt64(uint structAddress)
```

The member's value, without its sign, for members of any width up to 8 bytes.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |

**Returns:** the value.

**Warnings.** Throws `NotSupportedException` if the layout doesn't have the member, and `InvalidOperationException`
for a member that isn't 1, 2, 4 or 8 bytes.

### `FieldAccess.ReadInt64(uint)`

```csharp
public long ReadInt64(uint structAddress)
```

The member's value, extended by its sign from its width.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |

**Returns:** the value.

**Warnings.** The same as [`ReadUInt64`](#fieldaccessreaduint64uint).

### `FieldAccess.ReadBool(uint)`

```csharp
public bool ReadBool(uint structAddress)
```

Whether the member is nonzero.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |

**Returns:** `true` if it's nonzero.

**Warnings.** The same as [`ReadUInt64`](#fieldaccessreaduint64uint).

### `FieldAccess.ReadElement(uint, int)`

```csharp
public uint ReadElement(uint structAddress, int index)
```

An element of an array member, without its sign. An array of more than one dimension is counted row by row.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |
| `index` | `int` | The element, from 0. |

**Returns:** the element.

**Warnings.** See [`ElementAddress`](#fieldaccesselementaddressuint-int).

### `FieldAccess.ReadElement(uint, int, int)`

```csharp
public uint ReadElement(uint structAddress, int row, int column)
```

An element of a two-dimensional array member, without its sign.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |
| `row` | `int` | The row, from 0. |
| `column` | `int` | The column, from 0. |

**Returns:** the element.

**Warnings.** See [`ElementAddress`](#fieldaccesselementaddressuint-int-int).

### `FieldAccess.ReadElementInt(uint, int)`

```csharp
public int ReadElementInt(uint structAddress, int index)
```

An element of an array member, extended by its sign from the element's width.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |
| `index` | `int` | The element, from 0. |

**Returns:** the element.

**Warnings.** See [`ElementAddress`](#fieldaccesselementaddressuint-int).

### `FieldAccess.ReadElementInt(uint, int, int)`

```csharp
public int ReadElementInt(uint structAddress, int row, int column)
```

An element of a two-dimensional array member, extended by its sign.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |
| `row` | `int` | The row, from 0. |
| `column` | `int` | The column, from 0. |

**Returns:** the element.

**Warnings.** See [`ElementAddress`](#fieldaccesselementaddressuint-int-int).

### `FieldAccess.ElementAddress(uint, int)`

```csharp
public uint ElementAddress(uint structAddress, int index)
```

The address of an element of an array member.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |
| `index` | `int` | The element, from 0. |

**Returns:** the element's address.

**Warnings.** Throws `NotSupportedException` if the layout doesn't have the member, `InvalidOperationException` if it
isn't an array, and `ArgumentOutOfRangeException` for an element it doesn't have.

### `FieldAccess.ElementAddress(uint, int, int)`

```csharp
public uint ElementAddress(uint structAddress, int row, int column)
```

The address of an element of a two-dimensional array member.

| Parameter | Type | Meaning |
|---|---|---|
| `structAddress` | `uint` | The struct's address. |
| `row` | `int` | The row, from 0. |
| `column` | `int` | The column, from 0. |

**Returns:** the element's address.

**Warnings.** Throws `NotSupportedException` if the layout doesn't have the member, `InvalidOperationException` if it
isn't a two-dimensional array, and `ArgumentOutOfRangeException` for a row or column outside it.

### `FieldAccess.Struct`

```csharp
public StructLayout? Struct { get; }
```

The struct the member belongs to, or `null` for a member the active layout doesn't have.

Read-only.

### `FieldAccess.Field`

```csharp
public FieldLayout? Field { get; }
```

The member, or `null` for one the active layout doesn't have. See [`FieldLayout`](FieldLayout.md).

Read-only.

### `FieldAccess.GameId`

```csharp
public string GameId { get; }
```

The build the offsets belong to.

Read-only.

### `FieldAccess.IsAvailable`

```csharp
public bool IsAvailable { get; }
```

Whether the active layout has the member. Reading one it doesn't have throws `NotSupportedException`.

Read-only.

### `FieldAccess.Unavailable(string)`

```csharp
public static FieldAccess Unavailable(string message)
```

A member the build does not have: every read throws, with `message` saying which.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | What a read throws with. |

**Returns:** the unavailable member.

### `FieldAccess.Load(uint, int)`

```csharp
public static ulong Load(uint address, int size)
```

Reads an unsigned value of `size` bytes at `address`, without costing the game any cycles.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to read. |
| `size` | `int` | 1, 2, 4 or 8. |

**Returns:** the value.

**Warnings.** Throws `InvalidOperationException` for any other size, or when no host has bound a machine, and
`ArgumentOutOfRangeException` when the value doesn't lie wholly inside work RAM, ROM or native memory.
