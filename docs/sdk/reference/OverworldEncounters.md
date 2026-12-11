# OverworldEncounters.cs

Source: `src/EmeraldExpansion.Sdk/OverworldEncounters.cs`. Namespace: `EmeraldExpansion.Sdk`.

Overworld wild encounters: whether they're available, how many are out, and removing the ones the game spawned. The
class is introduced, with its other pages, on
[ManualEncounterTemplates.md](ManualEncounterTemplates.md#gameoverworldencounters).

### `ExpansionGame.OverworldEncounters`

```csharp
public GameOverworldEncounters OverworldEncounters { get; }
```

Overworld wild encounters. See [`GameOverworldEncounters`](ManualEncounterTemplates.md#gameoverworldencounters).

Read-only.

**Warnings.** Getting it checks [`GameOverworldEncounters.Requirements`](#gameoverworldencountersrequirements), until a
check passes, and throws `InvalidOperationException` naming whatever the build lacks.

### `GameOverworldEncounters.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the queries need from the build: `ADMG_OverworldEncountersAvailable`, `ADMG_OverworldEncountersEnabled` and
`GetNumberOfActiveOWEs`, and the constants `OWE_ANY`, `OWE_GENERATED` and `OWE_MANUAL`. They're checked when you get
[`ExpansionGame.OverworldEncounters`](#expansiongameoverworldencounters).

Read-only.

### `GameOverworldEncounters.IsAvailable(GuestContext)`

```csharp
public bool IsAvailable(GuestContext context)
```

Whether the build has overworld encounters at all: its Pokémon map objects (`OW_POKEMON_OBJECT_EVENTS`), and no more
roamers than the encounters allow.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if they're available.

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one; the other methods here
do too. An answer that isn't true or false throws `InvalidDataException`.

### `GameOverworldEncounters.IsAutomaticSelected(GuestContext)`

```csharp
public bool IsAutomaticSelected(GuestContext context)
```

Whether the game spawns encounters by itself: they're available, and the `WE_OW_ENCOUNTERS` switch is on. It's off by
default; set it with [`GameConfig.ConfigureNamed`](GameConfig.md#gameconfigconfigurenamedstring-string).

Even when it's on, a spawn still needs a map that has wild encounters, free objects, sprites and palettes, and the
usual conditions of the player, Repel, DexNav and scripts. Switching it on creates nothing in the save.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if automatic spawning is on.

### `GameOverworldEncounters.Count(GuestContext, OverworldEncounterKind)`

```csharp
public uint Count(GuestContext context, OverworldEncounterKind kind = All)
```

How many encounter objects are out now (`GetNumberOfActiveOWEs`). Manual encounters count even when automatic spawning
is off.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `kind` | `OverworldEncounterKind` | Which ones to count. See [`OverworldEncounterKind`](#overworldencounterkind). |

**Returns:** the number.

**Default:** `kind` is `All`.

**Warnings.** Throws `ArgumentOutOfRangeException` for a `kind` that isn't an `OverworldEncounterKind`, and
`InvalidDataException` if the descriptor lacks its `OWE_*` constant.

### `GameOverworldEncounters.RemoveGenerated(GuestContext)`

```csharp
public uint RemoveGenerated(GuestContext context)
```

Removes the encounters the game spawned, now, at an idle field (`DespawnAllOverworldWildEncounters`). Manual
encounters stay.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |

**Returns:** how many were removed.

**Warnings.** Throws `InvalidOperationException` if the field isn't idle, or the build has no
`DespawnAllOverworldWildEncounters`. Throws `InvalidDataException` if the count went up during the call.

## `OverworldEncounterKind`

```csharp
public enum OverworldEncounterKind
```

Which encounter objects to count. The SDK matches each to the build's own constant; the numbers here are the SDK's.

| Value | Number | Meaning |
|---|---|---|
| `All` | 0 | Every encounter object, spawned or manual (`OWE_ANY`). |
| `Generated` | 1 | The ones the game spawned by itself (`OWE_GENERATED`). |
| `Manual` | 2 | The ones a map declares as manual encounters (`OWE_MANUAL`). |
