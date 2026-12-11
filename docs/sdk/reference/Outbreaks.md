# Outbreaks.cs

Source: `src/EmeraldExpansion.Sdk/Outbreaks.cs`. Namespace: `EmeraldExpansion.Sdk`.

Mass outbreaks: one species appearing often in one map's grass for a number of days. Mods can define one and start it,
start one of the game's own, read the one running, and end it. Get it from [`ExpansionGame.Outbreaks`](#expansiongameoutbreaks).

## `ActiveOutbreak`

```csharp
public sealed record ActiveOutbreak
```

The outbreak running now, as [`GameOutbreaks.Query`](#gameoutbreaksqueryguestcontext) reads it from the save. Its map
is the full 32-bit ID; a script's `getmassoutbreakdata` packs it into 16 bits.

### `ActiveOutbreak(uint, IReadOnlyList<uint>, int, int, int, uint)`

```csharp
public ActiveOutbreak(uint Species, IReadOnlyList<uint> Moves, int Level, int Probability, int DaysLeft, uint Location)
```

Describes the outbreak. The SDK makes these from the save; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Species` | `uint` | The species. |
| `Moves` | `IReadOnlyList<uint>` | Its moves. |
| `Level` | `int` | Its level. |
| `Probability` | `int` | The percent chance per encounter. |
| `DaysLeft` | `int` | Days left. |
| `Location` | `uint` | The map. |

### `ActiveOutbreak.Species`

```csharp
public uint Species { get; init; }
```

The species that appears.

Set when the object is created (`init`), read-only after that.

### `ActiveOutbreak.Moves`

```csharp
public IReadOnlyList<uint> Moves { get; init; }
```

The moves the outbreak's Pokémon know, one per move slot; an empty slot is 0.

Set when the object is created (`init`), read-only after that.

### `ActiveOutbreak.Level`

```csharp
public int Level { get; init; }
```

The outbreak's Pokémon's level.

Set when the object is created (`init`), read-only after that.

### `ActiveOutbreak.Probability`

```csharp
public int Probability { get; init; }
```

The percent chance, 0 to 100, that a land encounter on the map is the outbreak's species.

Set when the object is created (`init`), read-only after that.

### `ActiveOutbreak.DaysLeft`

```csharp
public int DaysLeft { get; init; }
```

How many days the outbreak has left. The game counts it down at its daily update, and ends the outbreak when it runs
out.

Set when the object is created (`init`), read-only after that.

### `ActiveOutbreak.Location`

```csharp
public uint Location { get; init; }
```

The map the outbreak is on, as the build's full 32-bit map ID.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.Outbreaks`

```csharp
public GameOutbreaks Outbreaks { get; }
```

Mass outbreaks. See [`GameOutbreaks`](#gameoutbreaks).

Read-only.

**Warnings.** Getting it checks [`GameOutbreaks.Requirements`](#gameoutbreaksrequirements), until a check passes, and
throws `InvalidOperationException` naming whatever the build lacks.

## `GameOutbreaks`

```csharp
public sealed class GameOutbreaks
```

Mass outbreaks, through the game's one checked transaction, the one behind the `setdynamicoutbreak` script command.
Nothing is written unless every value is valid. Scripts can do the same with the
[`ScriptBuilder`](Scripts/ScriptBuilder.md#scriptbuilder)'s outbreak commands.

The game then runs the outbreak itself. On land encounters on its map, the outbreak's species appears at its percent
chance, with its level and moves. The game counts the days down at its daily update, and ends the outbreak when they
run out.

The methods call game functions, so they throw `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one. An answer the SDK
doesn't know throws `InvalidDataException`.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var status = game.Outbreaks.Start(ctx, new OutbreakDefinition(
        (uint)game.Ids.Species["SPECIES_RALTS"],
        [(uint)game.Ids.Moves["MOVE_GROWL"], (uint)game.Ids.Moves["MOVE_CONFUSION"]],
        Level: 8, Probability: 50, Days: 3, Location: game.Ids.Maps["MAP_ROUTE102"].Value));
    if (status != OutbreakStartStatus.Started)
        mod.Log.Info($"No outbreak: {status}");
});
```

### `GameOutbreaks.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What outbreaks need from the build: `ADMG_ValidateOutbreak`, `ADMG_StartOutbreak`, `ADMG_StartStaticOutbreak`,
`ADMG_ReadActiveOutbreak` and `ADMG_EndOutbreak`, the members of `ADMG_OutbreakRequest`, and the constants
`MAX_LEVEL`, `OUTBREAK_COUNT` and the `ADMG_OUTBREAK_*` results. They're checked when you get
[`ExpansionGame.Outbreaks`](#expansiongameoutbreaks).

Read-only.

### `GameOutbreaks.StaticCount`

```csharp
public int StaticCount { get; }
```

How many rows the game's own outbreak table has (`OUTBREAK_COUNT`), the choices of `setstaticoutbreak`.

Read-only.

### `GameOutbreaks.Static(GuestContext, uint)`

```csharp
public StaticOutbreak? Static(GuestContext context, uint index)
```

A copy of a row of the game's own outbreak table, as
[`GameFeatureRecords.StaticOutbreak`](FeatureRecords.md#gamefeaturerecordsstaticoutbreakguestcontext-uint) gives it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `index` | `uint` | The row, from 0 to [`StaticCount`](#gameoutbreaksstaticcount) − 1. |

**Returns:** the row, or `null` for an index outside the table. See
[`StaticOutbreak`](FeatureRecords.md#staticoutbreak).

**Warnings.** The exceptions of `GameFeatureRecords.StaticOutbreak`.

### `GameOutbreaks.Validate(GuestContext, OutbreakDefinition)`

```csharp
public OutbreakStartStatus Validate(GuestContext context, OutbreakDefinition definition)
```

What the game would answer for a definition, without starting anything.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `definition` | `OutbreakDefinition` | The outbreak. |

**Returns:** `Started` if the definition is valid; otherwise the first check that failed. It never reports
`AlreadyActive` or `Unavailable`.

**Warnings.** Throws `ArgumentNullException` if `definition` or its `Moves` is null.

### `GameOutbreaks.Start(GuestContext, OutbreakDefinition, bool)`

```csharp
public OutbreakStartStatus Start(GuestContext context, OutbreakDefinition definition, bool replace = false)
```

Starts an outbreak. Every value is checked first, and nothing is written unless they all pass. A running outbreak is
cleared whole before the new one is written.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `definition` | `OutbreakDefinition` | The outbreak. |
| `replace` | `bool` | Whether to replace an outbreak that's running. |

**Returns:** `Started`, or why not. See [`OutbreakStartStatus`](#outbreakstartstatus).

**Default:** `replace` is `false`.

**Warnings.** The same as [`Validate`](#gameoutbreaksvalidateguestcontext-outbreakdefinition).

### `GameOutbreaks.StartStatic(GuestContext, uint, bool)`

```csharp
public OutbreakStartStatus StartStatic(GuestContext context, uint index, bool replace = false)
```

Starts a row of the game's own outbreak table, through the same checks and transaction as
[`Start`](#gameoutbreaksstartguestcontext-outbreakdefinition-bool).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `index` | `uint` | The row. |
| `replace` | `bool` | Whether to replace an outbreak that's running. |

**Returns:** `Started`, `InvalidIndex` for a row the table doesn't have, or another reason.

**Default:** `replace` is `false`.

### `GameOutbreaks.Query(GuestContext)`

```csharp
public ActiveOutbreak? Query(GuestContext context)
```

The outbreak running now.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the outbreak, or `null` when none is running or the game hasn't set up its save blocks. See
[`ActiveOutbreak`](#activeoutbreak).

### `GameOutbreaks.End(GuestContext)`

```csharp
public bool End(GuestContext context)
```

Ends the running outbreak, clearing it whole, as running out of days does.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if it ran; `false` if the game hasn't set up its save blocks yet.

## `OutbreakDefinition`

```csharp
public sealed record OutbreakDefinition
```

An outbreak to start: on land encounters of one map, a species at a level with these moves, at a percent chance, for
a number of days. IDs are the build's full-width IDs, so species, moves and maps that mods add work too.

### `OutbreakDefinition(uint, IReadOnlyList<uint>, int, int, int, uint)`

```csharp
public OutbreakDefinition(uint Species, IReadOnlyList<uint> Moves, int Level, int Probability, int Days, uint Location)
```

Describes the outbreak.

| Parameter | Type | Meaning |
|---|---|---|
| `Species` | `uint` | The species. |
| `Moves` | `IReadOnlyList<uint>` | Its moves. |
| `Level` | `int` | Its level. |
| `Probability` | `int` | The percent chance per encounter. |
| `Days` | `int` | How many days it lasts. |
| `Location` | `uint` | The map. |

### `OutbreakDefinition.Species`

```csharp
public uint Species { get; init; }
```

The species: one this build has enabled, not none or an egg.

Set when the object is created (`init`), read-only after that.

### `OutbreakDefinition.Moves`

```csharp
public IReadOnlyList<uint> Moves { get; init; }
```

The moves the outbreak's Pokémon know, up to one per move slot (4 in build 46). Missing slots are 0 (`MOVE_NONE`).
Each must be a regular move of the build.

Set when the object is created (`init`), read-only after that.

### `OutbreakDefinition.Level`

```csharp
public int Level { get; init; }
```

The level, from 1 to `MAX_LEVEL`.

Set when the object is created (`init`), read-only after that.

### `OutbreakDefinition.Probability`

```csharp
public int Probability { get; init; }
```

The percent chance, 0 to 100, that a land encounter on the map is the outbreak's species.

Set when the object is created (`init`), read-only after that.

### `OutbreakDefinition.Days`

```csharp
public int Days { get; init; }
```

How many days it lasts, 1 to 65535: the save's day count holds 16 bits.

Set when the object is created (`init`), read-only after that.

### `OutbreakDefinition.Location`

```csharp
public uint Location { get; init; }
```

The map, as the build's full 32-bit map ID. It must be a map the build can load.

Set when the object is created (`init`), read-only after that.

## `OutbreakStartStatus`

```csharp
public enum OutbreakStartStatus
```

The answer to starting or validating an outbreak: started, or the first check that failed. The SDK checks the move
count, level, chance and days itself before asking the game; the game checks the species, moves and map.

| Value | Number | Meaning |
|---|---|---|
| `Started` | 0 | The outbreak started. From [`Validate`](#gameoutbreaksvalidateguestcontext-outbreakdefinition), the definition is valid. |
| `AlreadyActive` | 1 | An outbreak is running, and replacing it wasn't asked for. |
| `InvalidSpecies` | 2 | The species is none, an egg, outside the build's species, or not enabled. |
| `InvalidLevel` | 3 | The level is outside 1 to `MAX_LEVEL`. |
| `InvalidMove` | 4 | A move isn't a regular move of the build, or more moves were given than a Pokémon has slots. |
| `InvalidProbability` | 5 | The chance is outside 0 to 100. |
| `InvalidDuration` | 6 | The days are outside 1 to 65535. |
| `InvalidMap` | 7 | The build can't load the map. |
| `InvalidIndex` | 8 | The index isn't a row of the game's outbreak table. |
| `Unavailable` | 9 | The game hasn't set up its save blocks yet, so nothing can be started. `Validate` never reports it. |
