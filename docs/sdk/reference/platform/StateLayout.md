# StateLayout

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

The save-facing layout of one prepared build: offsets, sizes, bit fields and names. Get it from `game.Layout.StateLayout`.

## `StateLayout`

```csharp
public sealed class StateLayout
```

The state layout of one prepared build: struct offsets, sizes, bit fields and constant names, generated from the
build's own compiler and headers by the state layout tool. Nothing in it is written by hand or copied from header
comments. When it's read, it's checked against the save format, so a layout that doesn't match, or is cut short, is
refused rather than used.

Values are looked up by the tool's probe names, such as `sb1_flags`.

**Example:**

```csharp
var layout = game.Layout.StateLayout!;
int flagsOffset = layout["sb1_flags"];
string flag = layout.Flags.Describe(0x861);
```

### `StateLayout.Format`

```csharp
public const string Format = "admg101-state-layout"
```

The `format` a state layout file names.

Read-only.

### `StateLayout.FormatVersion`

```csharp
public const int FormatVersion = 1
```

The `formatVersion` this platform reads.

Read-only.

### `StateLayout.ExpansionData`

```csharp
public const string ExpansionData = "expansion"
```

The [`DataModel`](#statelayoutdatamodel) of the Expansion's ROM data: `gSpeciesInfo` with names and learnsets,
`gMovesInfo`, `gItemsInfo` and `gNaturesInfo`.

Read-only.

### `StateLayout.PretData`

```csharp
public const string PretData = "pret"
```

The [`DataModel`](#statelayoutdatamodel) of pret's vanilla ROM data: `gSpeciesNames`, packed `gLevelUpLearnsets`,
`gBattleMoves`, `gItems` and `gNatureStatTable`.

Read-only.

### `StateLayout.Has(string)`

```csharp
public bool Has(string name)
```

Whether the build has a probed value. Some members exist in one build only, such as the Expansion's Tera type.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The probe's name. |

**Returns:** `true` if it has the value.

### `StateLayout.HasBits(string)`

```csharp
public bool HasBits(string name)
```

Whether the build has a probed bit field.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The probe's name. |

**Returns:** `true` if it has the bit field.

### `StateLayout.Unsigned(string)`

```csharp
public uint Unsigned(string name)
```

A probed value as the compiler gave it, all 32 bits, for constants such as `LEVEL_UP_MOVE_END` that need them.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The probe's name. |

**Returns:** the value.

**Warnings.** Throws `InvalidDataException` if the layout has no such value.

### `StateLayout.RomSymbol(string)`

```csharp
public uint RomSymbol(string name)
```

The ROM address of a data table, from the build's ELF, such as `gSpeciesInfo`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The table's symbol. |

**Returns:** the address.

**Warnings.** Throws `InvalidDataException` if the layout has no ROM address for it.

### `StateLayout.Bits(string)`

```csharp
public BitField Bits(string name)
```

A probed bit field.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The probe's name. |

**Returns:** where the bit field is. See [`BitField`](BitField.md).

**Warnings.** Throws `InvalidDataException` if the layout has no such bit field.

### `StateLayout.PathFor(string, string)`

```csharp
public static string PathFor(string profileDirectory, string gameId)
```

Where a build's layout file is: `state-layouts/game-id.json` next to the target profiles.

| Parameter | Type | Meaning |
|---|---|---|
| `profileDirectory` | `string` | The target profiles' folder. |
| `gameId` | `string` | The build's game ID. |

**Returns:** the path.

### `StateLayout.Load(string)`

```csharp
public static StateLayout Load(string path)
```

Reads a layout file.

| Parameter | Type | Meaning |
|---|---|---|
| `path` | `string` | The file's path. |

**Returns:** the layout.

**Warnings.** The same as [`Parse`](#statelayoutparsestream), and the file errors of opening it.

### `StateLayout.Parse(Stream)`

```csharp
public static StateLayout Parse(Stream stream)
```

Reads a layout, and checks it against the save format.

| Parameter | Type | Meaning |
|---|---|---|
| `stream` | `Stream` | The layout file. |

**Returns:** the layout.

**Warnings.** Throws `InvalidDataException` if it isn't a supported state layout, names an unknown data model, or fails
the check against the save format. A file that isn't JSON, or lacks a section, throws as `JsonDocument` reading does.

### `StateLayout.GameId`

```csharp
public string GameId { get; }
```

The build's game ID.

Read-only.

### `StateLayout.RomSha1`

```csharp
public string RomSha1 { get; }
```

The SHA-1 of the build's ROM.

Read-only.

### `StateLayout.ElfSha256`

```csharp
public string? ElfSha256 { get; }
```

The SHA-256 of the build's ELF, or `null` if the layout doesn't give it.

Read-only.

### `StateLayout.Flags`

```csharp
public NameTable Flags { get; }
```

The build's flag names. See [`NameTable`](NameTable.md).

Read-only.

### `StateLayout.Vars`

```csharp
public NameTable Vars { get; }
```

The build's var names.

Read-only.

### `StateLayout.Maps`

```csharp
public NameTable Maps { get; }
```

The build's map names.

Read-only.

### `StateLayout.Items`

```csharp
public NameTable Items { get; }
```

The build's item names.

Read-only.

### `StateLayout.Species`

```csharp
public NameTable Species { get; }
```

The build's species names.

Read-only.

### `StateLayout.Moves`

```csharp
public NameTable Moves { get; }
```

The build's move names.

Read-only.

### `StateLayout.Text`

```csharp
public GameText Text { get; }
```

The build's text encoding, from its charmap. See [`GameText`](GameText.md).

Read-only.

### `StateLayout.DataModel`

```csharp
public string DataModel { get; }
```

Which ROM data model the build has: [`ExpansionData`](#statelayoutexpansiondata) or [`PretData`](#statelayoutpretdata).

Read-only.

**Default:** `ExpansionData`, for a layout that doesn't name one.

### `StateLayout.IsPretData`

```csharp
public bool IsPretData { get; }
```

Whether the build has pret's vanilla ROM data model.

Read-only.

### `StateLayout.Bridge`

```csharp
public BridgeSymbols? Bridge { get; }
```

Where a host's live bridge finds the build's globals and functions, for a build whose names differ from the Expansion's,
such as retail Emerald; `null` for the Expansion's names. See [`BridgeSymbols`](BridgeSymbols.md).

Read-only.

### `StateLayout[string]`

```csharp
public int this[string name] { get; }
```

A probed value: an offset, a size or a constant, by the probe's name.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The probe's name, such as `sb1_flags`. |

Read-only.

**Warnings.** Throws `InvalidDataException` if the layout has no such value, and `OverflowException` for a value too big
for an `int`: read it with [`Unsigned`](#statelayoutunsignedstring).

### `StateLayout.IsNativeSave`

```csharp
public bool IsNativeSave { get; }
```

Whether the build saves through its native save boundary, as a build that can add content does, rather than to flash
sectors. Its stored Pokémon are unencrypted, with their parts in a fixed order, and its vars are 32 bits.

Read-only.

### `StateLayout.VarSize`

```csharp
public int VarSize { get; }
```

The size of one saved var, in bytes: 4 in a native-save build, 2 otherwise.

Read-only.
