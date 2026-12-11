# ManualEncounterTemplates.cs

Source: `src/EmeraldExpansion.Sdk/ManualEncounterTemplates.cs`. Namespace: `EmeraldExpansion.Sdk`.

Declaring manual overworld encounters: wild Pokémon placed on a map as objects, which start a wild battle when the
player meets them. Spawning them is on [ManualOverworldEncounters.md](ManualOverworldEncounters.md#gameoverworldencountersspawnmanualguestcontext-manualencounterspawnrequest).

## `GameOverworldEncounters`

```csharp
public sealed class GameOverworldEncounters
```

Expansion's overworld wild encounters: wild Pokémon that walk around the map as objects. There are two kinds.
**Generated** encounters are the ones the game spawns by itself, while its automatic generation is switched on.
**Manual** encounters are objects a map declares, so they appear where the map places them, and can be spawned on
request.

Its members are spread over three pages:

- this page: declaring manual encounters;
- [ManualOverworldEncounters.md](ManualOverworldEncounters.md#gameoverworldencountersspawnmanualguestcontext-manualencounterspawnrequest):
  spawning and removing them now;
- [OverworldEncounters.md](OverworldEncounters.md#expansiongameoverworldencounters): availability, counts, and the
  automatic generation.

### `GameOverworldEncounters.ManualTemplateRequirements`

```csharp
public static Requirements ManualTemplateRequirements { get; }
```

What declaring manual encounters needs from the build: the hook `ADMG_ComposeMapObjectHeader`, the map header, map
events and object template members it writes, and the constants it checks values against, such as
`OBJECT_EVENT_TEMPLATES_COUNT`, `OBJ_EVENT_MON` and `TRAINER_TYPE_OW_WILD_ENCOUNTER`. They're checked by the first
[`DeclareManual`](#gameoverworldencountersdeclaremanualmapid-manualencountertemplate).

Read-only.

### `GameOverworldEncounters.DeclareManual(MapId, ManualEncounterTemplate)`

```csharp
public void DeclareManual(MapId map, ManualEncounterTemplate template)
```

Adds a manual encounter to a map's objects. Call it while your mod loads. It doesn't spawn anything now.

The SDK wraps the game's `ADMG_ComposeMapObjectHeader`, which `GetMapHeader` calls each time it looks a map up. For a
map with declarations, it returns a copy of the header whose object list is the map's own objects followed by your
mod's templates. The game then loads the encounter like any other map object, and keeps its local ID, script and
hiding flag. Several mods can declare encounters on the same map; each adds its own after the ones before it.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. See [`MapId`](Ids/GameIds.md#mapid). |
| `template` | `ManualEncounterTemplate` | The encounter. |

**Warnings.** Throws:

- `ArgumentNullException` if `template` is null;
- `InvalidOperationException` if the build lacks [`ManualTemplateRequirements`](#gameoverworldencountersmanualtemplaterequirements),
  once the game has started, or if your mod already declares that local ID on the map;
- `ArgumentOutOfRangeException` for a reserved local ID (0, 127 or 236 and above), a species the object can't encode,
  a level above `MAX_LEVEL`, a coordinate outside 0 to 32767, a movement range or elevation above 15, a hiding flag
  the build doesn't have, or a movement type the build doesn't name.

Some problems are found only when the game first looks the map up, and throw inside the hook, which stops the game
and names your mod:

- a local ID the map, or a mod lower in the load order than yours, already uses: `InvalidOperationException`;
- more objects than `OBJECT_EVENT_TEMPLATES_COUNT` (64): `InvalidOperationException`;
- an [`InteractionScript`](#manualencountertemplateinteractionscript) no loaded mod defines (`KeyNotFoundException`),
  or one that isn't placed (`InvalidOperationException`).

Declarations last until the game is closed. A soft reset keeps them, and the maps they changed, because mods don't
load again after a reset.

**Example:**

```csharp
// While the mod loads: a level 12 Ralts in the grass of Route 102
game.OverworldEncounters.DeclareManual(game.Ids.Maps["MAP_ROUTE102"],
    new ManualEncounterTemplate(30, (uint)game.Ids.Species["SPECIES_RALTS"], 12, new OverworldEncounterPosition(20, 9)));
```

## `ManualEncounterTemplate`

```csharp
public sealed record ManualEncounterTemplate
```

A manual encounter a map declares: an object of the build's `ObjectEventTemplate`, with trainer type
`TRAINER_TYPE_OW_WILD_ENCOUNTER`, so the game treats it as a wild encounter.

### `ManualEncounterTemplate(byte, uint, byte, OverworldEncounterPosition)`

```csharp
public ManualEncounterTemplate(byte LocalId, uint Species, byte Level, OverworldEncounterPosition Position)
```

Describes an encounter. The other members are set with `init`.

| Parameter | Type | Meaning |
|---|---|---|
| `LocalId` | `byte` | Its local ID on the map. |
| `Species` | `uint` | The species, or 0 to pick one from the map's wild Pokémon. |
| `Level` | `byte` | The level, or 0 to pick one from the map's wild Pokémon. |
| `Position` | `OverworldEncounterPosition` | Where it's placed. |

### `ManualEncounterTemplate.LocalId`

```csharp
public byte LocalId { get; init; }
```

The object's local ID on the map: 1 to 235, except 127, the camera's. Scripts and the hiding flag find the object by
it.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.Species`

```csharp
public uint Species { get; init; }
```

The species. With 0, the game picks a species from the map's wild Pokémon where the object stands, as it does for a
generated encounter.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.Level`

```csharp
public byte Level { get; init; }
```

The level, up to `MAX_LEVEL`. With 0, the game picks a level from the map's wild Pokémon.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.Position`

```csharp
public OverworldEncounterPosition Position { get; init; }
```

The tile the object is placed on. See [`OverworldEncounterPosition`](ManualOverworldEncounters.md#overworldencounterposition).

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.MovementType`

```csharp
public byte MovementType { get; init; }
```

The object's movement type, a `MOVEMENT_TYPE_*` value the build names. With 0, `MOVEMENT_TYPE_NONE`, the species'
own encounter movement is used.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.MovementRangeX`

```csharp
public byte MovementRangeX { get; init; }
```

How far, in tiles, the object may move left and right of its position, 0 to 15. 0 sets no limit.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.MovementRangeY`

```csharp
public byte MovementRangeY { get; init; }
```

How far, in tiles, the object may move up and down from its position, 0 to 15. 0 sets no limit.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.Elevation`

```csharp
public byte Elevation { get; init; }
```

The object's elevation on the map, 0 to 15, used when the map loads it. A
[`SpawnManual`](ManualOverworldEncounters.md#gameoverworldencountersspawnmanualguestcontext-manualencounterspawnrequest)
uses the elevation of the tile instead.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.HidingFlag`

```csharp
public ushort HidingFlag { get; init; }
```

A flag of the build that hides the object while it's set, or 0 for none. The SDK doesn't reserve the flag for you.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.InteractionScript`

```csharp
public string? InteractionScript { get; init; }
```

A script to run when the player talks to the object, by its key, such as `your-mod:greet`, or `null` for the game's
own wild encounter. The key is looked up when the game first looks the map up, through
[`GameScripts.AddressOf`](Scripts/GameScripts.md#gamescriptsaddressofstring).

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.Shiny`

```csharp
public bool Shiny { get; init; }
```

Whether the encounter is shiny (`OBJ_EVENT_MON_SHINY`). `false` leaves the usual shiny odds; it doesn't promise a
normal one.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterTemplate.Female`

```csharp
public bool Female { get; init; }
```

Whether the encounter is female (`OBJ_EVENT_MON_FEMALE`). `false` makes it not female; the gender is never random.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.
