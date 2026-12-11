# IRowWriter

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

Writing a row of a content table by member name, as a game SDK plugin sees it.

## `IRowWriter`

```csharp
public interface IRowWriter
```

Writes one row of a content table by member name, as the build's descriptor lays the row's struct out. Each method returns the same writer, so calls chain.

The platform's [`IRowWriter`](IRowWriter.md) implements it, and a mod's declarations get one for each row they write.

### `IRowWriter.Set(string, long, int)`

```csharp
IRowWriter Set(string field, long value, int index = 0)
```

Sets an integer, enum or bool member, or element `index` of an array member.

**Default:** `index` is 0.

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, `InvalidOperationException` if it isn't
an integer, and `ArgumentOutOfRangeException` for a value that doesn't fit it, or an index the member doesn't have.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `value` | `long` | The value. |
| `index` | `int` | For an array, the element; otherwise 0. |

**Returns:** the writer.

### `IRowWriter.Set(string, ContentRef, int, string?)`

```csharp
IRowWriter Set(string field, ContentRef reference, int index = 0, string? kind = null)
```

Sets a content ID member to the ID of `reference`.

**Default:** `index` is 0, and `kind` is `null`.

**Warnings.** Throws `InvalidOperationException` if the member holds no content ID and no kind was given. A reference
the registry can't resolve throws. Otherwise the same as [`Set(string, long, int)`](#irowwritersetstring-long-int).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `reference` | `ContentRef` | The content. See [`ContentRef`](ContentRef.md). |
| `index` | `int` | For an array, the element; otherwise 0. |
| `kind` | `string?` | The content's kind, or `null` to take the kind the descriptor gives the member. |

**Returns:** the writer.

### `IRowWriter.SetUnsigned(string, ulong)`

```csharp
IRowWriter SetUnsigned(string field, ulong value)
```

Sets a whole unsigned integer member to `value`, all of its bits ([`Set`](#irowwritersetstring-long-int) takes a signed value, so it cannot set the top bit of a 64-bit member).

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, `InvalidOperationException` if it isn't a whole unsigned integer
member (a bit field, or wider than 8 bytes), and `ArgumentOutOfRangeException` if `value` doesn't fit its bytes.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `value` | `ulong` | The value, all of its bits. |

**Returns:** the same writer.

### `IRowWriter.GetUnsigned(string)`

```csharp
ulong GetUnsigned(string field)
```

The value an unsigned integer member holds now (what [`CopyFrom`](#irowwritercopyfromcontentref) or a patched row started with, or what was set), for a game SDK's helpers that change some bits of a member (a trainer's `aiFlags`).

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, and `InvalidOperationException` if it isn't a whole unsigned integer
member (a bit field, or wider than 8 bytes).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |

**Returns:** the value.

### `IRowWriter.SetText(string, string)`

```csharp
IRowWriter SetText(string field, string text)
```

Sets a text member: a character array (encoded and terminated, it must fit) or a pointer to text.

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, and `ArgumentOutOfRangeException` if the
encoded text is longer than the array. Empty text, and text the encoding can't write, throw `ArgumentException`. For a
pointer member, see
[`SetPointer`](#irowwritersetpointerstring-uint).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `text` | `string` | The text. |

**Returns:** the writer.

### `IRowWriter.SetData(string, ReadOnlySpan<byte>, int)`

```csharp
IRowWriter SetData(string field, ReadOnlySpan<byte> data, int alignment = 4)
```

Sets a pointer member to data the registry places in native memory for the mod.

**Default:** `alignment` is 4.

**Warnings.** Throws `ArgumentOutOfRangeException` unless `alignment` is a power of two up to 64 KiB. Otherwise the same
as [`SetPointer`](#irowwritersetpointerstring-uint).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `data` | `ReadOnlySpan<byte>` | The data. |
| `alignment` | `int` | The data's alignment, in bytes. |

**Returns:** the writer.

### `IRowWriter.SetLinkedData(string, int, Func<uint, byte[]>, int)`

```csharp
IRowWriter SetLinkedData(string field, int length, Func<uint, byte[]> bytesAt, int alignment = 4)
```

Sets a pointer member to `length` bytes placed in native memory whose content depends on where they are (code with addresses inside it, like a battle script): `bytesAt` gets the address and returns the bytes.

**Default:** `alignment` is 4.

**Warnings.** Throws `ArgumentNullException` if `bytesAt` is null, `ArgumentOutOfRangeException` for a length under 1
or an `alignment` that isn't a power of two up to 64 KiB, and `InvalidOperationException` if `bytesAt` returns another
length. Otherwise the same as
[`SetPointer`](#irowwritersetpointerstring-uint).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `length` | `int` | How many bytes, at least 1. |
| `bytesAt` | `Func<uint, byte[]>` | Makes the bytes for an address. |
| `alignment` | `int` | The data's alignment, in bytes. |

**Returns:** the writer.

### `IRowWriter.SetResource(string, ModKey, string, int)`

```csharp
IRowWriter SetResource(string field, ModKey key, string format, int alignment = 4)
```

Sets a pointer member to a resource: `key` resolved through the resource store to `format` (converted when the winning source is in another format) and placed in native memory for the mod. The game SDK picks the format each member needs, such as LZ77-compressed tiles for a picture the game decompresses.

**Default:** `alignment` is 4.

**Warnings.** Throws `InvalidOperationException` if the resource is missing, can't be converted to the format, or its
source isn't valid; the message names the member and why. Throws `ArgumentOutOfRangeException` unless `alignment` is a
power of two up to 64 KiB. Otherwise the same as [`SetPointer`](#irowwritersetpointerstring-uint).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `key` | `ModKey` | The resource's key. See [`ModKey`](ModKey.md). |
| `format` | `string` | The format the member needs. |
| `alignment` | `int` | The data's alignment, in bytes. |

**Returns:** the writer.

### `IRowWriter.Place(ReadOnlySpan<byte>, int)`

```csharp
uint Place(ReadOnlySpan<byte> data, int alignment = 4)
```

Places data in native memory for the mod, as [`SetData`](#irowwritersetdatastring-readonlyspanbyte-int) does, and returns its address.

**Default:** `alignment` is 4.

**Warnings.** Throws `ArgumentOutOfRangeException` unless `alignment` is a power of two up to 64 KiB.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `ReadOnlySpan<byte>` | The bytes. |
| `alignment` | `int` | What the address must be a multiple of. |

**Returns:** the address the data was placed at.

### `IRowWriter.SetPointer(string, uint)`

```csharp
IRowWriter SetPointer(string field, uint address)
```

Sets a pointer member to a guest address.

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, and `InvalidOperationException` if it
isn't a pointer.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `address` | `uint` | The address. |

**Returns:** the writer.

### `IRowWriter.GetPointer(string)`

```csharp
uint GetPointer(string field)
```

The guest address a pointer member holds now (what [`CopyFrom`](#irowwritercopyfromcontentref) copied, or what was set).

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, and `InvalidOperationException` if the member isn't a pointer.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |

**Returns:** the address.

### `IRowWriter.SetFunction(string, string, NativeBody)`

```csharp
IRowWriter SetFunction(string field, string signature, NativeBody body)
```

Sets a function pointer member to a typed native function: the game's arguments arrive as `signature` says (`u32(u16, ptr)`), and what `body` returns goes back as its result. If the body throws, the game stops and the mod whose content operation set the function is named (the one that wrote this, which for a patch of another mod's row isn't the mod that added it). The descriptor must measure this member's callback prototype, and the supplied signature must match exactly.

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member, `NotSupportedException` if the
descriptor measures no prototype for it or it's one the SDK can't call, and `ArgumentException` if the signature
doesn't match. A signature that isn't one throws `FormatException`, and a null one `ArgumentNullException`.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `signature` | `string` | The prototype, in descriptor codes. |
| `body` | `NativeBody` | What runs. See [`NativeBody`](NativeBody.md). |

**Returns:** the writer.

### `IRowWriter.Member(string, Action<IRowWriter>)`

```csharp
IRowWriter Member(string field, Action<IRowWriter> write)
```

Writes the members of a struct member (`ADMG_AddedMapSection.location`, `SpeciesInfo.overworldData`) by name, as a row of its own struct; the member as a whole counts as written.

**Warnings.** Throws `ArgumentNullException` if `write` is null, `KeyNotFoundException` if the struct has no such
member, and `InvalidOperationException` if it isn't a struct.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `write` | `Action<IRowWriter>` | Writes the inner struct. |

**Returns:** the writer.

### `IRowWriter.CopyFrom(ContentRef)`

```csharp
IRowWriter CopyFrom(ContentRef source)
```

Copies every member of another row of the same kind (a base row by name, or content added earlier in composition order), as the starting point the members you set then change.

Every member counts as written. So in a [`Patch`](IModContent.md#imodcontentpatchstring-contentref-actionirowwriter-ireadonlylistint),
`CopyFrom` clashes with every member another mod writes to the row, and the mod higher in the
[load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) keeps each one. A `CopyFrom` in a mod higher than another therefore
replaces everything the lower mod wrote to that row.

**Warnings.** Throws `InvalidOperationException` if this row isn't one of a content kind, such as an inner struct,
`KeyNotFoundException` if `source` doesn't resolve, and `ArgumentOutOfRangeException` if it names a row past the table.

| Parameter | Type | Meaning |
|---|---|---|
| `source` | `ContentRef` | The row to copy. |

**Returns:** the writer.

### `IRowWriter.Load(ReadOnlySpan<byte>)`

```csharp
IRowWriter Load(ReadOnlySpan<byte> bytes)
```

Overwrites the row (or struct member) with `bytes`; every member counts as written.

**Warnings.** Throws `ArgumentException` if `bytes` is not the struct's size.

| Parameter | Type | Meaning |
|---|---|---|
| `bytes` | `ReadOnlySpan<byte>` | The struct's new bytes. |

**Returns:** the same writer.

### `IRowWriter.ReadRowOf(string, ContentRef)`

```csharp
byte[] ReadRowOf(string kind, ContentRef row)
```

The bytes of another row of a kind's table as composed so far, for a game SDK's helpers that start from part of one.

For a kind with several copies of each row, it reads the copy this writer writes, or the kind's fallback copy where
that one is absent.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The kind whose table it is. |
| `row` | `ContentRef` | The row. See [`ContentRef`](ContentRef.md). |

**Returns:** the row's bytes.

### `IRowWriter.SetList(string, IEnumerable<Action<IRowWriter>>)`

```csharp
IRowWriter SetList(string field, IEnumerable<Action<IRowWriter>> items)
```

Sets a pointer member to a list the registry places in native memory: one element per item, each written like a row, then the list's terminator, as the descriptor describes the member's list (`SpeciesInfo.levelUpLearnset`).

**Warnings.** Throws `ArgumentNullException` if `items` is null, and `InvalidOperationException` if the descriptor
describes no list for the member, or a list of plain integers, which takes
[`SetScalarList`](#irowwritersetscalarliststring-ienumerablelong).

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `items` | `IEnumerable<Action<IRowWriter>>` | One writer for each element. |

**Returns:** the writer.

### `IRowWriter.SetScalarList(string, IEnumerable<long>)`

```csharp
IRowWriter SetScalarList(string field, IEnumerable<long> items)
```

Sets a pointer to a primitive integer list, using the descriptor's element width, count and end marker. Values and the end marker must fit; the marker is appended automatically and must not occur among the items.

**Warnings.** Throws `ArgumentNullException` if `items` is null, and `InvalidOperationException` if the member isn't a
pointer to a list of integers the descriptor describes. Throws `ArgumentOutOfRangeException` for a value that doesn't
fit the element, and `ArgumentException` for an item equal to the end marker, or the wrong number of items for a list
of fixed length.

| Parameter | Type | Meaning |
|---|---|---|
| `field` | `string` | The member's name. |
| `items` | `IEnumerable<long>` | The integers. |

**Returns:** the writer.

### `IRowWriter.Struct`

```csharp
string Struct { get; }
```

The name of the row's struct, as its layout gives it.

Read-only.

### `IRowWriter.Descriptor`

```csharp
GameApiDescriptor Descriptor { get; }
```

The build's descriptor the row is laid out from.

Read-only.
