# WildEncounters.cs

Source: `src/EmeraldExpansion.Sdk/Data/WildEncounters.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

The build's wild Pokémon, `game.WildEncounters`: for each map, what can be met there, in which area and at what time
of day.

## `WildArea`

```csharp
public enum WildArea
```

Where on a map a wild Pokémon is met.

| Value | Number | Meaning |
|---|---|---|
| `Land` | 0 | Grass and caves (`landMonsInfo`, `NUM_LAND_MONS_ENCOUNTER_SLOTS` slots). |
| `Water` | 1 | Surfing (`waterMonsInfo`). |
| `RockSmash` | 2 | Rock Smash (`rockSmashMonsInfo`). |
| `Fishing` | 3 | Fishing with any rod (`fishingMonsInfo`). The game gives each rod its own range of slots. |
| `Hidden` | 4 | Hidden Pokémon (`hiddenMonsInfo`). |

## `WildEncounterArea`

```csharp
public sealed class WildEncounterArea
```

The encounters of one area, a `struct WildPokemonInfo`: how often they happen, and what each slot holds.

### `WildEncounterArea.Area`

```csharp
public WildArea Area { get; }
```

Which area this is.

Read-only.

### `WildEncounterArea.Address`

```csharp
public uint Address { get; }
```

Where the `struct WildPokemonInfo` is.

Read-only.

### `WildEncounterArea.View`

```csharp
public WildPokemonInfoView View { get; }
```

Every member of `struct WildPokemonInfo`, as [`WildPokemonInfoView`](WildPokemonInfoView.md#wildpokemoninfoview).

Read-only.

### `WildEncounterArea.EncounterRate`

```csharp
public int EncounterRate { get; }
```

The area's encounter rate. The higher it is, the more often encounters happen.

Read-only.

### `WildEncounterArea.Slots`

```csharp
public IReadOnlyList<WildSlot> Slots { get; }
```

The area's slots, in the game's order, which matters because the game's encounter odds go by slot. There are as many
as the build's `NUM_*_ENCOUNTER_SLOTS` constant for the area says. It's empty when the area lists no Pokémon.

Read-only.

### `WildEncounterArea.ToString()`

```csharp
public override string ToString()
```

The area, for logs.

**Returns:** `<area> encounters at <address>`.

## `WildEncounterHeader`

```csharp
public readonly struct WildEncounterHeader : IEquatable<WildEncounterHeader>
```

The wild Pokémon of one map, a `struct WildPokemonHeader`: an encounter set for each time of day, read from the
cartridge in place. Two headers are equal when they're at the same address.

### `WildEncounterHeader.Index`

```csharp
public int Index { get; }
```

The header's index in `gWildMonHeaders`, which is what the game's `GetCurrentMapWildMonHeaderId` returns.

Read-only.

### `WildEncounterHeader.Address`

```csharp
public uint Address { get; }
```

Where the header is.

Read-only.

### `WildEncounterHeader.View`

```csharp
public WildPokemonHeaderView View { get; }
```

Every member of `struct WildPokemonHeader`, as [`WildPokemonHeaderView`](WildPokemonHeaderView.md#wildpokemonheaderview).

Read-only.

### `WildEncounterHeader.Map`

```csharp
public MapId Map { get; }
```

The map the header is for.

Read-only.

### `WildEncounterHeader.MapName`

```csharp
public string? MapName { get; }
```

The build's name for the map, such as `MAP_ROUTE101`, or `null` if the source names none.

Read-only.

### `WildEncounterHeader.TimesOfDay`

```csharp
public int TimesOfDay { get; }
```

How many encounter sets the header has, one per time of day (`TIMES_OF_DAY_COUNT`).

Read-only.

### `WildEncounterHeader.Default`

```csharp
public WildEncounterSet Default { get; }
```

The encounter set for time of day 0, `TIME_OF_DAY_DEFAULT`. While `OW_TIME_OF_DAY_ENCOUNTERS` is off, it's the only
set the game reads.

Read-only.

### `WildEncounterHeader.Encounters(int)`

```csharp
public WildEncounterSet Encounters(int timeOfDay)
```

The encounter set for a time of day.

| Parameter | Type | Meaning |
|---|---|---|
| `timeOfDay` | `int` | An `enum TimeOfDay` value, from 0. |

**Returns:** the encounter set.

**Warnings.** Throws `ArgumentOutOfRangeException` if there's no such time of day.

### `WildEncounterHeader.operator ==(WildEncounterHeader, WildEncounterHeader)`

```csharp
public static bool operator ==(WildEncounterHeader left, WildEncounterHeader right)
```

Whether two headers are the same header.

| Parameter | Type | Meaning |
|---|---|---|
| `left` | `WildEncounterHeader` | One header. |
| `right` | `WildEncounterHeader` | The other. |

**Returns:** `true` if they're at the same address.

### `WildEncounterHeader.operator !=(WildEncounterHeader, WildEncounterHeader)`

```csharp
public static bool operator !=(WildEncounterHeader left, WildEncounterHeader right)
```

Whether two headers are different headers.

| Parameter | Type | Meaning |
|---|---|---|
| `left` | `WildEncounterHeader` | One header. |
| `right` | `WildEncounterHeader` | The other. |

**Returns:** `true` if they're at different addresses.

### `WildEncounterHeader.Equals(WildEncounterHeader)`

```csharp
public bool Equals(WildEncounterHeader other)
```

Whether another header is the same header.

| Parameter | Type | Meaning |
|---|---|---|
| `other` | `WildEncounterHeader` | The other header. |

**Returns:** `true` if it's at the same address.

### `WildEncounterHeader.Equals(object?)`

```csharp
public override bool Equals(object? obj)
```

Whether an object is the same header.

| Parameter | Type | Meaning |
|---|---|---|
| `obj` | `object?` | The object. |

**Returns:** `true` if it's a `WildEncounterHeader` at the same address.

### `WildEncounterHeader.GetHashCode()`

```csharp
public override int GetHashCode()
```

A hash code, from the header's address.

**Returns:** the hash code.

### `WildEncounterHeader.ToString()`

```csharp
public override string ToString()
```

The header, for logs.

**Returns:** `wild Pokémon of <map> at <address>`, with the map's name or its group and number.

**Warnings.** Throws `InvalidOperationException` for a header whose map was added at run time and has no name, since
an added map has no group.

## `WildEncounterSet`

```csharp
public readonly struct WildEncounterSet
```

The encounters of one map at one time of day, a `struct WildEncounterTypes`. An area the map doesn't have is `null`.

### `WildEncounterSet.Address`

```csharp
public uint Address { get; }
```

Where the set is.

Read-only.

### `WildEncounterSet.View`

```csharp
public WildEncounterTypesView View { get; }
```

Every member of `struct WildEncounterTypes`, as [`WildEncounterTypesView`](WildEncounterTypesView.md#wildencountertypesview).

Read-only.

### `WildEncounterSet.Land`

```csharp
public WildEncounterArea? Land { get; }
```

Grass and caves, or `null`.

Read-only.

### `WildEncounterSet.Water`

```csharp
public WildEncounterArea? Water { get; }
```

Surfing, or `null`.

Read-only.

### `WildEncounterSet.RockSmash`

```csharp
public WildEncounterArea? RockSmash { get; }
```

Rock Smash, or `null`.

Read-only.

### `WildEncounterSet.Fishing`

```csharp
public WildEncounterArea? Fishing { get; }
```

Fishing, or `null`.

Read-only.

### `WildEncounterSet.Hidden`

```csharp
public WildEncounterArea? Hidden { get; }
```

Hidden Pokémon, or `null`.

Read-only.

### `WildEncounterSet.Area(WildArea)`

```csharp
public WildEncounterArea? Area(WildArea area)
```

One area of the set.

| Parameter | Type | Meaning |
|---|---|---|
| `area` | `WildArea` | Which area. |

**Returns:** the area, or `null` when the map has none there.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value outside [`WildArea`](#wildarea).

## `WildEncounterTable`

```csharp
public sealed class WildEncounterTable : IReadOnlyList<WildEncounterHeader>
```

The build's wild Pokémon, `gWildMonHeaders`: one header per map that has wild encounters, in the game's order.

The table ends at the marker row the layout names. On build 46, that's the row whose `mapId` is `MAP_UNDEFINED`.
Headers read the cartridge in place. The Battle Pike and Battle Pyramid tables aren't here.

**Warnings.** Every member that walks the table (the indexer, `Find` and enumeration) reads
[`Count`](#wildencountertablecount) first, so each can throw its `InvalidDataException` too.

**Example:**

```csharp
if (game.WildEncounters.Find(game.Ids.Maps["MAP_ROUTE101"]) is { } route101 && route101.Default.Land is { } grass)
{
    foreach (var slot in grass.Slots)
    {
        mod.Log.Info($"{game.Species[slot.Species].Name} Lv{slot.MinLevel}-{slot.MaxLevel}");
    }
}
```

### `WildEncounterTable.Address`

```csharp
public uint Address { get; }
```

Where the table starts in the running build. If content composition moved it, this follows it.

Read-only.

### `WildEncounterTable.Count`

```csharp
public int Count { get; }
```

How many headers come before the end marker in the current table. It's counted again if content composition moves
the table.

Read-only.

**Warnings.** Throws `InvalidDataException` if the table has no end row within `MAP_GROUPS_COUNT * 256` rows, or within
its native memory block when it has been moved.

### `WildEncounterTable[int]`

```csharp
public WildEncounterHeader this[int index] { get; }
```

The header at an index, in the game's order.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The index, from 0 to `Count - 1`. |

Read-only.

**Warnings.** Throws `ArgumentOutOfRangeException` if the table has no header `index`.

### `WildEncounterTable.Find(MapId)`

```csharp
public WildEncounterHeader? Find(MapId map)
```

The first header for a map, as the game finds it.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. |

**Returns:** the header, or `null` when the map has no wild Pokémon.

**Warnings.** The Altering Cave has several headers in a row, and the game picks among them with
`VAR_ALTERING_CAVE_WILD_SET`. This returns the first.

### `WildEncounterTable.GetEnumerator()`

```csharp
public IEnumerator<WildEncounterHeader> GetEnumerator()
```

Goes through every header, in the game's order.

**Returns:** the enumerator.

## `WildSlot`

```csharp
public readonly record struct WildSlot
```

One wild Pokémon slot, a `struct WildPokemon`.

### `WildSlot(int, int, int, int)`

```csharp
public WildSlot(int Index, int Species, int MinLevel, int MaxLevel)
```

Describes a slot. The SDK makes these from the game's data. A mod can make one too, but it's only a value: it
changes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Index` | `int` | The slot's place in its area. |
| `Species` | `int` | The species. |
| `MinLevel` | `int` | The lowest level. |
| `MaxLevel` | `int` | The highest level. |

### `WildSlot.Index`

```csharp
public int Index { get; init; }
```

The slot's place in its area.

Set when the object is created (`init`), read-only after that.

### `WildSlot.Species`

```csharp
public int Species { get; init; }
```

The species, a `SPECIES_` ID.

Set when the object is created (`init`), read-only after that.

### `WildSlot.MinLevel`

```csharp
public int MinLevel { get; init; }
```

The lowest level the Pokémon is met at.

Set when the object is created (`init`), read-only after that.

### `WildSlot.MaxLevel`

```csharp
public int MaxLevel { get; init; }
```

The highest level the Pokémon is met at.

Set when the object is created (`init`), read-only after that.
