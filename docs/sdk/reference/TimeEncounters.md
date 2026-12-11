# TimeEncounters.cs

Source: `src/EmeraldExpansion.Sdk/TimeEncounters.cs`. Namespace: `EmeraldExpansion.Sdk`.

Wild encounter tables for each map, time of day and kind of encounter, and what the game picks from them at the game
clock's time. Get them from [`ExpansionGame.TimeEncounters`](#expansiongametimeencounters).

## `EffectiveEncounters`

```csharp
public sealed record EffectiveEncounters
```

The table the game uses for a map and kind of encounter now, as [`GameTimeEncounters.Effective`](#gametimeencounterseffectiveguestcontext-mapid-wildarea)
and [`Current`](#gametimeencounterscurrentguestcontext-wildarea) return it.

### `EffectiveEncounters(MapId, WildArea, EncounterPeriod, WildEncounterArea?)`

```csharp
public EffectiveEncounters(MapId Map, WildArea Area, EncounterPeriod Period, WildEncounterArea? Table)
```

Describes a choice. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Map` | `MapId` | The map. |
| `Area` | `WildArea` | The kind of encounter. |
| `Period` | `EncounterPeriod` | The time of day whose table the game uses. |
| `Table` | `WildEncounterArea?` | The table. |

### `EffectiveEncounters.Map`

```csharp
public MapId Map { get; init; }
```

The map. See [`MapId`](Ids/GameIds.md#mapid).

Set when the object is created (`init`), read-only after that.

### `EffectiveEncounters.Area`

```csharp
public WildArea Area { get; init; }
```

The kind of encounter. See [`WildArea`](Data/WildEncounters.md#wildarea).

Set when the object is created (`init`), read-only after that.

### `EffectiveEncounters.Period`

```csharp
public EncounterPeriod Period { get; init; }
```

The time of day whose table the game uses now. It isn't always the clock's: see
[`GameTimeEncounters`](#gametimeencounters).

Set when the object is created (`init`), read-only after that.

### `EffectiveEncounters.Table`

```csharp
public WildEncounterArea? Table { get; init; }
```

The table, read from the game's memory, or `null` when the map has no encounters of this kind then. See
[`WildEncounterArea`](Data/WildEncounters.md#wildencounterarea).

Set when the object is created (`init`), read-only after that.

## `EncounterPeriod`

```csharp
public enum EncounterPeriod
```

A time of day with its own encounter tables. The SDK's numbers aren't the game's: the SDK maps each one to the build's
`TIME_*` constant.

| Value | Number | Meaning |
|---|---|---|
| `Morning` | 0 | The morning tables (`TIME_MORNING`). |
| `Day` | 1 | The day tables (`TIME_DAY`). |
| `Evening` | 2 | The evening tables (`TIME_EVENING`). |
| `Night` | 3 | The night tables (`TIME_NIGHT`). |

## `EncounterRod`

```csharp
public enum EncounterRod
```

A fishing rod, which picks the fishing table's slots the game draws from. The SDK maps each one to the build's rod
constant.

| Value | Number | Meaning |
|---|---|---|
| `Old` | 0 | The Old Rod (`OLD_ROD`). |
| `Good` | 1 | The Good Rod (`GOOD_ROD`). |
| `Super` | 2 | The Super Rod (`SUPER_ROD`). |

## `EncounterSlot`

```csharp
public sealed record EncounterSlot
```

One slot of an encounter table: a species and its level range.

### `EncounterSlot(ContentRef, byte, byte)`

```csharp
public EncounterSlot(ContentRef Species, byte MinLevel, byte MaxLevel)
```

Describes a slot.

| Parameter | Type | Meaning |
|---|---|---|
| `Species` | `ContentRef` | The species. |
| `MinLevel` | `byte` | Its lowest level. |
| `MaxLevel` | `byte` | Its highest level. |

### `EncounterSlot.Species`

```csharp
public ContentRef Species { get; init; }
```

The species: one of the build's by name, such as `SPECIES_ZIGZAGOON`, or by number, or an added species by key. Added
species are looked up when content is composed.

Set when the object is created (`init`), read-only after that.

### `EncounterSlot.MinLevel`

```csharp
public byte MinLevel { get; init; }
```

The lowest level, at least 1.

Set when the object is created (`init`), read-only after that.

### `EncounterSlot.MaxLevel`

```csharp
public byte MaxLevel { get; init; }
```

The highest level: at least [`MinLevel`](#encounterslotminlevel), and at most the build's `MAX_LEVEL`.

Set when the object is created (`init`), read-only after that.

## `EncounterTableDefinition`

```csharp
public sealed record EncounterTableDefinition
```

One encounter table: its rate and its slots.

### `EncounterTableDefinition(byte, IReadOnlyList<EncounterSlot>)`

```csharp
public EncounterTableDefinition(byte EncounterRate, IReadOnlyList<EncounterSlot> Slots)
```

Describes a table.

| Parameter | Type | Meaning |
|---|---|---|
| `EncounterRate` | `byte` | The table's encounter rate. |
| `Slots` | `IReadOnlyList<EncounterSlot>` | Its slots. |

### `EncounterTableDefinition.EncounterRate`

```csharp
public byte EncounterRate { get; init; }
```

How often encounters happen, as the game's tables give it. For the hidden table it says instead where DexNav looks for
the hidden Pokémon: 0 on land, 1 on water.

Set when the object is created (`init`), read-only after that.

### `EncounterTableDefinition.Slots`

```csharp
public IReadOnlyList<EncounterSlot> Slots { get; init; }
```

The slots, exactly as many as the kind of encounter has: see
[`SlotCount`](#gametimeencountersslotcountwildarea). Their order sets their chances, as in the game's own tables.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.TimeEncounters`

```csharp
public GameTimeEncounters TimeEncounters { get; }
```

Encounter tables by time of day. See [`GameTimeEncounters`](#gametimeencounters).

Read-only.

**Warnings.** Getting it checks [`GameTimeEncounters.Requirements`](#gametimeencountersrequirements), until a check
passes, and throws `InvalidOperationException` naming whatever the build lacks.

## `GameTimeEncounters`

```csharp
public sealed class GameTimeEncounters
```

Encounter tables by time of day, and what the game picks from them.

Each wild header of the game has a table for each time of day and each kind of encounter. Where the game takes its
time of day from:

- With `OW_TIME_OF_DAY_ENCOUNTERS` off, which is its default, it always uses the morning tables. See
  [GameConfig](GameConfig.md).
- In the Battle Pike and the Battle Pyramid, it uses the fallback time. See
  [`Fallback`](#gametimeencountersfallbackguestcontext).
- Otherwise it uses the clock's time of day. If the map has no table for that time and kind, it uses the fallback time
  instead, unless `OW_TIME_OF_DAY_DISABLE_FALLBACK` is on.

[`Define`](#gametimeencountersdefinecontentref-encounterperiod-wildarea-encountertabledefinition) changes the
tables while mods load. The SDK writes a new copy of the game's wild header table when content is composed, with every
mod's tables in it.

The queries need the current context on the game thread: a hook, an event, or field boundary work. They throw
`ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread or with a context
that isn't the current one.

**Example:**

```csharp
// While the mod loads: night-time Route 101 grass holds only Hoothoot
var slots = Enumerable.Repeat(new EncounterSlot("SPECIES_HOOTHOOT", 3, 5), game.TimeEncounters.SlotCount(WildArea.Land));
game.TimeEncounters.Define("MAP_ROUTE101", EncounterPeriod.Night, WildArea.Land,
    new EncounterTableDefinition(20, [.. slots]));
```

### `GameTimeEncounters.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the queries need from the build: `ADMG_GetWildEncounterHeaderCount`, `ADMG_FindWildEncounterHeader`,
`GetCurrentMapWildMonHeaderId`, `ADMG_GetEffectiveEncounterTime`, `ADMG_GetEffectiveEncounterInfo`,
`ADMG_GetWildEncounterSlotCount`, `ADMG_GetTimeEncounterFallback` and `ADMG_GenerateEffectiveEncounter`; the symbol
`gWildMonHeaders`; the fields of `WildPokemonHeader`, `WildPokemonInfo`, `WildPokemon` and `WildEncounterTypes`; and the
constants for the times of day, the kinds of encounter and their slot counts, the rods, `HEADER_NONE` and `MAX_LEVEL`. They're checked when you get
[`ExpansionGame.TimeEncounters`](#expansiongametimeencounters).

Read-only.

### `GameTimeEncounters.ContentRequirements`

```csharp
public static Requirements ContentRequirements { get; }
```

What defining tables also needs: the symbol `gADMG_RegistryCounts`, its `species` field, and the constant
`MAP_UNDEFINED`. They're checked by each call to
[`Define`](#gametimeencountersdefinecontentref-encounterperiod-wildarea-encountertabledefinition).

Read-only.

### `GameTimeEncounters.Generate(GuestContext, WildArea, EncounterRod)`

```csharp
public uint Generate(GuestContext context, WildArea area, EncounterRod rod = Old)
```

Makes the wild Pokémon the game would meet on the current map now, without starting a battle. The game's own slot and
level choice runs for the table it would use, with the random number generator. The Pokémon is written to the first
slot of the opponent's party, after both opponent parties are cleared.

Fishing goes through the game's fishing generator, so it also updates the chain-fishing streak.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `area` | `WildArea` | The kind of encounter: land, water, Rock Smash or fishing. |
| `rod` | `EncounterRod` | For fishing, the rod. |

**Returns:** the species made, or 0 when the map has no table for it now or the game refused.

**Default:** `rod` is `Old`.

**Warnings.** Throws `NotSupportedException` for hidden encounters, which DexNav's search makes. Throws
`InvalidOperationException` if the field isn't idle. Throws `ArgumentOutOfRangeException` for a rod that isn't an
`EncounterRod` value.

### `GameTimeEncounters.SlotCount(WildArea)`

```csharp
public int SlotCount(WildArea area)
```

How many slots a kind of encounter's table has in this build.

| Parameter | Type | Meaning |
|---|---|---|
| `area` | `WildArea` | The kind of encounter. |

**Returns:** the slot count.

**Warnings.** Throws `ArgumentOutOfRangeException` for an area that isn't a `WildArea` value.

### `GameTimeEncounters.Define(ContentRef, EncounterPeriod, WildArea, EncounterTableDefinition?)`

```csharp
public void Define(ContentRef map, EncounterPeriod period, WildArea area, EncounterTableDefinition? table)
```

Sets one table: one map, one time of day, one kind of encounter. Define it while mods load. The tables you don't
define keep the game's data.

- A map the game has gets its header changed in place. A map that has no header, such as an added one, gets a new
  header, whose other tables are empty.
- `null` takes the table away, so the map has no encounters of that kind at that time.
- When more than one mod defines the same table, the mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins.
  See [`Conflicts`](#gametimeencountersconflicts).

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `ContentRef` | The map: one of the build's by name, such as `MAP_ROUTE101`, or by number, or an added map by key. |
| `period` | `EncounterPeriod` | The time of day. |
| `area` | `WildArea` | The kind of encounter. |
| `table` | `EncounterTableDefinition?` | The table, or `null` for none. |

**Warnings.**

- Throws `InvalidOperationException` once mods have finished loading, or if the build lacks
  [`ContentRequirements`](#gametimeencounterscontentrequirements). Throws `NotSupportedException` if the build can't
  move `gWildMonHeaders`.
- Throws `ArgumentOutOfRangeException` for a period or area outside their enums, and `ArgumentNullException` for a
  table whose slots are null.
- Throws `ArgumentException` for the wrong number of slots, a hidden table whose rate isn't 0 or 1, or a level range
  that's empty or past `MAX_LEVEL`.
- A map name the build doesn't have throws `InvalidDataException`.
- When content is composed, a species name the build doesn't have, an added map or species that content doesn't add,
  or a species outside the composed species table throws.
- The game has several headers for Altering Cave, one for each of its encounter sets. A table for a map with several
  headers goes into every one of them, so it applies whichever encounter set the game picks.

### `GameTimeEncounters.Effective(GuestContext, MapId, WildArea)`

```csharp
public EffectiveEncounters? Effective(GuestContext context, MapId map, WildArea area)
```

The table the game would use on a map now, at the game clock's time. It changes nothing.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `map` | `MapId` | The map. For a map with several headers, its first. |
| `area` | `WildArea` | The kind of encounter. |

**Returns:** the choice, or `null` if the map has no wild header. See [`EffectiveEncounters`](#effectiveencounters).

### `GameTimeEncounters.Current(GuestContext, WildArea)`

```csharp
public EffectiveEncounters? Current(GuestContext context, WildArea area)
```

The table the game would use on the current map now. For Altering Cave, it's the header of the encounter set
`VAR_ALTERING_CAVE_WILD_SET` chooses, as the game picks it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `area` | `WildArea` | The kind of encounter. |

**Returns:** the choice, or `null` if the map has no wild header.

### `GameTimeEncounters.Fallback(GuestContext)`

```csharp
public EncounterPeriod Fallback(GuestContext context)
```

The fallback time of day the game uses when a map has no table for the clock's time, as `OW_TIME_OF_DAY_FALLBACK`
chooses it. It's the setting whether or not time encounters are on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the fallback time of day.

### `GameTimeEncounters.HeaderCount(GuestContext)`

```csharp
public uint HeaderCount(GuestContext context)
```

How many wild headers the game has, after content is composed.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the header count.

### `GameTimeEncounters.Conflicts`

```csharp
public static IReadOnlyList<ModKeyConflict> Conflicts { get; }
```

The tables that more than one mod defines, from every mod, as the mod providers report them.

Read-only.
