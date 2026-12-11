# DexNav.cs

Source: `src/EmeraldExpansion.Sdk/DexNav.cs`. Namespace: `EmeraldExpansion.Sdk`.

Expansion's DexNav: whether it's switched on, each species' search level, and the species registered for the next
search. Get it from [`ExpansionGame.DexNav`](#expansiongamedexnav). The DexNav screen is on
[DexNavGui.md](DexNavGui.md#gamedexnavrequestgui), and searches are on
[DexNavSearch.md](DexNavSearch.md#gamedexnavrequestsearchdexnavselection).

## `DexNavEnvironment`

```csharp
public enum DexNavEnvironment
```

Where a registered DexNav species is met. The game stores it as an `ENCOUNTER_TYPE_*` value.

| Value | Number | Meaning |
|---|---|---|
| `Land` | 0 | Land encounters (`ENCOUNTER_TYPE_LAND`). |
| `Water` | 1 | Water encounters (`ENCOUNTER_TYPE_WATER`). |
| `Hidden` | 2 | Hidden encounters (`ENCOUNTER_TYPE_HIDDEN`). |

## `DexNavSelection`

```csharp
public sealed record DexNavSelection
```

The species registered for the next DexNav search, and where it's met.

### `DexNavSelection(uint, DexNavEnvironment)`

```csharp
public DexNavSelection(uint Species, DexNavEnvironment Environment)
```

Describes a selection, as [`GameDexNav.GetSelection`](#gamedexnavgetselectionguestcontext) returns it, or for
[`GameDexNav.RequestSearch`](DexNavSearch.md#gamedexnavrequestsearchdexnavselection).

| Parameter | Type | Meaning |
|---|---|---|
| `Species` | `uint` | The species, by its full-width ID. |
| `Environment` | `DexNavEnvironment` | Where it's met. |

### `DexNavSelection.Species`

```csharp
public uint Species { get; init; }
```

The species, by its full-width ID, so species above 255 work too.

Set when the object is created (`init`), read-only after that.

### `DexNavSelection.Environment`

```csharp
public DexNavEnvironment Environment { get; init; }
```

Where the species is met. The game keeps it apart from the species, rather than packed into the species' spare bits.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.DexNav`

```csharp
public GameDexNav DexNav { get; }
```

DexNav. See [`GameDexNav`](#gamedexnav).

Read-only.

**Warnings.** Getting it checks [`GameDexNav.SearchLevelRequirements`](#gamedexnavsearchlevelrequirements), until a
check passes, and throws `InvalidOperationException` naming whatever the build lacks. It throws
`InvalidDataException` if the descriptor has no valid ID for the search-level record.

## `GameDexNav`

```csharp
public sealed class GameDexNav
```

Expansion's DexNav.

Two switches control DexNav's gameplay, each off by default. Set them with
[`GameConfig.ConfigureNamed`](GameConfig.md#gameconfigconfigurenamedstring-string):

- `DEXNAV_ENABLED` switches DexNav itself on: its screen and its searches. It works only once the build's four DexNav
  bindings are set, the flags `DN_FLAG_SEARCHING` and `DN_FLAG_DETECTOR_MODE` and the vars `DN_VAR_SPECIES` and
  `DN_VAR_STEP_COUNTER`.
- `USE_DEXNAV_SEARCH_LEVELS` makes encounters use each species' search level. With it on, a species' level goes up
  by one each time the player beats or catches it in a DexNav battle, except in the Battle Frontier.

Neither switch is needed to read or write the data on this page: the search levels and the registered species can be
read and changed while the gameplay is off. Nothing here opens a screen or starts a search.

The search levels are saved with the game, and so is the registered species: it's kept in the `DN_VAR_SPECIES`
binding's slot, and the platform saves every binding slot with the game (see
[feature bindings](https://github.com/WeAreAllYokoi/eesdk/wiki/Feature-bindings)). A new game clears it.

The methods that call the game throw `ArgumentNullException` if `context` is null, and `InvalidOperationException` off
the game thread or with a context that isn't the current one. A species number must be 1 or more and below
[`SearchLevelCapacity`](#gamedexnavsearchlevelcapacityguestcontext); others throw `ArgumentOutOfRangeException`. A
game function that gives an answer the SDK doesn't expect throws `InvalidDataException`.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    uint ralts = (uint)game.Ids.Species["SPECIES_RALTS"];
    game.DexNav.SetSearchLevel(ctx, ralts, 20);
    game.DexNav.Select(ctx, ralts, DexNavEnvironment.Land);
});
```

### `GameDexNav.SearchLevelRequirements`

```csharp
public static Requirements SearchLevelRequirements { get; }
```

What the search levels need from the build: `ADMG_DexNavSearchLevelsAvailable`, the `ADMG_*DexNavSearchLevel`
functions, `ADMG_GetFeatureStateCount` and `ADMG_ResetFeatureState`, and the constant
`ADMG_FEATURE_STATE_DEXNAV_SEARCH_LEVELS`. They're checked when you get
[`ExpansionGame.DexNav`](#expansiongamedexnav).

Read-only.

### `GameDexNav.ActivationRequirements`

```csharp
public static Requirements ActivationRequirements { get; }
```

What [`IsEnabled`](#gamedexnavisenabledguestcontext) needs: the function `ADMG_DexNavEnabled`.

Read-only.

### `GameDexNav.SelectionRequirements`

```csharp
public static Requirements SelectionRequirements { get; }
```

What the registered species needs: `ADMG_DexNavSelectionAvailable`, `ADMG_GetDexNavRegisteredSpecies`,
`ADMG_GetDexNavRegisteredEnvironment` and `ADMG_SetDexNavSelection`, and the constants
`ADMG_FEATURE_STATE_DEXNAV_SELECTION` and `ENCOUNTER_TYPE_LAND`, `_WATER` and `_HIDDEN`. They're checked each time a
selection method runs.

Read-only.

### `GameDexNav.IsEnabled(GuestContext)`

```csharp
public bool IsEnabled(GuestContext context)
```

Whether DexNav is on: the `DEXNAV_ENABLED` switch is on, its four bindings are set, and the registered species can be
kept.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if DexNav is on.

**Warnings.** Throws `InvalidOperationException` if the build lacks
[`ActivationRequirements`](#gamedexnavactivationrequirements).

### `GameDexNav.SearchLevelsAvailable(GuestContext)`

```csharp
public bool SearchLevelsAvailable(GuestContext context)
```

Whether the saved record of search levels is attached. It doesn't say whether either switch is on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if the search levels can be read and written.

### `GameDexNav.SearchLevelCapacity(GuestContext)`

```csharp
public uint SearchLevelCapacity(GuestContext context)
```

How many species slots the search-level record has, once content is composed, so mods' added species count. Slot 0,
`SPECIES_NONE`, is never a search target.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the number of slots; valid species are 1 to this − 1.

### `GameDexNav.GetSearchLevel(GuestContext, uint)`

```csharp
public byte GetSearchLevel(GuestContext context, uint species)
```

A species' saved search level, whether or not `USE_DEXNAV_SEARCH_LEVELS` is on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |

**Returns:** the level, 0 to 255.

**Warnings.** Throws `InvalidOperationException` if the saved record isn't attached, or the game refuses the species.

### `GameDexNav.SetSearchLevel(GuestContext, uint, byte)`

```csharp
public void SetSearchLevel(GuestContext context, uint species, byte level)
```

Sets a species' saved search level. It doesn't switch anything on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |
| `level` | `byte` | The level, 0 to 255. |

**Warnings.** Throws `InvalidOperationException` if the saved record isn't attached, or the game refuses the species.

### `GameDexNav.IncrementSearchLevel(GuestContext, uint)`

```csharp
public void IncrementSearchLevel(GuestContext context, uint species)
```

Raises a species' saved search level by one, as the game does after a DexNav battle. A level already at 255 stays at
255.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |

**Warnings.** The same exceptions as [`SetSearchLevel`](#gamedexnavsetsearchlevelguestcontext-uint-byte).

### `GameDexNav.EffectiveSearchLevel(GuestContext, uint)`

```csharp
public byte EffectiveSearchLevel(GuestContext context, uint species)
```

The search level the game's encounters use for a species now: the saved level while `USE_DEXNAV_SEARCH_LEVELS` is on,
0 while it's off.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |

**Returns:** the level in use, 0 to 255. It's also 0 when the saved record isn't attached.

### `GameDexNav.ResetSearchLevels(GuestContext)`

```csharp
public void ResetSearchLevels(GuestContext context)
```

Clears every species' saved search level, through the game's reset of the record (`ADMG_ResetFeatureState`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Warnings.** Throws `InvalidOperationException` if the game refuses the reset.

### `GameDexNav.SelectionAvailable(GuestContext)`

```csharp
public bool SelectionAvailable(GuestContext context)
```

Whether a species can be registered: the `DN_VAR_SPECIES` binding is set and the saved record of the environment is
attached. It doesn't need DexNav to be on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if a species can be registered.

**Warnings.** Throws `InvalidOperationException` if the build lacks
[`SelectionRequirements`](#gamedexnavselectionrequirements).

### `GameDexNav.GetSelection(GuestContext)`

```csharp
public DexNavSelection? GetSelection(GuestContext context)
```

The species registered for the next search, and where it's met.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the selection, or `null` if no species is registered.

**Warnings.** Throws `InvalidOperationException` if a species can't be registered now
([`SelectionAvailable`](#gamedexnavselectionavailableguestcontext) is `false`), and `InvalidDataException` if the
registered species or environment isn't valid.

### `GameDexNav.Select(GuestContext, uint, DexNavEnvironment)`

```csharp
public void Select(GuestContext context, uint species, DexNavEnvironment environment)
```

Registers a species for the next search. It doesn't start a search or switch DexNav on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |
| `environment` | `DexNavEnvironment` | Where it's met. |

**Warnings.** Throws `ArgumentOutOfRangeException` for an `environment` that isn't a `DexNavEnvironment`, and
`NotSupportedException` if the descriptor lacks its `ENCOUNTER_TYPE_*` constant. Throws `InvalidOperationException` if
a species can't be registered now, or the game refuses it; then neither the species nor the environment changes.

### `GameDexNav.ClearSelection(GuestContext)`

```csharp
public void ClearSelection(GuestContext context)
```

Clears the registered species and sets the environment back to `Land`. A search already running, and the search
levels, aren't touched.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Warnings.** The same exceptions as [`Select`](#gamedexnavselectguestcontext-uint-dexnavenvironment).
