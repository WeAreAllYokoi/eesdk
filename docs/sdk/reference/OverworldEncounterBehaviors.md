# OverworldEncounterBehaviors.cs

Source: `src/EmeraldExpansion.Sdk/OverworldEncounterBehaviors.cs`. Namespace: `EmeraldExpansion.Sdk`.

How overworld encounters behave: whether a Pokémon on the map ignores, chases, flees, watches or approaches the player,
how far it sees, and how fast it moves. Mods can give a species its own behaviour, change one of the game's behaviour
rows, and switch the encounters' movement limits. The class is introduced on
[ManualEncounterTemplates.md](ManualEncounterTemplates.md#gameoverworldencounters).

### `GameOverworldEncounters.BehaviorRequirements`

```csharp
public static Requirements BehaviorRequirements { get; }
```

What behaviours need from the build: the function `ADMG_GetOWEBehaviorForSpecies`, the members of `BehaviorOWE`, and
the constants `OWE_SPECIES_BEHAVIOR_COUNT`, the `OWE_SPEED_*` speeds and the return rules. Each behaviour method checks
them, and throws `InvalidOperationException` naming whatever the build lacks.

Read-only.

### `GameOverworldEncounters.SetSpeciesBehavior(uint, OverworldEncounterBehavior)`

```csharp
public void SetSpeciesBehavior(uint species, OverworldEncounterBehavior behavior)
```

Gives one species its own behaviour, whatever behaviour row its species data names. Call it while your mod loads.

The SDK wraps the game's `ADMG_GetOWEBehaviorForSpecies`, which the game asks on each sight, range and step decision. A
species behaviour wins over a row behaviour. Among behaviours for the same species from any mod, the mod higher in the
[load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `uint` | The species. |
| `behavior` | `OverworldEncounterBehavior` | Its behaviour. |

**Warnings.** Throws `ArgumentNullException` if `behavior` is null, `InvalidOperationException` once the game has
started or if the build lacks [`BehaviorRequirements`](#gameoverworldencountersbehaviorrequirements), and the
exceptions of [`OverworldEncounterBehavior`](#overworldencounterbehavior) for a value out of range.

**Example:**

```csharp
// While the mod loads: Zigzagoon run at the player from up to 6 tiles away
game.OverworldEncounters.SetSpeciesBehavior((uint)game.Ids.Species["SPECIES_ZIGZAGOON"], new OverworldEncounterBehavior(
    "MOVEMENT_TYPE_CHASE_PLAYER_OWE", ViewDistance: 6, ViewWidth: 3, ActiveDistance: 8,
    OverworldEncounterSpeed.Normal, OverworldEncounterSpeed.Fast, OverworldEncounterReturn.PlayerOutsideActiveRange));
```

### `GameOverworldEncounters.SetBehaviorRow(uint, OverworldEncounterBehavior)`

```csharp
public void SetBehaviorRow(uint row, OverworldEncounterBehavior behavior)
```

Replaces the values of one of the game's behaviour rows, for every species that uses it. Call it while your mod loads.
Build 46 has six rows, from `OWE_IGNORE_PLAYER` (0) to `OWE_DESPAWN_ON_NOTICE` (5).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `uint` | The row, from 0 to `OWE_SPECIES_BEHAVIOR_COUNT` − 1. |
| `behavior` | `OverworldEncounterBehavior` | Its new values. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a row outside the range. The same exceptions as
[`SetSpeciesBehavior`](#gameoverworldencounterssetspeciesbehavioruint-overworldencounterbehavior) otherwise.

### `GameOverworldEncounters.BehaviorOf(GuestContext, uint, uint)`

```csharp
public OverworldEncounterBehavior BehaviorOf(GuestContext context, uint species, uint row)
```

The behaviour the game uses now for a species whose data names a row: a mod's species behaviour, a mod's row values,
or the game's own row.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |
| `row` | `uint` | The behaviour row its species data names. A row outside the range reads as `OWE_IGNORE_PLAYER`. |

**Returns:** the behaviour. A movement type the SDK doesn't name comes back as its number, in text.

**Warnings.** Throws `InvalidOperationException` if the build lacks `BehaviorRequirements`, or the row has a speed the
SDK doesn't know, or a return rule the build doesn't name. Calling the game throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one.

### `GameOverworldEncounters.Configure(OverworldEncounterRestriction, bool)`

```csharp
public void Configure(OverworldEncounterRestriction restriction, bool enabled)
```

Switches one of the encounters' movement limits on or off, through its `WE_OWE_*` option, with
[`GameConfig.ConfigureNamed`](GameConfig.md#gameconfigconfigurenamedstring-string). Call it while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `restriction` | `OverworldEncounterRestriction` | The limit. |
| `enabled` | `bool` | Whether it's on. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a `restriction` that isn't an `OverworldEncounterRestriction`,
and what `GameConfig.ConfigureNamed` throws.

## `OverworldEncounterBehavior`

```csharp
public sealed record OverworldEncounterBehavior
```

One overworld encounter behaviour, the build's `struct BehaviorOWE` (as in Expansion's
`src/data/pokemon/wild_encounter_ow_behavior.h`).

### `OverworldEncounterBehavior(string, int, int, int, OverworldEncounterSpeed, OverworldEncounterSpeed, OverworldEncounterReturn)`

```csharp
public OverworldEncounterBehavior(string MovementType, int ViewDistance, int ViewWidth, int ActiveDistance, OverworldEncounterSpeed IdleSpeed, OverworldEncounterSpeed ActiveSpeed, OverworldEncounterReturn ReturnToIdle)
```

Describes a behaviour. The values are checked when it's set.

| Parameter | Type | Meaning |
|---|---|---|
| `MovementType` | `string` | The movement it spawns with. |
| `ViewDistance` | `int` | How far ahead it sees, in tiles. |
| `ViewWidth` | `int` | How wide it sees, in tiles. |
| `ActiveDistance` | `int` | Its reach, in tiles. |
| `IdleSpeed` | `OverworldEncounterSpeed` | Its speed before it notices the player. |
| `ActiveSpeed` | `OverworldEncounterSpeed` | Its speed once it has. |
| `ReturnToIdle` | `OverworldEncounterReturn` | When it goes back to idling. |

**Warnings.** Setting it throws `ArgumentException` for a movement type the SDK doesn't list, and
`ArgumentOutOfRangeException` for a distance or width outside 1 to 15.

### `OverworldEncounterBehavior.MovementType`

```csharp
public string MovementType { get; init; }
```

The movement type the encounter spawns with: `MOVEMENT_TYPE_WANDER_AROUND_OWE`, `MOVEMENT_TYPE_CHASE_PLAYER_OWE`,
`MOVEMENT_TYPE_FLEE_PLAYER_OWE`, `MOVEMENT_TYPE_WATCH_PLAYER_OWE`, `MOVEMENT_TYPE_APPROACH_PLAYER_OWE` or
`MOVEMENT_TYPE_DESPAWN_OWE`.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterBehavior.ViewDistance`

```csharp
public int ViewDistance { get; init; }
```

How far ahead the encounter sees the player, 1 to 15 tiles.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterBehavior.ViewWidth`

```csharp
public int ViewWidth { get; init; }
```

How wide its view is, 1 to 15 tiles. An odd width is centred on the encounter.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterBehavior.ActiveDistance`

```csharp
public int ActiveDistance { get; init; }
```

Its reach, 1 to 15 tiles: within it, a player who runs or cycles is always noticed, and outside it, the encounter
stops reacting.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterBehavior.IdleSpeed`

```csharp
public OverworldEncounterSpeed IdleSpeed { get; init; }
```

How fast it moves before it notices the player.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterBehavior.ActiveSpeed`

```csharp
public OverworldEncounterSpeed ActiveSpeed { get; init; }
```

How fast it moves once it has noticed the player.

Set when the object is created (`init`), read-only after that.

### `OverworldEncounterBehavior.ReturnToIdle`

```csharp
public OverworldEncounterReturn ReturnToIdle { get; init; }
```

When it goes back to idling. See [`OverworldEncounterReturn`](#overworldencounterreturn).

Set when the object is created (`init`), read-only after that.

## `OverworldEncounterRestriction`

```csharp
public enum OverworldEncounterRestriction
```

The encounters' three movement limits, the build's `WE_OWE_*` options, for
[`Configure`](#gameoverworldencountersconfigureoverworldencounterrestriction-bool).

| Value | Number | Meaning |
|---|---|---|
| `RestrictMetatile` | 0 | Keeps encounters on tiles with the same encounter behaviour as the one they stand on, if any (`WE_OWE_RESTRICT_METATILE`, on by default). |
| `RestrictMap` | 1 | Keeps encounters inside their map (`WE_OWE_RESTRICT_MAP`, on by default). |
| `UnrestrictSight` | 2 | Lets encounters that react to the player ignore every movement limit while they can see the player (`WE_OWE_UNRESTRICT_SIGHT`, off by default). |

## `OverworldEncounterReturn`

```csharp
public enum OverworldEncounterReturn
```

When an encounter that noticed the player goes back to idling, the build's `enum ReturnToIdleOWE`.

| Value | Number | Meaning |
|---|---|---|
| `Never` | 0 | It never goes back once it has noticed the player (`NEVER_RETURN`). |
| `PlayerOutsideActiveRange` | 1 | It goes back once the player is outside its reach (`PLAYER_OUTSIDE_ACTIVE_RANGE`). The game uses this rule for any value it doesn't know, too. |
| `PlayerCantBeSeen` | 2 | It goes back once it can't see the player (`PLAYER_CANT_BE_SEEN`). |

## `OverworldEncounterSpeed`

```csharp
public enum OverworldEncounterSpeed
```

An encounter's walking speed, the build's `enum SpeedOWE`.

| Value | Number | Meaning |
|---|---|---|
| `Normal` | 0 | Normal steps (`OWE_SPEED_NORMAL`). |
| `Slow` | 1 | Slow steps (`OWE_SPEED_SLOW`). |
| `Fast` | 2 | Fast steps (`OWE_SPEED_FAST`). |
| `Faster` | 3 | Faster steps (`OWE_SPEED_FASTER`), which upstream notes can look glitchy. |
