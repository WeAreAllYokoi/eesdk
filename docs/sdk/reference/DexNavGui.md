# DexNavGui.cs

Source: `src/EmeraldExpansion.Sdk/DexNavGui.cs`. Namespace: `EmeraldExpansion.Sdk`.

Opening the game's own DexNav screen from C#, and finding out how the player left it. The rest of DexNav is on
[DexNav.md](DexNav.md#gamedexnav).

## `DexNavGuiOpenStatus`

```csharp
public enum DexNavGuiOpenStatus
```

The game's answer when the SDK tries to open the DexNav screen (`ADMG_TryOpenDexNavGui`).

| Value | Number | Meaning |
|---|---|---|
| `Started` | 0 | The screen is set up and opening. |
| `Disabled` | 1 | The `DEXNAV_ENABLED` switch is off. |
| `MissingBindings` | 2 | One of DexNav's four flag and var bindings isn't set. |
| `MissingState` | 3 | The registered species can't be kept: its var binding or its saved record is missing. |
| `FieldBusy` | 4 | The screen can't open yet: the field isn't idle, a fade is running, a DexNav search is running, or a DexNav screen is already open. The SDK tries again at a later field boundary. |
| `AllocationFailed` | 5 | The game couldn't allocate the screen's memory. |
| `InvalidCallback` | 6 | No return callback was given. The SDK always gives one, so this would be an SDK fault. |

## `DexNavGuiRequest`

```csharp
public sealed class DexNavGuiRequest
```

A request to open the DexNav screen, as [`GameDexNav.RequestGui`](#gamedexnavrequestgui) returns it. Every property
reads its current state, from any thread.

### `DexNavGuiRequest.State`

```csharp
public DexNavGuiRequestState State { get; }
```

Where the request is in its life. See [`DexNavGuiRequestState`](#dexnavguirequeststate-1).

Read-only.

### `DexNavGuiRequest.OpenStatus`

```csharp
public DexNavGuiOpenStatus? OpenStatus { get; }
```

The game's latest answer to opening the screen, or `null` before the SDK has tried. A request that's waiting again
after `FieldBusy` keeps that status.

Read-only.

### `DexNavGuiRequest.Result`

```csharp
public DexNavGuiResult? Result { get; }
```

How the player left the screen, once it has closed, or `null` before then. See [`DexNavGuiResult`](#dexnavguiresult).

Read-only.

### `DexNavGuiRequest.SearchSelection`

```csharp
public DexNavSelection? SearchSelection { get; }
```

For `SearchSelected`, the species and environment the player chose to search for. It can differ from the species
registered for the R button. It's `null` for any other result.

Read-only.

### `DexNavGuiRequest.Failure`

```csharp
public Exception? Failure { get; }
```

Why the request was `Rejected` or `Faulted`; otherwise `null`.

Read-only.

### `DexNavGuiRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. A screen that's open closes only through the player.

**Returns:** `true` if the request was `Queued` and is now `Cancelled`.

## `DexNavGuiRequestState`

```csharp
public enum DexNavGuiRequestState
```

Where a request to open the DexNav screen is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary, including after a `FieldBusy` answer. |
| `Opening` | 1 | The SDK is asking the game to open the screen. |
| `Active` | 2 | The game accepted, and the screen is open; the player hasn't left it yet. |
| `Completed` | 3 | The player left the screen, and the SDK has returned to the field. See [`Result`](#dexnavguirequestresult). |
| `Cancelled` | 4 | Withdrawn while waiting, or dropped by a game reset, which drops open requests too. |
| `Rejected` | 5 | The game refused to open the screen, or its graphics setup failed. See [`Failure`](#dexnavguirequestfailure). |
| `Faulted` | 6 | Something threw. See `Failure`. |

## `DexNavGuiResult`

```csharp
public enum DexNavGuiResult
```

How the player left the DexNav screen.

| Value | Number | Meaning |
|---|---|---|
| `Closed` | 0 | They closed it without choosing a search. |
| `SearchSelected` | 1 | They chose a species to search for. The search itself starts afterwards in the field, and may still fail. |
| `SetupFailed` | 2 | The screen's graphics setup failed, and the game went back to the field. The request is `Rejected`. |

### `GameDexNav.GuiRequirements`

```csharp
public static Requirements GuiRequirements { get; }
```

What opening the screen needs from the build: `ADMG_TryOpenDexNavGui`, `ADMG_GetDexNavGuiResult`,
`ADMG_GetDexNavGuiExitSpecies` and `ADMG_GetDexNavGuiExitEnvironment`, `SetMainCallback2` and `CB2_ReturnToField`, the
`ADMG_DEXNAV_GUI_*` result constants, and `ENCOUNTER_TYPE_LAND`, `_WATER` and `_HIDDEN`. The field boundary's own
requirements apply too.

Read-only.

### `GameDexNav.RequestGui()`

```csharp
public DexNavGuiRequest RequestGui()
```

Opens the game's own DexNav screen at the next idle field boundary. While it's open, the game runs the screen as
usual. When the player leaves it, the game cleans up and calls back into the SDK, which records the result and returns
to the field.

A `FieldBusy` answer leaves the request waiting for a later boundary; any other refusal rejects it. You can call this
from any thread.

**Returns:** the request, `Queued`. See [`DexNavGuiRequest`](#dexnavguirequest).

**Warnings.** The first call checks [`GuiRequirements`](#gamedexnavguirequirements) and the field boundary, and
throws `InvalidOperationException` naming whatever the build lacks, or `NotSupportedException` if the field boundary
needs the API descriptor and there's none.

Some faults happen inside the field boundary work, or inside the game's call back to the SDK. Those mark the request
`Faulted` and are blamed on your mod. They are:

- asking while your mod already has a DexNav screen open;
- an answer or result the SDK doesn't know, which throws `InvalidDataException`.
