# Summary.cs

Source: `src/EmeraldExpansion.Sdk/Summary.cs`. Namespace: `EmeraldExpansion.Sdk`.

The game's Pokémon summary screen, opened from C# for the player's party or for a Pokémon in the PC. Get it from
[`ExpansionGame.Summary`](#expansiongamesummary).

### `ExpansionGame.Summary`

```csharp
public GameSummary Summary { get; }
```

Summary screen requests. See [`GameSummary`](#gamesummary).

Read-only.

**Warnings.** Getting it checks [`GameSummary.Requirements`](#gamesummaryrequirements), the field boundary and the
[party](ExpansionGame.World.md#expansiongameparty), until a check passes. It throws `InvalidOperationException` naming
whatever the build lacks, and `NotSupportedException` if the field boundary needs the build's API descriptor and there's
none.

## `GameSummary`

```csharp
public sealed class GameSummary
```

Requests for the game's own summary screen. Each one opens at an idle field boundary: it waits while a script, a
battle, a menu or locked controls hold the field. When the player closes the screen, the SDK returns to the field and
finishes the request. Your mod has one summary open at a time.

**Example:**

```csharp
// Show the lead Pokémon's summary, without letting the player reorder its moves
var request = game.Summary.RequestParty(initialSlot: 0, allowMoveReordering: false);
// later, once request.State is Completed:
mod.Log.Info($"The player last looked at slot {request.LastViewedPartySlot}");
```

### `GameSummary.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What summary requests need from the build: `ShowPokemonSummaryScreen`, `SetMainCallback2` and `CB2_ReturnToField`; the
symbol `gLastViewedMonIndex`; and the constants `SUMMARY_MODE_NORMAL` and `SUMMARY_MODE_LOCK_MOVES`. A stored Pokémon's
summary also needs `GetBoxedMonPtr`, `GetBoxMonData2`, `gInitialSummaryScreenCallback`, `gSpecialVar_MonBoxId`,
`gSpecialVar_MonBoxPos`, `SUMMARY_MODE_BOX`, `MON_DATA_SPECIES`, `PC_MON_CHOSEN`, `TOTAL_BOXES_COUNT` and `IN_BOX_COUNT`,
and those are in the list too. They're checked when you get [`ExpansionGame.Summary`](#expansiongamesummary).

Read-only.

### `GameSummary.RequestParty(int, bool)`

```csharp
public SummaryRequest RequestParty(int initialSlot = 0, bool allowMoveReordering = true)
```

Opens the summary of the player's party at the next idle field boundary, as the party menu does, starting at a slot.
The player can page through the whole party. You can call this from any thread.

| Parameter | Type | Meaning |
|---|---|---|
| `initialSlot` | `int` | The party slot it opens at, from 0. |
| `allowMoveReordering` | `bool` | Whether the player can reorder moves (`SUMMARY_MODE_NORMAL`) or not (`SUMMARY_MODE_LOCK_MOVES`). |

**Returns:** the request, `Queued`. See [`SummaryRequest`](#summaryrequest).

**Default:** `initialSlot` is 0, and `allowMoveReordering` is `true`.

**Warnings.**

- Throws `ArgumentOutOfRangeException` for a slot outside the party's capacity.
- The request is `Rejected` if the party has no Pokémon in that slot when it opens.
- A request made while your mod's summary is open waits until it closes, because the field isn't idle until then. If
  the SDK never saw the earlier one close, the new request is marked `Faulted` inside the field boundary work, which is
  blamed on your mod.

### `GameSummary.RequestBox(int, int)`

```csharp
public SummaryRequest RequestBox(int box, int position)
```

Opens the summary of a Pokémon in the PC at the next idle field boundary, as the PC opens it (`SUMMARY_MODE_BOX`): the
player can page through the box's other Pokémon. You can call this from any thread.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box, from 0. |
| `position` | `int` | The position in the box, from 0. |

**Returns:** the request, `Queued`.

**Warnings.**

- Throws `ArgumentOutOfRangeException` for a box or position the PC doesn't have.
- The request is `Rejected` when it opens if the position is empty, or if another summary's return is still pending:
  the summary screen keeps the first caller's return.
- A second request waits as for [`RequestParty`](#gamesummaryrequestpartyint-bool). A build without the names
  [`Requirements`](#gamesummaryrequirements) doesn't check throws here or inside the field boundary work.

## `SummaryRequest`

```csharp
public sealed class SummaryRequest
```

A summary screen request, as [`GameSummary`](#gamesummary) returns it. The screen's own close finishes it. Every
property reads its current state, from any thread.

### `SummaryRequest.State`

```csharp
public SummaryRequestState State { get; }
```

Where the request is. See [`SummaryRequestState`](#summaryrequeststate-1).

Read-only.

### `SummaryRequest.LastViewedPartySlot`

```csharp
public int? LastViewedPartySlot { get; }
```

Once the request is `Completed`, the Pokémon the player was looking at when they closed the screen: a party slot for
[`RequestParty`](#gamesummaryrequestpartyint-bool), or a position in the box for
[`RequestBox`](#gamesummaryrequestboxint-int). It's `null` before then.

Read-only.

### `SummaryRequest.Failure`

```csharp
public Exception? Failure { get; }
```

For a `Rejected` request, why; for a `Faulted` one, what was thrown; otherwise `null`.

Read-only.

### `SummaryRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. An open screen closes only through the player.

**Returns:** `true` if it was `Queued` and is now `Cancelled`.

## `SummaryRequestState`

```csharp
public enum SummaryRequestState
```

Where a summary request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary. |
| `Active` | 1 | The screen has opened and hasn't closed. |
| `Completed` | 2 | The player closed the screen, and the SDK returned to the field. |
| `Cancelled` | 3 | Withdrawn while waiting, or dropped by a game reset. |
| `Rejected` | 4 | It couldn't open: the slot or position was empty, or another summary's return was pending. See [`Failure`](#summaryrequestfailure). |
| `Faulted` | 5 | Opening or returning failed. See [`Failure`](#summaryrequestfailure). |
