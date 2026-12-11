# GameApiDescriptor

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

What the build's own compiler measured about it. Get it from `game.Layout.Descriptor`.

## `GameApiDescriptor`

```csharp
public sealed class GameApiDescriptor
```

The game API descriptor of one build, generated from the build's own compiler: its struct layouts with their C types,
its constants and name tables, what its table symbols hold, and the prototype of every function it compiles. It records
no address; addresses come from the game assembly the host loaded. A section only one game uses, such as Emerald
Expansion's flag and var rules, is read by that game's SDK through
[`TryGetSection`](#gameapidescriptortrygetsectionstring-jsonelement).

The descriptor files are in ADMG-101's `target-profiles/api-descriptors/`, one per game ID.

**Example:**

```csharp
var descriptor = game.Layout.Descriptor;
int size = descriptor.Struct("SpeciesInfo").Size;
bool found = descriptor.TryGetNamedValue("SPECIES_PIKACHU", out long pikachu);
```

### `GameApiDescriptor.Format`

```csharp
public const string Format = "admg101-game-api-descriptor"
```

The `format` a descriptor file names.

Read-only.

### `GameApiDescriptor.FormatVersion`

```csharp
public const int FormatVersion = 1
```

The `formatVersion` this platform reads.

Read-only.

### `GameApiDescriptor.AbiApcsGnu`

```csharp
public const string AbiApcsGnu = "apcs-gnu"
```

The [`Abi`](#gameapidescriptorabi) of a build compiled with `-mabi=apcs-gnu`, as the GBA decompilations are.

Read-only.

### `GameApiDescriptor.AbiAapcs`

```csharp
public const string AbiAapcs = "aapcs"
```

The [`Abi`](#gameapidescriptorabi) of a build compiled for the ARM AAPCS.

Read-only.

### `GameApiDescriptor.Struct(string)`

```csharp
public StructLayout Struct(string name)
```

A struct's layout.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The struct's C tag. |

**Returns:** the layout. See [`StructLayout`](StructLayout.md).

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such struct.

### `GameApiDescriptor.Constant(string)`

```csharp
public long Constant(string name)
```

The value of a constant the compiler evaluated.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The constant's name. |

**Returns:** the value.

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such constant. Names in the name tables, such as
`SPECIES_PIKACHU`, aren't constants here: use [`TryGetNamedValue`](#gameapidescriptortrygetnamedvaluestring-long).

### `GameApiDescriptor.Table(string)`

```csharp
public TableLayout Table(string symbol)
```

What a table symbol holds.

| Parameter | Type | Meaning |
|---|---|---|
| `symbol` | `string` | The symbol, such as `gSpeciesInfo`. |

**Returns:** the table's layout. See [`TableLayout`](TableLayout.md).

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such table.

### `GameApiDescriptor.Access(string, string)`

```csharp
public FieldAccess Access(string structName, string fieldName)
```

The ready-made reader for a struct member.

| Parameter | Type | Meaning |
|---|---|---|
| `structName` | `string` | The struct's C tag. |
| `fieldName` | `string` | The member's name or path. |

**Returns:** the reader. See [`FieldAccess`](FieldAccess.md).

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such struct or member.

### `GameApiDescriptor.TryGetPrototype(string, FunctionPrototype?)`

```csharp
public bool TryGetPrototype(string name, out FunctionPrototype? prototype)
```

A function's prototype, if the descriptor has one by that name.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's C name. |
| `prototype` | `FunctionPrototype?` | Set to the prototype, or `null`. See [`FunctionPrototype`](FunctionPrototype.md). |

**Returns:** `true` if it has one.

### `GameApiDescriptor.TryGetNamedValue(string, long)`

```csharp
public bool TryGetNamedValue(string name, out long value)
```

The value of a name: a constant the compiler evaluated, or a name in one of the descriptor's name tables, such as
`SPECIES_PIKACHU` or `MOVEMENT_TYPE_FOLLOW_PLAYER`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name. |
| `value` | `long` | Set to its value, or 0. |

**Returns:** `true` if the descriptor has the name.

### `GameApiDescriptor.TryGetSection(string, JsonElement)`

```csharp
public bool TryGetSection(string name, out JsonElement section)
```

A section of the file by name, such as `flags`, `vars` or `ids`, for a game SDK to read itself.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The section's name. |
| `section` | `JsonElement` | Set to the section. |

**Returns:** `true` if the file has the section.

### `GameApiDescriptor.Parse(Stream)`

```csharp
public static GameApiDescriptor Parse(Stream stream)
```

Reads a descriptor file.

| Parameter | Type | Meaning |
|---|---|---|
| `stream` | `Stream` | The file. |

**Returns:** the descriptor.

**Warnings.** Throws `InvalidDataException` if it isn't a valid descriptor.

### `GameApiDescriptor.ReadIdentity(Stream)`

```csharp
public static ApiDescriptorIdentity ReadIdentity(Stream stream)
```

Reads only the identity at the start of a descriptor file, without reading the rest.

| Parameter | Type | Meaning |
|---|---|---|
| `stream` | `Stream` | The file. |

**Returns:** the identity. See [`ApiDescriptorIdentity`](ApiDescriptorIdentity.md).

**Warnings.** Throws `InvalidDataException` if the file has no identity it can read.

### `GameApiDescriptor.Identity`

```csharp
public ApiDescriptorIdentity Identity { get; }
```

Which build it describes. See [`ApiDescriptorIdentity`](ApiDescriptorIdentity.md).

Read-only.

### `GameApiDescriptor.Abi`

```csharp
public string Abi { get; }
```

The calling convention the build was compiled for: [`AbiApcsGnu`](#gameapidescriptorabiapcsgnu) or
[`AbiAapcs`](#gameapidescriptorabiaapcs).

Read-only.

### `GameApiDescriptor.Structs`

```csharp
public IReadOnlyDictionary<string, StructLayout> Structs { get; }
```

Every struct it measured, by C tag.

Read-only.

### `GameApiDescriptor.Constants`

```csharp
public IReadOnlyDictionary<string, long> Constants { get; }
```

Every constant the compiler evaluated, by name.

Read-only.

### `GameApiDescriptor.Tables`

```csharp
public IReadOnlyDictionary<string, TableLayout> Tables { get; }
```

What each table symbol holds, by symbol. The address isn't here.

Read-only.

### `GameApiDescriptor.Lists`

```csharp
public IReadOnlyDictionary<string, ListLayout> Lists { get; }
```

What pointer members point at, by `Struct.field`. See [`ListLayout`](ListLayout.md).

Read-only.

### `GameApiDescriptor.Functions`

```csharp
public IReadOnlyDictionary<string, FunctionPrototype> Functions { get; }
```

The prototype of every function the build defines, and of every declared one it links, by C name.

Read-only.

### `GameApiDescriptor.FunctionAliases`

```csharp
public IReadOnlyDictionary<string, FunctionAlias> FunctionAliases { get; }
```

The names measured from the build's source that stand for its generated functions, by alias. See
[`FunctionAlias`](FunctionAlias.md).

Read-only.

### `GameApiDescriptor.Durable`

```csharp
public IReadOnlyList<DurableRegionLayout> Durable { get; }
```

The regions a build with a native save boundary keeps, by section; empty for a build without one. Each names the struct
it holds, and every struct they reach is in [`Structs`](#gameapidescriptorstructs). See
[`DurableRegionLayout`](DurableRegionLayout.md).

Read-only.

### `GameApiDescriptor.NameOf(string, long)`

```csharp
public string? NameOf(string table, long value)
```

The name an ID has in one of the descriptor's name tables (`ids.<table>.names`, such as `species`), or null. Where
several names share the value, the first the table lists.

| Parameter | Type | Meaning |
|---|---|---|
| `table` | `string` | The name table, such as `species`. |
| `value` | `long` | The ID. |

**Returns:** the name, or null.
