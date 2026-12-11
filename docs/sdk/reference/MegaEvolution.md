# MegaEvolution.cs

Source: `src/EmeraldExpansion.Sdk/MegaEvolution.cs`. Namespace: `EmeraldExpansion.Sdk`.

Mega Evolution through the battle's own workflow: asking whether a battler can Mega Evolve, and asking the battle to
Mega Evolve it. Get it from [`ExpansionGame.MegaEvolution`](#expansiongamemegaevolution).

It's the Mega Evolution part of [`GameBattleGimmicks`](BattleGimmicks.md#gamebattlegimmicks), with its own types:
both share one request slot per battler, one turn-start event, and the same workflow. That workflow, how a request
joins a move choice and when it's checked again, is described there.

### `ExpansionGame.MegaEvolution`

```csharp
public GameMegaEvolution MegaEvolution { get; }
```

Mega Evolution queries and requests. See [`GameMegaEvolution`](#gamemegaevolution). Getting it checks nothing; each
query, request and subscription checks [`GameMegaEvolution.Requirements`](#gamemegaevolutionrequirements) itself.

Read-only.

## `GameMegaEvolution`

```csharp
public sealed class GameMegaEvolution
```

Mega Evolution for mods.

[`Query`](#gamemegaevolutionqueryguestcontext-int) asks the battle's rules (`CanActivateGimmick`, which calls
`CanMegaEvolve`). [`Request`](#gamemegaevolutionrequestguestcontext-int) joins the battler's move choice the way the
player's trigger does: the move choice returned to the battle engine carries `RET_GIMMICK`, the engine records it and
marks the battler, and `TryActivateGimmick` runs `ActivateMegaEvolution` and its battle script before moves. The
result arrives in the [`MegaEvolutionRequest`](#megaevolutionrequest).

Call these from a callback the battle runs: a behaviour provider,
[`SelectionStarted`](#gamemegaevolutionselectionstarted), or a hook on a battle function. Field boundary work isn't
one. A request made during a turn's move selection covers that selection; one made at another time covers the next
turn's.

**Example:**

```csharp
var mega = game.MegaEvolution;
mega.SelectionStarted += ctx =>
{
    // The opponent's left battler Mega Evolves when it can
    if (mega.Query(ctx, 1).IsEligible)
        mega.Request(ctx, 1);
};
```

### `GameMegaEvolution.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What Mega Evolution needs from the build: the battle functions it calls and hooks (`CanActivateGimmick`,
`AssignUsableGimmicks`, `TryActivateGimmick`, `BtlController_EmitTwoReturnValues`, `SetFinalChosenTarget`,
`FreeBattleResources` and others), the battle globals it reads, the battle members it reads (`Main.inBattle` and
`BattleStruct.gimmick` among them), and constants such as `GIMMICK_MEGA`, `RET_GIMMICK`, the Mega Evolution form-change
triggers, the player's battler positions and `ITEM_MEGA_RING`. It's also
[`GameBattleGimmicks.Requirements`](BattleGimmicks.md#gamebattlegimmicksrequirements).

Read-only.

### `GameMegaEvolution.SelectionStarted`

```csharp
public event Action<GuestContext>? SelectionStarted
```

The start of each turn's move selection: once the battle has decided which mechanic each battler may use
(`AssignUsableGimmicks` returned), and before any battler chooses. It's the place to query and request for the turn.
It's the same event as [`GameBattleGimmicks.SelectionStarted`](BattleGimmicks.md#gamebattlegimmicksselectionstarted),
with the same warnings.

**When it fires:** once a turn, on the game thread, inside the battle.

**Warnings.** Subscribing installs the SDK's battle hooks if they aren't installed yet, and throws
`InvalidOperationException` on a build that lacks [`Requirements`](#gamemegaevolutionrequirements). Subscribers stay
through a game reset, because mods don't load again after a reset.

### `GameMegaEvolution.Query(GuestContext, int)`

```csharp
public MegaEvolutionEligibility Query(GuestContext context, int battler)
```

Asks the battle's rules whether a battler can Mega Evolve now. Nothing changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The context of a callback the battle runs. |
| `battler` | `int` | The battler. |

**Returns:** the answer. See [`MegaEvolutionEligibility`](#megaevolutioneligibility). A query never reports
`UnsupportedBattle` or `AlreadyRequested`: those are about whether a request would be accepted.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` if the build lacks
`Requirements`.

### `GameMegaEvolution.Request(GuestContext, int)`

```csharp
public MegaEvolutionRequest Request(GuestContext context, int battler)
```

Asks the battle to Mega Evolve a battler with its next move choice. The rules are checked now, and again at the move
choice, unless the player pressed the trigger themselves; see
[`GameBattleGimmicks.Request`](BattleGimmicks.md#gamebattlegimmicksrequestguestcontext-int-battlegimmick-int).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The context of a callback the battle runs. |
| `battler` | `int` | The battler. |

**Returns:** the request: `Pending` if it was accepted, or `Refused` with the reason. A refused request doesn't take
the battler's slot.

**Warnings.** The same exceptions as [`Query`](#gamemegaevolutionqueryguestcontext-int). It installs the SDK's battle
hooks too, as subscribing to `SelectionStarted` does.

## `MegaEvolutionEligibility`

```csharp
public sealed record MegaEvolutionEligibility
```

Whether a battler can Mega Evolve now, as [`GameMegaEvolution.Query`](#gamemegaevolutionqueryguestcontext-int)
returns it.

### `MegaEvolutionEligibility(int, MegaEvolutionStatus, uint, uint)`

```csharp
public MegaEvolutionEligibility(int Battler, MegaEvolutionStatus Status, uint Species, uint TargetSpecies)
```

Describes a result. `Query` makes these from the battle's rules; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Battler` | `int` | The battler asked about. |
| `Status` | `MegaEvolutionStatus` | The answer. |
| `Species` | `uint` | The battler's species now. |
| `TargetSpecies` | `uint` | The species it would Mega Evolve into. |

### `MegaEvolutionEligibility.Battler`

```csharp
public int Battler { get; init; }
```

The battler asked about.

Set when the object is created (`init`), read-only after that.

### `MegaEvolutionEligibility.Status`

```csharp
public MegaEvolutionStatus Status { get; init; }
```

The answer. See [`MegaEvolutionStatus`](#megaevolutionstatus).

Set when the object is created (`init`), read-only after that.

### `MegaEvolutionEligibility.Species`

```csharp
public uint Species { get; init; }
```

The battler's species now. It's 0 when there's no battle, the battler doesn't exist, or its position is empty or
fainted.

Set when the object is created (`init`), read-only after that.

### `MegaEvolutionEligibility.TargetSpecies`

```csharp
public uint TargetSpecies { get; init; }
```

The species the battler would Mega Evolve into: by its held Mega Stone first, then by a move it knows, as Rayquaza
does with Dragon Ascent. It's the battler's own species when it has no Mega form, and 0 in the same cases as
[`Species`](#megaevolutioneligibilityspecies).

Set when the object is created (`init`), read-only after that.

### `MegaEvolutionEligibility.IsEligible`

```csharp
public bool IsEligible { get; }
```

Whether the battler can Mega Evolve now: [`Status`](#megaevolutioneligibilitystatus) is `Eligible`.

Read-only.

## `MegaEvolutionRequest`

```csharp
public sealed class MegaEvolutionRequest
```

A request to Mega Evolve a battler, as [`GameMegaEvolution.Request`](#gamemegaevolutionrequestguestcontext-int)
returns it. It covers the battler's move choice in the turn being selected, or in the next turn when no selection is
running. Read it from any callback. The battle changes it on the game thread, and
[`Cancel`](#megaevolutionrequestcancel) on the thread that calls it.

### `MegaEvolutionRequest.Battler`

```csharp
public int Battler { get; }
```

The battler the request is for.

Read-only.

### `MegaEvolutionRequest.State`

```csharp
public MegaRequestState State { get; }
```

Where the request is. See [`MegaRequestState`](#megarequeststate).

Read-only. The SDK sets it.

### `MegaEvolutionRequest.Reason`

```csharp
public MegaEvolutionStatus Reason { get; }
```

For a `Refused` request, the rule that refused it; otherwise `Eligible`.

Read-only. The SDK sets it.

### `MegaEvolutionRequest.Cancellation`

```csharp
public MegaRequestCancellation Cancellation { get; }
```

For a `Cancelled` request, why; otherwise `None`. See [`MegaRequestCancellation`](#megarequestcancellation).

Read-only. The SDK sets it.

### `MegaEvolutionRequest.ResultSpecies`

```csharp
public uint ResultSpecies { get; }
```

For a `Completed` request, the battler's species just after it Mega Evolved; otherwise 0.

Read-only. The SDK sets it.

### `MegaEvolutionRequest.IsOpen`

```csharp
public bool IsOpen { get; }
```

Whether the request is still `Pending` or `Submitted`.

Read-only.

### `MegaEvolutionRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's pending, freeing the battler for another one. Once it's submitted, it belongs to the
battle's own move choice and can't be taken back.

**Returns:** `true` if the request was pending and is now cancelled as `Withdrawn`.

## `MegaEvolutionStatus`

```csharp
public enum MegaEvolutionStatus
```

What the battle's own rules say about Mega Evolution for a battler. It's the same list as
[`BattleGimmickStatus`](BattleGimmicks.md#battlegimmickstatus), whose table gives each reason in full; for Mega
Evolution, these apply:

| Value | Number | Meaning |
|---|---|---|
| `Eligible` | 0 | The rules allow it (`CanActivateGimmick` with `GIMMICK_MEGA`). |
| `NotInBattle` | 1 | There's no battle to check. |
| `InvalidBattler` | 2 | The battler index isn't one of this battle's battlers. |
| `BattlerNotActive` | 3 | The position is empty, or its Pokémon has fainted. |
| `UnsupportedBattle` | 4 | Requests aren't taken in link or recorded battles. |
| `MissingKeyItem` | 5 | The player's battler needs the Mega Ring in the bag. |
| `AlreadyUsedByTrainer` | 6 | The trainer has already Mega Evolved this battle, or a partner from the same trainer is set to this turn. |
| `OtherGimmickActive` | 7 | The battler is already under a mechanic, such as Dynamax or Terastallization. |
| `NoMegaForm` | 8 | The species has no Mega form for its held item or its moves. |
| `BlockedByBattleState` | 9 | Another rule stops it, such as Sky Drop or a held Z-Crystal, or Mega Evolution isn't this turn's usable mechanic for the battler. |
| `AlreadyRequested` | 10 | The battler already carries an open request, from any mod and for any mechanic. |
| `NoCompatibleMove` | 11 | A Z-Move problem; never reported for Mega Evolution. |
| `NoGigantamaxForm` | 12 | A Gigantamax problem; never reported for Mega Evolution. |

## `MegaRequestCancellation`

```csharp
public enum MegaRequestCancellation
```

Why a request ended without completing.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | Not cancelled. |
| `Withdrawn` | 1 | The mod called [`Cancel`](#megaevolutionrequestcancel) while the request was pending. |
| `NotSelected` | 2 | The battler made no move choice the request could join this turn: it switched out, used an item or ran, or its move was forced. |
| `NotActivated` | 3 | The request joined a move choice, but the next turn's selection started before the battler Mega Evolved: it couldn't move, fainted, or its partner cancelled the choice. |
| `BattleEnded` | 4 | The battle ended, or the game was reset, while the request was open. |

## `MegaRequestState`

```csharp
public enum MegaRequestState
```

Where a Mega Evolution request is in the battle's own workflow.

| Value | Number | Meaning |
|---|---|---|
| `Pending` | 0 | Accepted; the battler hasn't chosen its move yet. |
| `Submitted` | 1 | Attached to the battler's move choice (`RET_GIMMICK`), which the battle recorded. It hasn't Mega Evolved yet. |
| `Completed` | 2 | The battle Mega Evolved the battler; [`ResultSpecies`](#megaevolutionrequestresultspecies) is its new species. |
| `Refused` | 3 | The rules refused it, when it was made or at the move choice; [`Reason`](#megaevolutionrequestreason) says why. |
| `Cancelled` | 4 | It ended without Mega Evolving; [`Cancellation`](#megaevolutionrequestcancellation) says why. |
