# BattleGimmicks.cs

Source: `src/EmeraldExpansion.Sdk/BattleGimmicks.cs`. Namespace: `EmeraldExpansion.Sdk`.

The battle mechanics a battler can use, such as Mega Evolution, Z-Moves, Dynamax and Terastallization: asking whether
one is allowed, and asking the battle to use one. Get them from [`ExpansionGame.BattleGimmicks`](#expansiongamebattlegimmicks).

## `BattleGimmick`

```csharp
public enum BattleGimmick
```

A battle mechanic. Gigantamax shares Dynamax's turn selection.

| Value | Number | Meaning |
|---|---|---|
| `MegaEvolution` | 0 | Mega Evolution, `GIMMICK_MEGA`. The battler takes the form its held Mega Stone unlocks; some species, such as Rayquaza, Mega Evolve through a move they know instead. |
| `UltraBurst` | 1 | Ultra Burst, `GIMMICK_ULTRA_BURST`. The battler changes into the form its `FORM_CHANGE_BATTLE_ULTRA_BURST` row names. |
| `ZMove` | 2 | A Z-Move, `GIMMICK_Z_MOVE`. It upgrades one move, so a request names the move slot; the battle uses whatever Z-Move `GetUsableZMove` gives for the move in that slot. |
| `Dynamax` | 3 | Dynamax, `GIMMICK_DYNAMAX`. A battler with a Gigantamax form may take it at the same time, and a Dynamax request counts as completed either way. |
| `Gigantamax` | 4 | Gigantamax. The battle doesn't offer it as a choice of its own: it's a Dynamax that ends in the Gigantamax form. Ask for it when that form is what you need, because the request completes only if the battler really Gigantamaxed (`IsGigantamaxed`). |
| `Terastallization` | 5 | Terastallization, `GIMMICK_TERA`. The battler takes on its Tera type. |
| `PrimalReversion` | 6 | Primal Reversion. Nobody chooses it: the battle tries it on its own when the battler switches in (`TryPrimalReversion`). So a mod can query it and watch for it ([`ObservePrimalReversion`](#gamebattlegimmicksobserveprimalreversionguestcontext-int)), but not request it. |

## `BattleGimmickCancellation`

```csharp
public enum BattleGimmickCancellation
```

Why an open request ended without completing.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | Not cancelled. Completed and refused requests report this too. |
| `Withdrawn` | 1 | The mod called [`BattleGimmickRequest.Cancel`](#battlegimmickrequestcancel) while the request was still pending. |
| `NotSelected` | 2 | The request covered a whole turn's move selection, but the battler never made a move choice it could join, usually because it switched out, used an item or ran. Primal Reversion observations never end this way. |
| `NotActivated` | 3 | The request joined a move choice, but the next turn's selection started before the mechanic happened. Primal Reversion observations never end this way. |
| `BattleEnded` | 4 | The battle ended (`FreeBattleResources`), or the game was reset, while the request was still open. |

## `BattleGimmickEligibility`

```csharp
public sealed record BattleGimmickEligibility
```

What the battle's rules say about one battler and one mechanic, as [`GameBattleGimmicks.Query`](#gamebattlegimmicksqueryguestcontext-int-battlegimmick-int)
returns it.

### `BattleGimmickEligibility(BattleGimmick, int, BattleGimmickStatus, uint, uint, uint, uint)`

```csharp
public BattleGimmickEligibility(BattleGimmick Gimmick, int Battler, BattleGimmickStatus Status, uint Species, uint TargetSpecies, uint ResultMove, uint TargetType)
```

Describes a result. [`GameBattleGimmicks.Query`](#gamebattlegimmicksqueryguestcontext-int-battlegimmick-int) makes
these from the battle's rules; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Gimmick` | `BattleGimmick` | The mechanic asked about. |
| `Battler` | `int` | The battler asked about. |
| `Status` | `BattleGimmickStatus` | The answer. |
| `Species` | `uint` | The battler's species now. |
| `TargetSpecies` | `uint` | The species the mechanic would change it into. |
| `ResultMove` | `uint` | For an eligible Z-Move, the Z-Move. |
| `TargetType` | `uint` | For eligible Terastallization, the Tera type. |

### `BattleGimmickEligibility.Gimmick`

```csharp
public BattleGimmick Gimmick { get; init; }
```

The mechanic asked about.

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.Battler`

```csharp
public int Battler { get; init; }
```

The battler asked about.

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.Status`

```csharp
public BattleGimmickStatus Status { get; init; }
```

The answer. See [`BattleGimmickStatus`](#battlegimmickstatus).

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.Species`

```csharp
public uint Species { get; init; }
```

The battler's species now. It's 0 when there's no battle, the battler doesn't exist, or its position is empty or
fainted.

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.TargetSpecies`

```csharp
public uint TargetSpecies { get; init; }
```

The species the mechanic's form change would turn the battler into, or the battler's own species when it wouldn't
change. It's 0 in the same cases as [`Species`](#battlegimmickeligibilityspecies).

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.ResultMove`

```csharp
public uint ResultMove { get; init; }
```

For an eligible Z-Move, the Z-Move that `GetUsableZMove` gives for the move in the slot asked about. 0 otherwise.

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.TargetType`

```csharp
public uint TargetType { get; init; }
```

For eligible Terastallization, the battler's Tera type (`GetBattlerTeraType`). 0 otherwise.

Set when the object is created (`init`), read-only after that.

### `BattleGimmickEligibility.IsEligible`

```csharp
public bool IsEligible { get; }
```

Whether the rules allow the mechanic now: [`Status`](#battlegimmickeligibilitystatus) is `Eligible`.

Read-only.

## `BattleGimmickRequest`

```csharp
public sealed class BattleGimmickRequest
```

A mod's request that a battler use a mechanic, or a watch on a Primal Reversion, as
[`GameBattleGimmicks.Request`](#gamebattlegimmicksrequestguestcontext-int-battlegimmick-int) and
[`ObservePrimalReversion`](#gamebattlegimmicksobserveprimalreversionguestcontext-int) return it. It uses the same
per-battler slot as a [`MegaEvolutionRequest`](MegaEvolution.md#megaevolutionrequest). Every property reads the
request's current state.

### `BattleGimmickRequest.Gimmick`

```csharp
public BattleGimmick Gimmick { get; }
```

The mechanic requested.

Read-only.

### `BattleGimmickRequest.Battler`

```csharp
public int Battler { get; }
```

The battler the request is for.

Read-only.

### `BattleGimmickRequest.MoveSlot`

```csharp
public int MoveSlot { get; }
```

The move slot the request named, 0 to 3. Only Z-Moves use it.

Read-only.

### `BattleGimmickRequest.State`

```csharp
public BattleGimmickRequestState State { get; }
```

Where the request is in its life. See [`BattleGimmickRequestState`](#battlegimmickrequeststate-1). `Submitted` isn't
completion: the mechanic hasn't happened yet.

Read-only.

### `BattleGimmickRequest.Reason`

```csharp
public BattleGimmickStatus Reason { get; }
```

Why the request was refused. A request that wasn't refused reports `Eligible`.

Read-only.

### `BattleGimmickRequest.Cancellation`

```csharp
public BattleGimmickCancellation Cancellation { get; }
```

Why the request was cancelled. A request that wasn't cancelled reports `None`.

Read-only.

### `BattleGimmickRequest.ResultSpecies`

```csharp
public uint ResultSpecies { get; }
```

For a completed request, the battler's species just after the mechanic happened; 0 otherwise. A Z-Move doesn't change
the species, so it reports the one the battler already had.

Read-only.

### `BattleGimmickRequest.ResultMove`

```csharp
public uint ResultMove { get; }
```

For a Z-Move request, once it's submitted: the Z-Move `GetUsableZMove` gives for the move in the requested slot
([`MoveSlot`](#battlegimmickrequestmoveslot)). 0 for other requests.

If the player pressed the Z trigger themselves on another slot, the request is submitted with that choice, and the
battler uses that slot's Z-Move, which this doesn't report.

Read-only.

### `BattleGimmickRequest.ResultType`

```csharp
public uint ResultType { get; }
```

For Terastallization, once it's happened, the battler's Tera type. 0 for other requests.

Read-only.

### `BattleGimmickRequest.IsOpen`

```csharp
public bool IsOpen { get; }
```

Whether the request is still `Pending` or `Submitted`.

Read-only.

### `BattleGimmickRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still pending, freeing the battler for another one. Once it's submitted, it belongs to
the battle's own move choice and can't be taken back.

**Returns:** `true` if the request was pending and is now cancelled as `Withdrawn`; otherwise `false`.

## `BattleGimmickRequestState`

```csharp
public enum BattleGimmickRequestState
```

Where a request or a Primal Reversion watch is in its life.

| Value | Number | Meaning |
|---|---|---|
| `Pending` | 0 | Accepted, and waiting for the moment it applies to. For a selected mechanic, that's the battler's move choice, where the rules are checked again. For a Primal Reversion watch, it's the switch-in. |
| `Submitted` | 1 | Attached to the battler's move choice, which now carries `RET_GIMMICK` to the battle engine. The mechanic itself hasn't happened yet. |
| `Completed` | 2 | The mechanic happened. For a selected mechanic, `TryActivateGimmick` ran and the battler now has it active; a Gigantamax request also needs `IsGigantamaxed` to agree. For Primal Reversion, `TryPrimalReversion` succeeded and changed the species. |
| `Refused` | 3 | It didn't go through, and [`Reason`](#battlegimmickrequestreason) says why. The rules may have said no when it was made, or when they were checked again at the move choice. A Primal Reversion watch is also refused when the switch-in attempt it waited for fails. |
| `Cancelled` | 4 | It ended before the mechanic happened. [`Cancellation`](#battlegimmickrequestcancellation) says why. |

## `BattleGimmickStatus`

```csharp
public enum BattleGimmickStatus
```

What the battle's own rules say about a mechanic for a battler.

| Value | Number | Meaning |
|---|---|---|
| `Eligible` | 0 | It can be used now. For one the player selects, `CanActivateGimmick` agreed; a Z-Move also has a usable Z-Move with PP left in its slot, and Gigantamax has a form to change into. Primal Reversion needs only `ADMG_CanPrimalRevert` to agree. |
| `NotInBattle` | 1 | There's no battle to check: `gMain.inBattle` is clear, or no `gBattleStruct` is set up. |
| `InvalidBattler` | 2 | The battler index doesn't exist in this battle: it's negative, or not below `gBattlersCount`. |
| `BattlerNotActive` | 3 | The position is empty (`gAbsentBattlerFlags`), or the Pokémon in it has fainted. |
| `UnsupportedBattle` | 4 | Requests aren't taken in link or recorded battles (`BATTLE_TYPE_LINK`, `BATTLE_TYPE_RECORDED`): in a link battle some choices come from another machine, and in a recorded one every choice comes from the recording. Requests and Primal Reversion watches report this; a query still says what the rules would allow. |
| `MissingKeyItem` | 5 | The player doesn't have the key item: the Mega Ring, the Z-Power Ring for Ultra Burst and Z-Moves, the Dynamax Band for Dynamax and Gigantamax, or the Tera Orb. It's given only after the rules said no, and only for a battler the player controls: the left player position, or the right one outside multi battles. |
| `AlreadyUsedByTrainer` | 6 | The trainer has already used this mechanic in this battle (`HasTrainerUsedGimmick`). In a double battle, a partner from the same trainer counts too, including one set to use it this turn. Dynamax, and so Gigantamax, goes further: the partner counts even when it belongs to another trainer. |
| `OtherGimmickActive` | 7 | The battler is already under a mechanic (`GetActiveGimmick`), and the rules said no. Ultra Burst followed by a Z-Move is the one combination never reported this way. |
| `NoFormChangeTarget` | 8 | There's no form to change into. For Mega Evolution and Ultra Burst, the rules said no and the form change would leave the species as it is. For Primal Reversion, `ADMG_CanPrimalRevert` said no, or, for a watch, the switch-in attempt didn't change the species. |
| `BlockedByBattleState` | 9 | The catch-all: the rules said no, and none of the more specific reasons applies. It can also come at the move choice: if the battle hasn't made this mechanic the battler's usable one for the turn, the SDK asks `ADMG_SelectBattleGimmick` to switch it, and reports this when that fails. Mega Evolution can't be switched, so in that case it always ends here. For a move the AI chose, it's also reported when the battle didn't mark the battler to use the mechanic (`SetFinalChosenTarget`). |
| `AlreadyRequested` | 10 | The battler already carries an open request, from any mod and for any mechanic. There's room for one per battler, and the slot is shared with [`GameMegaEvolution`](MegaEvolution.md#gamemegaevolution). Requests and Primal Reversion watches report this. |
| `NoCompatibleMove` | 11 | A Z-Move problem: the move in the requested slot has no Z-Move the battler can use, or no PP left, or the battler picked a different slot from the one the request named. That last check happens only when the request is what adds the Z-Move, or when the AI chose the move; if the player pressed the Z trigger themselves, the slot isn't compared. |
| `NoGigantamaxForm` | 12 | A Gigantamax problem: the battler could Dynamax, but `ADMG_CanGigantamax` said no, because it's transformed, has no Gigantamax form, or lacks the Gigantamax Factor. |

### `ExpansionGame.BattleGimmicks`

```csharp
public GameBattleGimmicks BattleGimmicks { get; }
```

Queries and requests for every battle mechanic. See [`GameBattleGimmicks`](#gamebattlegimmicks). Each battler can
carry one open request at a time, and that slot is shared with [`ExpansionGame.MegaEvolution`](MegaEvolution.md#expansiongamemegaevolution).

Read-only.

## `GameBattleGimmicks`

```csharp
public sealed class GameBattleGimmicks
```

Queries and requests for the battle's own mechanics.

A **query** asks the battle's rules whether a battler can use a mechanic now, and changes nothing. A **request** joins
the battler's next move choice, the way the player's trigger does. The move choice the battler returns to the battle
engine carries `RET_GIMMICK`; the engine records it, and `TryActivateGimmick` runs the mechanic before moves. A
**Primal Reversion watch** waits for the battle's own switch-in attempt, and never forces it.

Call these from a callback the battle runs: a behaviour provider, [`SelectionStarted`](#gamebattlegimmicksselectionstarted),
or a hook on a battle function. Field boundary work isn't one. A request made during a turn's move selection covers
that selection; one made at another time covers the next turn's.

**Example:**

```csharp
var gimmicks = game.BattleGimmicks;
gimmicks.SelectionStarted += ctx =>
{
    // The opponent's left battler Terastallizes when it can. A trainer's Pokémon can only if its
    // trainer data gives it a Tera type; without one, the rules say no.
    if (gimmicks.Query(ctx, 1, BattleGimmick.Terastallization).IsEligible)
        gimmicks.Request(ctx, 1, BattleGimmick.Terastallization);
};
```

### `GameBattleGimmicks.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What every mechanic needs from the build: the battle functions, globals, members and constants the queries and
requests use. It's the same as [`GameMegaEvolution.Requirements`](MegaEvolution.md#gamemegaevolutionrequirements).

Read-only.

### `GameBattleGimmicks.RequirementsFor(BattleGimmick)`

```csharp
public static Requirements RequirementsFor(BattleGimmick gimmick)
```

What one mechanic needs from the build on top of [`Requirements`](#gamebattlegimmicksrequirements), such as
`ADMG_SelectBattleGimmick`, `GetUsableZMove` or `ADMG_CanGigantamax`, and the mechanic's constants, including the key
item the player needs (`ITEM_Z_POWER_RING`, `ITEM_DYNAMAX_BAND` or `ITEM_TERA_ORB`). Z-Moves also need the battlers'
`moves` and `pp`.

| Parameter | Type | Meaning |
|---|---|---|
| `gimmick` | `BattleGimmick` | The mechanic. |

**Returns:** the requirements. For Mega Evolution, it's `Requirements` itself.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value that isn't a `BattleGimmick`.

### `GameBattleGimmicks.SelectionStarted`

```csharp
public event Action<GuestContext>? SelectionStarted
```

The start of each turn's move selection: once the battle has decided which mechanic each battler may use
(`AssignUsableGimmicks` returned), and before any battler chooses. It's the place to query and request for the turn.
It's the same event as [`GameMegaEvolution.SelectionStarted`](MegaEvolution.md#gamemegaevolutionselectionstarted).

**When it fires:** once a turn, on the game thread, inside the battle.

**Warnings.** Subscribing installs the SDK's battle hooks if they aren't installed yet, as
[`Request`](#gamebattlegimmicksrequestguestcontext-int-battlegimmick-int) and
[`ObservePrimalReversion`](#gamebattlegimmicksobserveprimalreversionguestcontext-int) also do. On a build that lacks
`Requirements`, every subscription throws `InvalidOperationException`. Subscribers stay through a game reset, because
mods don't load again after a reset.

### `GameBattleGimmicks.Query(GuestContext, int, BattleGimmick, int)`

```csharp
public BattleGimmickEligibility Query(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot = 0)
```

Asks the battle's rules whether a battler can use a mechanic now. Nothing changes. When the answer is yes, the result
also carries the Z-Move for a Z-Move, and the battler's Tera type for Terastallization.

Two statuses never come from a query, `UnsupportedBattle` and `AlreadyRequested`. They're about whether a request would
be accepted, so only [`Request`](#gamebattlegimmicksrequestguestcontext-int-battlegimmick-int) and
[`ObservePrimalReversion`](#gamebattlegimmicksobserveprimalreversionguestcontext-int) report them.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The context of a callback the battle runs. |
| `battler` | `int` | The battler to check. |
| `gimmick` | `BattleGimmick` | The mechanic to check. |
| `moveSlot` | `int` | For a Z-Move, the slot, 0 to 3, whose move would be upgraded. Other mechanics ignore it, but it still has to be 0 to 3. |

**Returns:** the answer. See [`BattleGimmickEligibility`](#battlegimmickeligibility).

**Default:** `moveSlot` is 0.

**Warnings.** Throws `ArgumentOutOfRangeException` if `gimmick` isn't a `BattleGimmick`, or `moveSlot` isn't 0 to 3,
and `ArgumentNullException` if `context` is null. Throws `InvalidOperationException` if the build lacks something the
mechanic needs ([`Requirements`](#gamebattlegimmicksrequirements) and [`RequirementsFor`](#gamebattlegimmicksrequirementsforbattlegimmick)),
or if Primal Reversion is asked about after the SDK installed its battle hooks on a build without `TryPrimalReversion`
to watch.

### `GameBattleGimmicks.Request(GuestContext, int, BattleGimmick, int)`

```csharp
public BattleGimmickRequest Request(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot = 0)
```

Asks the battle to use a mechanic with the battler's next move choice. The rules are checked now, and again at the
move choice. A Z-Move needs the battler to choose the move in `moveSlot`.

If the player pressed a mechanic's trigger themselves, the move choice already carries it, so the request is submitted
with no second check and no slot comparison. If that trigger was for a different mechanic, the request's mechanic
never happens, and the request is cancelled as `NotActivated` when the next turn's selection starts.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The context of a callback the battle runs. |
| `battler` | `int` | The battler. |
| `gimmick` | `BattleGimmick` | The mechanic. Not `PrimalReversion`. |
| `moveSlot` | `int` | For a Z-Move, the slot, 0 to 3, whose move is upgraded. |

**Returns:** the request: `Pending` if it was accepted, or `Refused` with the reason. A refused request doesn't take
the battler's slot.

**Default:** `moveSlot` is 0.

**Warnings.** Throws `ArgumentException` for `PrimalReversion`, which is automatic; use `ObservePrimalReversion`. Throws
the same exceptions as [`Query`](#gamebattlegimmicksqueryguestcontext-int-battlegimmick-int) otherwise.

### `GameBattleGimmicks.ObservePrimalReversion(GuestContext, int)`

```csharp
public BattleGimmickRequest ObservePrimalReversion(GuestContext context, int battler)
```

Watches the battle's own Primal Reversion attempt for a battler at its switch-in. It neither joins a move choice nor
starts the attempt.

A watch is accepted only while `ADMG_CanPrimalRevert` says the battler can revert now: it's in battle, its position
isn't empty, it hasn't fainted, and the form change would change its species. It's decided at that battler's next
`TryPrimalReversion`, which the battle runs at a switch-in after entry hazards, together with switch-in abilities.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The context of a callback the battle runs. |
| `battler` | `int` | The battler. |

**Returns:** the watch, as a request: `Pending` until that attempt, then `Completed` if the species changed or
`Refused` if not. It can also be refused straight away, with the reason.

**Warnings.** The same exceptions as [`Query`](#gamebattlegimmicksqueryguestcontext-int-battlegimmick-int).
