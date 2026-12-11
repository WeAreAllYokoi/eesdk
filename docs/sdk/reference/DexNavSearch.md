# DexNavSearch.cs

Source: `src/EmeraldExpansion.Sdk/DexNavSearch.cs`. Namespace: `EmeraldExpansion.Sdk`.

DexNav searches from C#: starting one, following it to its end, and reading the search and the detector. The rest of
DexNav is on [DexNav.md](DexNav.md#gamedexnav).

A **search** looks for one species near the player. The player creeps towards it, and when they reach it, the game
starts a battle. The **detector** is DexNav's other mode: with its flag set, the game counts the player's steps and can
find a hidden Pokémon by itself, which starts a hidden search. Revealing the Pokémon turns it into an ordinary search.

## `DexNavSearchRequest`

```csharp
public sealed class DexNavSearchRequest
```

A search the SDK started, followed until it ends, as [`GameDexNav.RequestSearch`](#gamedexnavrequestsearchdexnavselection)
and [`RequestRegisteredSearch`](#gamedexnavrequestregisteredsearch) return it. Every property reads its current state,
from any thread.

### `DexNavSearchRequest.State`

```csharp
public DexNavSearchRequestState State { get; }
```

Where the request is in its life. See [`DexNavSearchRequestState`](#dexnavsearchrequeststate-1).

Read-only.

### `DexNavSearchRequest.StartStatus`

```csharp
public DexNavSearchStartStatus? StartStatus { get; }
```

The game's latest answer to starting the search, or `null` before the SDK has tried. See
[`DexNavSearchStartStatus`](#dexnavsearchstartstatus).

Read-only.

### `DexNavSearchRequest.Snapshot`

```csharp
public DexNavSearchSnapshot? Snapshot { get; }
```

The search as the SDK last read it, or `null` before the search started. Once it ends, this is the final reading, with
the outcome in its [`State`](#dexnavsearchsnapshotstate).

Read-only.

### `DexNavSearchRequest.Failure`

```csharp
public Exception? Failure { get; }
```

Why the request was `Rejected` or `Faulted`; otherwise `null`. A request rejected because your mod already has a
search running has no failure, only its `StartStatus`.

Read-only.

### `DexNavSearchRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws a waiting request, or asks the game to end a running search.

A waiting request is `Cancelled` straight away. For a running search, the SDK ends it at the next idle field
boundary, through the game's own cleanup, and tries again at later boundaries until it ends. The request becomes
`Cancelled` only then.

**Returns:** `true` if the request was waiting, or if it was running and the cancellation is now queued. `false` if
it's neither, or a cancellation is already queued.

## `DexNavSearchRequestState`

```csharp
public enum DexNavSearchRequestState
```

Where a search request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary, including after a `FieldBusy` answer. |
| `Opening` | 1 | The SDK is asking the game to start the search. |
| `Active` | 2 | The search is running. |
| `Finished` | 3 | The search ended other than by cancellation. See the [`Snapshot`](#dexnavsearchrequestsnapshot)'s state for how. `EncounterReady` means the wild Pokémon was made and its battle script started, not that a battle was fought. |
| `Cancelled` | 4 | Withdrawn while waiting, ended by [`Cancel`](#dexnavsearchrequestcancel) or by the game's own cleanup, or dropped by a game reset. |
| `Rejected` | 5 | The game refused to start the search, or your mod already has one running. See [`StartStatus`](#dexnavsearchrequeststartstatus). |
| `Faulted` | 6 | Something threw. See [`Failure`](#dexnavsearchrequestfailure). |

## `DexNavSearchSnapshot`

```csharp
public sealed record DexNavSearchSnapshot
```

A reading of the game's DexNav search, as [`GameDexNav.SearchSnapshot`](#gamedexnavsearchsnapshotguestcontext)
returns it. The values that describe a running search are 0, or `null`, when no search is running.

### `DexNavSearchSnapshot(DexNavSearchState, uint, DexNavEnvironment?, uint, int, int, uint, uint, bool, uint)`

```csharp
public DexNavSearchSnapshot(DexNavSearchState State, uint Species, DexNavEnvironment? Environment, uint Proximity, int TileX, int TileY, uint ElapsedFrames, uint SearchLevel, bool HiddenSearch, uint MovementCount)
```

Describes a reading. The SDK makes these from the game; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `State` | `DexNavSearchState` | The running search's state, or the last search's outcome. |
| `Species` | `uint` | The species searched for. |
| `Environment` | `DexNavEnvironment?` | Where it's met. |
| `Proximity` | `uint` | How far the player is from it. |
| `TileX` | `int` | Its column in the map grid. |
| `TileY` | `int` | Its row in the map grid. |
| `ElapsedFrames` | `uint` | How long the search has run. |
| `SearchLevel` | `uint` | The species' search level used. |
| `HiddenSearch` | `bool` | Whether it's a hidden search. |
| `MovementCount` | `uint` | How many times the Pokémon has moved. |

### `DexNavSearchSnapshot.State`

```csharp
public DexNavSearchState State { get; init; }
```

`Tracking` or `Hidden` while a search runs; otherwise how the last search ended, or `Idle` if none has run. See
[`DexNavSearchState`](#dexnavsearchstate).

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.Species`

```csharp
public uint Species { get; init; }
```

The species searched for, by its full-width ID, or 0 with no search running.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.Environment`

```csharp
public DexNavEnvironment? Environment { get; init; }
```

Where the species is met, or `null` with no search running.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.Proximity`

```csharp
public uint Proximity { get; init; }
```

How far the player is from the Pokémon, in tiles across plus tiles down. The search ends when the player gets too far
away, and reaching 0 starts the battle.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.TileX`

```csharp
public int TileX { get; init; }
```

The column of the Pokémon's tile in the game's map grid, which is the map's own column plus 7 (`MAP_OFFSET`).

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.TileY`

```csharp
public int TileY { get; init; }
```

The row of the Pokémon's tile in the game's map grid, which is the map's own row plus 7 (`MAP_OFFSET`).

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.ElapsedFrames`

```csharp
public uint ElapsedFrames { get; init; }
```

How many frames the search has run. Once it's over
[`SearchTimeoutSeconds`](#gamedexnavsearchtimeoutsecondsguestcontext) × 60, the search times out.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.SearchLevel`

```csharp
public uint SearchLevel { get; init; }
```

The species' search level the search uses.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.HiddenSearch`

```csharp
public bool HiddenSearch { get; init; }
```

Whether it's a hidden search: one the detector started, whose Pokémon hasn't been revealed yet.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.MovementCount`

```csharp
public uint MovementCount { get; init; }
```

How many times the Pokémon has moved to a new spot during the search.

Set when the object is created (`init`), read-only after that.

### `DexNavSearchSnapshot.IsActive`

```csharp
public bool IsActive { get; }
```

Whether a search is running: [`State`](#dexnavsearchsnapshotstate) is `Tracking` or `Hidden`.

Read-only.

## `DexNavSearchStartStatus`

```csharp
public enum DexNavSearchStartStatus
```

The game's answer to starting a search (`ADMG_TryStartDexNavSearch`). The SDK matches it by the build's
`ADMG_DEXNAV_START_*` constants, whose numbers differ from these.

| Value | Number | Meaning |
|---|---|---|
| `Started` | 0 | The search is running. |
| `Disabled` | 1 | The `DEXNAV_ENABLED` switch is off. |
| `MissingBindings` | 2 | One of DexNav's four flag and var bindings isn't set. |
| `MissingState` | 3 | The registered species can't be kept: its var binding or its saved record is missing. |
| `FieldBusy` | 4 | The field isn't idle, a fade is running, or a DexNav screen is open. The SDK tries again at a later field boundary. |
| `AlreadySearching` | 5 | A search is already running, whoever started it, or your mod already has one running. |
| `InvalidSpecies` | 6 | The species is `SPECIES_NONE` or not a species of this build. |
| `InvalidEnvironment` | 7 | The environment isn't land, water or hidden. |
| `AllocationFailed` | 8 | The game couldn't allocate the search's memory. |
| `TooDark` | 9 | The area is too dark: it needs Flash. |
| `NotFound` | 10 | The species can't be found here. |

## `DexNavSearchState`

```csharp
public enum DexNavSearchState
```

A search's state while it runs, or how the last one ended. The SDK matches it by the build's `ADMG_DEXNAV_SEARCH_*`
constants.

| Value | Number | Meaning |
|---|---|---|
| `Idle` | 0 | No search has run since the game started. |
| `Tracking` | 1 | An ordinary search is running. |
| `Hidden` | 2 | A hidden search, started by the detector, is running. |
| `Cancelled` | 3 | The search was ended without a more specific outcome, as [`Cancel`](#dexnavsearchrequestcancel) ends it. |
| `TimedOut` | 4 | The player took longer than the timeout. |
| `LostSignal` | 5 | The player went too far away. |
| `MovedTooFast` | 6 | The player walked instead of creeping when close, or ran or biked when very close. |
| `EncounterReady` | 7 | The player reached the Pokémon: it was made, and its battle script started. |
| `NotFound` | 8 | The species couldn't be found, at the start or when it moved. |
| `TooDark` | 9 | The search couldn't start: the area is too dark. |
| `AllocationFailed` | 10 | The search couldn't start: the game ran out of memory. |
| `MapChanged` | 11 | The player left the map. |
| `Disabled` | 12 | DexNav was switched off while the search ran. |

An ordinary search that ends by `TimedOut`, `LostSignal`, `MovedTooFast` or a later `NotFound` runs the game's message
script for it. A hidden search ends without one, except when the player runs or bikes very close.

### `GameDexNav.SearchRequirements`

```csharp
public static Requirements SearchRequirements { get; }
```

What searches and the detector need from the build: `ADMG_TryStartDexNavSearch`,
`ADMG_TryStartRegisteredDexNavSearch`, `ADMG_ReadDexNavSearch`, `ADMG_CancelDexNavSearch`, the detector and step
functions, the members of `ADMG_DexNavSearchSnapshot`, the `ADMG_DEXNAV_SEARCH_*` and `ADMG_DEXNAV_START_*`
constants, and `ENCOUNTER_TYPE_LAND`, `_WATER` and `_HIDDEN`. Each method on this page checks them, and throws
`InvalidOperationException` naming whatever the build lacks.

Read-only.

### `GameDexNav.SearchSnapshot(GuestContext)`

```csharp
public DexNavSearchSnapshot SearchSnapshot(GuestContext context)
```

Reads the game's search now. It starts nothing and switches nothing on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the reading. See [`DexNavSearchSnapshot`](#dexnavsearchsnapshot).

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one. The other methods here
that take a context throw these too. A state the SDK doesn't know throws `InvalidOperationException`.

### `GameDexNav.SearchTimeoutSeconds(GuestContext)`

```csharp
public uint SearchTimeoutSeconds(GuestContext context)
```

How many seconds a search may run before it times out: the `DEXNAV_TIMEOUT` option as it's set now. The game decides
when that time is up, counting frames.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the timeout in seconds.

**Warnings.** Throws what [`GameConfig.Current`](GameConfig.md#gameconfigcurrentguestcontext-string) throws for the
option.

### `GameDexNav.DetectorEnabled(GuestContext)`

```csharp
public bool DetectorEnabled(GuestContext context)
```

Whether the detector is on: the `DN_FLAG_DETECTOR_MODE` flag.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if the flag is set.

**Warnings.** Throws `InvalidDataException` if the flag's binding isn't set.

### `GameDexNav.SetDetectorEnabled(GuestContext, bool)`

```csharp
public void SetDetectorEnabled(GuestContext context, bool enabled)
```

Sets or clears the detector's flag. It doesn't switch DexNav on or scan.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `enabled` | `bool` | `true` to set the flag, `false` to clear it. |

**Warnings.** Throws `InvalidOperationException` if the flag's binding isn't set.

### `GameDexNav.DetectorSteps(GuestContext)`

```csharp
public uint DetectorSteps(GuestContext context)
```

The detector's step count: the `DN_VAR_STEP_COUNTER` var. The game resets it when the player enters a new map.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the count.

**Warnings.** Throws `InvalidOperationException` if the var's binding isn't set.

### `GameDexNav.AdvanceSearchStep(GuestContext)`

```csharp
public bool AdvanceSearchStep(GuestContext context)
```

Runs the game's own step of the running search, as a player step does, at an idle field.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |

**Returns:** `true` if the step started one of the game's scripts, such as the battle or a message; `false`
otherwise, including when the field isn't idle.

**Warnings.** The player's own steps already run this step. Calling it for a step the player took counts that step
twice.

### `GameDexNav.AdvanceDetectorStep(GuestContext)`

```csharp
public bool AdvanceDetectorStep(GuestContext context)
```

Runs one of the detector's steps, as a player step does, at an idle field. It may find a hidden Pokémon and start a
hidden search.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |

**Returns:** `true` if the step found a hidden Pokémon; `false` otherwise, including when the field isn't idle.

**Warnings.** As for [`AdvanceSearchStep`](#gamedexnavadvancesearchstepguestcontext), don't call it for a step the
player took.

### `GameDexNav.RequestSearch(DexNavSelection)`

```csharp
public DexNavSearchRequest RequestSearch(DexNavSelection selection)
```

Starts a search for a species at the next idle field boundary, and follows it to its end. The registered species
doesn't change.

The SDK reads the search once a frame while it runs. A `FieldBusy` answer leaves the request waiting for a later
boundary; any other refusal rejects it. You can call this from any thread.

| Parameter | Type | Meaning |
|---|---|---|
| `selection` | `DexNavSelection` | The species and where it's met. |

**Returns:** the request, `Queued`. See [`DexNavSearchRequest`](#dexnavsearchrequest).

**Warnings.** Throws `ArgumentNullException` if `selection` is null, `ArgumentOutOfRangeException` for an environment
that isn't a `DexNavEnvironment`, and `NotSupportedException` if the descriptor lacks its `ENCOUNTER_TYPE_*`
constant. The first request checks [`SearchRequirements`](#gamedexnavsearchrequirements) and the field boundary, and
throws `InvalidOperationException` naming whatever the build lacks, or `NotSupportedException` if the field boundary
needs the API descriptor and there's none. A fault while starting or reading the search marks the request `Faulted`
and is blamed on your mod.

### `GameDexNav.RequestRegisteredSearch()`

```csharp
public DexNavSearchRequest RequestRegisteredSearch()
```

Starts a search for the registered species, as read when the request reaches its field boundary, and follows it to
its end, as [`RequestSearch`](#gamedexnavrequestsearchdexnavselection) does.

**Returns:** the request, `Queued`. With no species registered, it ends `Rejected` with `InvalidSpecies`.

**Warnings.** The same as `RequestSearch`, apart from the argument checks.
