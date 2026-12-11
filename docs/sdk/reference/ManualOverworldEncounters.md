# ManualOverworldEncounters.cs

Source: `src/EmeraldExpansion.Sdk/ManualOverworldEncounters.cs`. Namespace: `EmeraldExpansion.Sdk`.

Spawning a manual overworld encounter now, and removing it again. The encounter must be declared on the map first,
with [`DeclareManual`](ManualEncounterTemplates.md#gameoverworldencountersdeclaremanualmapid-manualencountertemplate)
or by the map itself. The rest of
[`GameOverworldEncounters`](ManualEncounterTemplates.md#gameoverworldencounters) is on its other pages.

### `GameOverworldEncounters.ManualSpawnRequirements`

```csharp
public static Requirements ManualSpawnRequirements { get; }
```

What spawning and removing need from the build: `ADMG_SpawnManualOverworldEncounter` and
`ADMG_RemoveManualOverworldEncounter`, the members of `ADMG_ManualEncounterResult`, and the `ADMG_OWE_REQUEST_*`
result constants. Each call checks them, and throws `InvalidOperationException` naming whatever the build lacks.

Read-only.

### `GameOverworldEncounters.SpawnManual(GuestContext, ManualEncounterSpawnRequest)`

```csharp
public ManualEncounterSpawnResult SpawnManual(GuestContext context, ManualEncounterSpawnRequest request)
```

Spawns the current map's declared manual encounter with a local ID, now. It doesn't wait or queue: the call either
creates the object or says why it didn't.

The declared object stays in charge: its hiding flag, its script, and the game's own conversion of the template into
a species and level. The game checks, in this order, that:

- overworld encounters are available and the field is idle;
- the local ID isn't reserved;
- the map declares an object with the ID, and it's a valid manual encounter;
- its hiding flag isn't set, and no object with the ID is out already;
- the tile is free and inside the map, and its elevation isn't a transition or multi-level one;
- there's a free object slot, two free sprite slots, a species and level, its graphics, and room for its palette and
  tiles.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `request` | `ManualEncounterSpawnRequest` | The local ID, and an optional position for this spawn. |

**Returns:** the result, with the encounter's handle when it spawned. See
[`ManualEncounterSpawnResult`](#manualencounterspawnresult).

**Warnings.** Throws `ArgumentNullException` if `request` is null, and `InvalidOperationException` if the build lacks
[`ManualSpawnRequirements`](#gameoverworldencountersmanualspawnrequirements). Throws `InvalidDataException` if the
game's answer and its result record disagree, or the answer is one the SDK doesn't know. Calling the game throws
`ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread or with a context
that isn't the current one.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var result = game.OverworldEncounters.SpawnManual(ctx, new ManualEncounterSpawnRequest(30));
    if (!result.Spawned)
        mod.Log.Info($"No Ralts this time: {result.Status}");
});
```

### `GameOverworldEncounters.RemoveManual(GuestContext, ManualOverworldEncounter)`

```csharp
public OverworldEncounterRequestStatus RemoveManual(GuestContext context, ManualOverworldEncounter encounter)
```

Removes an encounter your mod spawned, now, from an idle field. It doesn't set the object's hiding flag, so the map
can show it again.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `encounter` | `ManualOverworldEncounter` | The handle [`SpawnManual`](#gameoverworldencountersspawnmanualguestcontext-manualencounterspawnrequest) returned. |

**Returns:** `Removed`; `FieldNotIdle`; `WrongMap` if the player is on another map now; or `NotPresent` if the object
has gone from its slot.

**Warnings.** Throws `ArgumentNullException` if `encounter` is null, and `InvalidOperationException` if another mod
spawned it, or the build lacks `ManualSpawnRequirements`. The same answer and context exceptions as `SpawnManual`.

## `ManualEncounterSpawnRequest`

```csharp
public sealed record ManualEncounterSpawnRequest
```

Which declared encounter to spawn, and where.

### `ManualEncounterSpawnRequest(byte, OverworldEncounterPosition?)`

```csharp
public ManualEncounterSpawnRequest(byte LocalId, OverworldEncounterPosition? Position = null)
```

Describes a spawn.

| Parameter | Type | Meaning |
|---|---|---|
| `LocalId` | `byte` | The declared object's local ID. |
| `Position` | `OverworldEncounterPosition?` | Where to put it this time, or `null` for its declared position. |

**Default:** `Position` is `null`.

### `ManualEncounterSpawnRequest.LocalId`

```csharp
public byte LocalId { get; init; }
```

The declared object's local ID on the current map.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterSpawnRequest.Position`

```csharp
public OverworldEncounterPosition? Position { get; init; }
```

Where to put the encounter this time, or `null` for the position the map declares. Either way, its elevation is the
tile's.

Set when the object is created (`init`), read-only after that.

## `ManualEncounterSpawnResult`

```csharp
public sealed record ManualEncounterSpawnResult
```

What [`SpawnManual`](#gameoverworldencountersspawnmanualguestcontext-manualencounterspawnrequest) did.

### `ManualEncounterSpawnResult(OverworldEncounterRequestStatus, ManualOverworldEncounter?)`

```csharp
public ManualEncounterSpawnResult(OverworldEncounterRequestStatus Status, ManualOverworldEncounter? Encounter)
```

Describes a result. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Status` | `OverworldEncounterRequestStatus` | What happened. |
| `Encounter` | `ManualOverworldEncounter?` | The encounter, when it spawned. |

### `ManualEncounterSpawnResult.Status`

```csharp
public OverworldEncounterRequestStatus Status { get; init; }
```

What happened. See [`OverworldEncounterRequestStatus`](#overworldencounterrequeststatus).

Set when the object is created (`init`), read-only after that.

### `ManualEncounterSpawnResult.Encounter`

```csharp
public ManualOverworldEncounter? Encounter { get; init; }
```

The spawned encounter's handle, or `null` when it didn't spawn.

Set when the object is created (`init`), read-only after that.

### `ManualEncounterSpawnResult.Spawned`

```csharp
public bool Spawned { get; }
```

Whether the encounter spawned during the call: [`Status`](#manualencounterspawnresultstatus) is `Spawned`, with an
encounter.

Read-only.

## `ManualOverworldEncounter`

```csharp
public sealed class ManualOverworldEncounter
```

A spawned manual encounter, for the mod that spawned it. It's a handle for this session, not a saved record.

### `ManualOverworldEncounter.Map`

```csharp
public MapId Map { get; }
```

The map the encounter was spawned on.

Read-only.

### `ManualOverworldEncounter.LocalId`

```csharp
public byte LocalId { get; }
```

The declared object's local ID.

Read-only.

### `ManualOverworldEncounter.ObjectEventId`

```csharp
public uint ObjectEventId { get; }
```

The object's slot in `gObjectEvents` when it spawned. Leaving the map, or the game removing the object, can free the
slot for something else.

Read-only.

### `ManualOverworldEncounter.Species`

```csharp
public uint Species { get; }
```

The species the game chose for it.

Read-only.

### `ManualOverworldEncounter.Level`

```csharp
public byte Level { get; }
```

The level the game chose for it.

Read-only.

## `OverworldEncounterPosition`

```csharp
public readonly record struct OverworldEncounterPosition
```

A tile on the map, counting from 0 at the map's top-left corner, without the game's 7-tile map-grid border.

### `OverworldEncounterPosition(int, int)`

```csharp
public OverworldEncounterPosition(int X, int Y)
```

Describes a tile.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `int` | The column. |
| `Y` | `int` | The row. |

### `OverworldEncounterPosition.X`

```csharp
public int X { get; init; }
```

The tile's column, from 0.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterPosition.Y`

```csharp
public int Y { get; init; }
```

The tile's row, from 0.

Set when the object is created (`init`), read-only after that.

## `OverworldEncounterRequestStatus`

```csharp
public enum OverworldEncounterRequestStatus
```

The answer to a spawn or remove request, said straight away. The SDK matches it by the build's `ADMG_OWE_REQUEST_*`
constants.

| Value | Number | Meaning |
|---|---|---|
| `Spawned` | 0 | The object and its sprite were made. |
| `Removed` | 1 | The game removed the encounter. |
| `FieldNotIdle` | 2 | The field isn't idle: another callback, a battle, a script or locked controls. |
| `Unavailable` | 3 | The build's overworld encounter support isn't available. |
| `MissingMapTemplate` | 4 | The current map declares no object with this local ID. |
| `InvalidTemplate` | 5 | The declared object isn't a valid manual encounter, or holds values the game refuses. |
| `HiddenByFlag` | 6 | The object's hiding flag is set. |
| `AlreadyPresent` | 7 | An object with this local ID is out already. |
| `PositionUnavailable` | 8 | The tile is outside the map, blocked or taken, or its elevation is a transition or multi-level one. |
| `ObjectCapacity` | 9 | No object slot is free. |
| `SpriteCapacity` | 10 | Fewer than two sprite slots are free, one for the object and one for its spawn effect. |
| `PaletteCapacity` | 11 | There's no room for the species' palette. |
| `TileCapacity` | 12 | There's no room for the species' tiles. |
| `NoEncounterData` | 13 | No valid species and level came out of the template and the map's wild data. |
| `GraphicsUnavailable` | 14 | The species has no field graphics. |
| `SpawnFailed` | 15 | Setting up the object failed after the checks; what this attempt loaded was freed again. |
| `WrongMap` | 16 | The player is on another map than the encounter's. |
| `NotPresent` | 17 | The encounter's object isn't in its slot any more. |
| `InvalidRequest` | 18 | A reserved local ID, or a bad argument. |
