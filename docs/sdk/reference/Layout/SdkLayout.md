# SdkLayout.cs

Source: `src/EmeraldExpansion.Sdk/Layout/SdkLayout.cs`. Namespace: `EmeraldExpansion.Sdk.Layout`.

How the SDK reads one Emerald Expansion build: its descriptor, its flag and var rules, and its names. Get it from
[`ExpansionGame.Layout`](../ExpansionGame.md#expansiongamelayout).

## `ClearedWhen`

```csharp
public enum ClearedWhen
```

When the game clears the IDs of a flag or var range.

| Value | Number | Meaning |
|---|---|---|
| `Never` | 0 | Only when the game itself sets them. |
| `MapLoad` | 1 | On every map load. |
| `Daily` | 2 | When the day changes. |
| `NewGame` | 3 | On a new game. |
| `Battle` | 4 | When a battle starts or ends. |
| `Always` | 5 | Always: the ID has no storage. |

## `FlagVarCount`

```csharp
public sealed record FlagVarCount
```

Where the game keeps how many IDs of a range it holds now: a `u32` member of a struct symbol. For the defeat flags of
added trainers, that's `gADMG_RegistryCounts.addedTrainers`.

### `FlagVarCount(string, string, string)`

```csharp
public FlagVarCount(string Symbol, string Struct, string Field)
```

Describes where the count is. The layout makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Symbol` | `string` | The symbol that holds the struct, such as `gADMG_RegistryCounts`. |
| `Struct` | `string` | The struct's C tag, such as `ADMG_RegistryCounts`. |
| `Field` | `string` | The member, such as `addedTrainers`. |

### `FlagVarCount.Symbol`

```csharp
public string Symbol { get; init; }
```

The symbol that holds the struct.

Set when the object is created (`init`), read-only after that.

### `FlagVarCount.Struct`

```csharp
public string Struct { get; init; }
```

The struct's C tag.

Set when the object is created (`init`), read-only after that.

### `FlagVarCount.Field`

```csharp
public string Field { get; init; }
```

The member that holds the count.

Set when the object is created (`init`), read-only after that.

## `FlagVarRegion`

```csharp
public sealed record FlagVarRegion
```

A range of flag or var IDs the game accepts, and how it keeps them.

### `FlagVarRegion(string, uint, uint, bool, ClearedWhen, string, FlagVarCount?)`

```csharp
public FlagVarRegion(string Kind, uint First, uint Last, bool IsSaved, ClearedWhen Cleared, string Note, FlagVarCount? Count = null)
```

Describes a range. The layout makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Kind` | `string` | The range's name in the layout. |
| `First` | `uint` | The first ID. |
| `Last` | `uint` | The last ID the game's accessors could take. |
| `IsSaved` | `bool` | Whether the IDs live in `SaveBlock1`. |
| `Cleared` | `ClearedWhen` | When the game clears them. |
| `Note` | `string` | Where the rule comes from. |
| `Count` | `FlagVarCount?` | Where the game's count of IDs in use is, or `null` when every ID of the range is accepted. |

### `FlagVarRegion.Kind`

```csharp
public string Kind { get; init; }
```

The range's name in the layout: `temp`, `persistent`, `daily`, `kantoNative`, `addedTrainerDefeats` and so on.
[`FlagVarKind`](../Flags/FlagsAndVars.md#flagvarkind) says what each means to a mod.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.First`

```csharp
public uint First { get; init; }
```

The range's first ID.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.Last`

```csharp
public uint Last { get; init; }
```

The last ID the game's accessors could take. In a range with a [`Count`](#flagvarregioncount), fewer of them may be in
use.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.IsSaved`

```csharp
public bool IsSaved { get; init; }
```

Whether the IDs live in `SaveBlock1`, which the save keeps.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.Cleared`

```csharp
public ClearedWhen Cleared { get; init; }
```

When the game clears the range.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.Note`

```csharp
public string Note { get; init; }
```

Where the range's rule comes from, as the layout records it.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.Count`

```csharp
public FlagVarCount? Count { get; init; }
```

`null` when the game accepts every ID of the range. Otherwise, the game accepts only the first *count* IDs from
`First`, where the count is a value the game sets when it starts. For the defeat flags of added trainers, that's one
per trainer that mods added. An ID past the count is refused.

Set when the object is created (`init`), read-only after that.

### `FlagVarRegion.Contains(uint)`

```csharp
public bool Contains(uint id)
```

Whether an ID is between `First` and `Last`. For a range with a count, this is its widest extent, so use
[`FlagVarStore.IsValid`](../Flags/FlagsAndVars.md#flagvarstoreisvaliduint) to know whether the game accepts it now.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** `true` if it's in the range.

## `FlagVarRules`

```csharp
public sealed class FlagVarRules
```

Which flag IDs, or which var IDs, the game accepts. An ID outside every region, or one the game refuses inside its
region, makes the game's accessor record a state rejection, which can abandon a battle start. Never pass one.
[`ExpansionFlags` and `ExpansionVars`](../Flags/FlagsAndVars.md#flagvarstore) check these rules for you.

### `FlagVarRules.Kind`

```csharp
public string Kind { get; }
```

`flag` or `var`.

Read-only.

### `FlagVarRules.Regions`

```csharp
public IReadOnlyList<FlagVarRegion> Regions { get; }
```

The ranges the game accepts, in the layout's order. They don't overlap; the layout is refused if they do.

Read-only.

### `FlagVarRules.Rejected`

```csharp
public IReadOnlyList<uint> Rejected { get; }
```

IDs inside a region that the game refuses all the same: ADMG's reserved mirror IDs.

Read-only.

### `FlagVarRules.Free`

```csharp
public IReadOnlyList<uint> Free { get; }
```

The saved IDs that no code, script or data of the build uses, in ascending order. Each is a saved ID that the game
never clears. A mod can [reserve](../Flags/FlagsAndVars.md#flagvarstorereserveuint) one of them.

Read-only.

### `FlagVarRules.FreeProvenance`

```csharp
public string FreeProvenance { get; }
```

How the free IDs were found, as the layout records it.

Read-only.

### `FlagVarRules.FreeCaution`

```csharp
public string FreeCaution { get; }
```

What to keep in mind before storing anything in a free ID, as the layout records it.

Read-only.

### `FlagVarRules.RegionOf(uint)`

```csharp
public FlagVarRegion? RegionOf(uint id)
```

The region of an ID the game accepts.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** the region, or `null` for an ID outside every region or in `Rejected`.

**Warnings.** For a region with a count, this doesn't read the running game's count, so an ID past it still returns
the region. [`FlagVarStore.IsValid`](../Flags/FlagsAndVars.md#flagvarstoreisvaliduint) does read it.

### `FlagVarRules.IsValid(uint)`

```csharp
public bool IsValid(uint id)
```

Whether an ID is in a range the game accepts.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** `true` if [`RegionOf`](#flagvarrulesregionofuint) finds a region. The same caveat about counted regions
applies.

## `SdkLayout`

```csharp
public sealed class SdkLayout
```

One Emerald Expansion build as the SDK reads it. That's the build's game API descriptor (struct offsets and bit
fields, constants, what each table symbol holds, function prototypes), plus the Emerald sections of it (the flag and
var rules and the name tables), plus the build's developer state layout. It holds no addresses: those come from the
game assembly the host loaded.

### `SdkLayout.Descriptor`

```csharp
public GameApiDescriptor Descriptor { get; }
```

The build's game API descriptor.

Read-only.

### `SdkLayout.Identity`

```csharp
public ApiDescriptorIdentity Identity { get; }
```

Which build this is, from the descriptor.

Read-only.

### `SdkLayout.Structs`

```csharp
public IReadOnlyDictionary<string, StructLayout> Structs { get; }
```

Every measured struct, by its C tag, such as `SpeciesInfo` or `ObjectEvent`.

Read-only.

### `SdkLayout.Constants`

```csharp
public IReadOnlyDictionary<string, long> Constants { get; }
```

Every constant the compiler evaluated, such as `NUM_SPECIES` or `PARTY_SIZE`.

Read-only.

### `SdkLayout.Tables`

```csharp
public IReadOnlyDictionary<string, TableLayout> Tables { get; }
```

What each table symbol holds: `gSpeciesInfo` is `SpeciesInfo[NUM_SPECIES + 1]`, for example. The address isn't here.

Read-only.

### `SdkLayout.Lists`

```csharp
public IReadOnlyDictionary<string, ListLayout> Lists { get; }
```

What pointer members point at, by `Struct.field`: `Trainer.party` is `partySize` `TrainerMon`s, for example.

Read-only.

### `SdkLayout.Flags`

```csharp
public FlagVarRules Flags { get; }
```

The flag rules: which IDs the game accepts, what each range is, and the IDs no game code uses.

Read-only.

### `SdkLayout.Vars`

```csharp
public FlagVarRules Vars { get; }
```

The var rules, in the same form as [`Flags`](#sdklayoutflags).

Read-only.

### `SdkLayout.Ids`

```csharp
public GameIds Ids { get; }
```

The build's names for species, moves, items, flags, maps and the rest, with their values. See
[`GameIds`](../Ids/GameIds.md#gameids).

Read-only.

### `SdkLayout.StateLayout`

```csharp
public StateLayout? StateLayout { get; }
```

The developer state layout of the same build, which `ADMG101.GameState`'s `PokemonRecord` and `GameStateView` read. It's
`null` when the SDK carries no state layout for the build. It's loaded the first time you ask.

Read-only.

### `SdkLayout.EmbeddedGameIds`

```csharp
public static IReadOnlyList<string> EmbeddedGameIds { get; }
```

The game IDs of the Emerald Expansion builds whose descriptors the platform carries.

Read-only.

### `SdkLayout.Struct(string)`

```csharp
public StructLayout Struct(string name)
```

A struct's layout.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The struct's C tag. |

**Returns:** the layout.

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such struct.

### `SdkLayout.Constant(string)`

```csharp
public long Constant(string name)
```

A constant's value.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The constant. |

**Returns:** its value.

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such constant.

### `SdkLayout.Table(string)`

```csharp
public TableLayout Table(string symbol)
```

What a table symbol holds.

| Parameter | Type | Meaning |
|---|---|---|
| `symbol` | `string` | The table's symbol. |

**Returns:** the table's layout.

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such table.

### `SdkLayout.Access(string, string)`

```csharp
public FieldAccess Access(string structName, string fieldName)
```

A ready-made reader for one member of a struct, with its offset, size and bit field worked out.

| Parameter | Type | Meaning |
|---|---|---|
| `structName` | `string` | The struct's C tag. |
| `fieldName` | `string` | The member. |

**Returns:** the reader.

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such struct or member.

### `SdkLayout.LoadEmbedded(string)`

```csharp
public static SdkLayout LoadEmbedded(string gameId)
```

The layout of a build whose descriptor the platform carries.

| Parameter | Type | Meaning |
|---|---|---|
| `gameId` | `string` | One of [`EmbeddedGameIds`](#sdklayoutembeddedgameids). |

**Returns:** the layout.

**Warnings.** Throws `KeyNotFoundException` if no descriptor is carried for `gameId`, and `InvalidDataException` as
[`From`](#sdklayoutfromgameapidescriptor) does.

### `SdkLayout.Parse(Stream)`

```csharp
public static SdkLayout Parse(Stream stream)
```

Reads a descriptor file as an Emerald Expansion layout.

| Parameter | Type | Meaning |
|---|---|---|
| `stream` | `Stream` | The descriptor's JSON. |

**Returns:** the layout.

**Warnings.** Throws `ArgumentNullException` if `stream` is null, and `InvalidDataException` if it isn't a valid
descriptor with the Emerald sections.

### `SdkLayout.From(GameApiDescriptor)`

```csharp
public static SdkLayout From(GameApiDescriptor descriptor)
```

The Emerald Expansion layout over a descriptor you already have.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The descriptor. |

**Returns:** the layout.

**Warnings.** Throws `InvalidDataException` if the descriptor lacks the Emerald sections (`flags`, `vars`, `ids`), if
they're malformed, or if a required name table such as `species` or `maps` is missing or empty. A name table with a
repeated name, or the same table given twice, throws `ArgumentException` instead, unwrapped. Throws
`ArgumentNullException` if `descriptor` is null.
