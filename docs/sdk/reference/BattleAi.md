# BattleAi.cs

Source: `src/EmeraldExpansion.Sdk/BattleAi.cs`. Namespace: `EmeraldExpansion.Sdk`.

Temporary AI for one battle, from C#: a move scorer, and a switching callback. Get it from
[`ExpansionGame.BattleAi`](ExpansionGame.Scripts.md#expansiongamebattleai).

## `BattleAiRequest`

```csharp
public sealed class BattleAiRequest
```

One installed per-battle AI callback, as [`GameBattleAi.UseScorer`](#gamebattleaiusescorerguestcontext-funcbattleaiscorequery-int-int)
or [`UseSwitching`](#gamebattleaiuseswitchingguestcontext-funcbattleaiswitchquery-battleaiswitchdecision) returns it. Keep it to follow the callback through its battle, or to
withdraw it before the battle starts.

### `BattleAiRequest.IsSwitching`

```csharp
public bool IsSwitching { get; }
```

Whether it's a switching callback; `false` for a move scorer.

Read-only.

### `BattleAiRequest.State`

```csharp
public BattleAiRequestState State { get; }
```

Where the callback is in its life. See [`BattleAiRequestState`](#battleairequeststate-1).

Read-only. The SDK sets it.

### `BattleAiRequest.Reason`

```csharp
public string? Reason { get; }
```

Why it was refused or cancelled, such as `a battle is running`, `withdrawn` or what the callback threw, or `null`.

Read-only. The SDK sets it.

### `BattleAiRequest.Calls`

```csharp
public int Calls { get; }
```

How many times the game has asked the callback.

Read-only. The SDK sets it.

### `BattleAiRequest.IsOpen`

```csharp
public bool IsOpen { get; }
```

Whether it's still waiting for its battle, or in it: [`State`](#battleairequeststate) is `Armed` or `Active`.

Read-only.

### `BattleAiRequest.Cancel(GuestContext)`

```csharp
public bool Cancel(GuestContext context)
```

Withdraws an armed callback before its battle. If the game still has this callback installed, it's cleared; if a
game script has already replaced it, nothing in the game changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if it was withdrawn, and its state is now `Cancelled`. `false` if it wasn't `Armed`, or the game
refused to clear it because a battle is running.

**Warnings.** Calling the game functions throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one.

## `BattleAiRequestState`

```csharp
public enum BattleAiRequestState
```

Where a per-battle AI callback is in its life.

| Value | Number | Meaning |
|---|---|---|
| `Armed` | 0 | Installed; the next battle uses it. |
| `Active` | 1 | A battle started with it. |
| `Completed` | 2 | The battle ended, and the game cleared it (`ResetDynamicAiFunctions`). |
| `Refused` | 3 | The game refused to install it, because a battle is running. |
| `Cancelled` | 4 | Withdrawn with [`Cancel`](#battleairequestcancelguestcontext), replaced by another callback of the same kind or by a game script's `setdynamicaifunc`, it threw, or the game was reset. |

## `BattleAiScoreQuery`

```csharp
public readonly record struct BattleAiScoreQuery
```

The move scorer's question: the attacker is considering a move against a defender.

### `BattleAiScoreQuery(int, int, uint, bool)`

```csharp
public BattleAiScoreQuery(int Attacker, int Defender, uint Move, bool IsPrediction)
```

Describes the question. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Attacker` | `int` | The battler choosing. |
| `Defender` | `int` | The target considered. |
| `Move` | `uint` | The move. |
| `IsPrediction` | `bool` | Whether the AI is predicting the player's move. |

### `BattleAiScoreQuery.Attacker`

```csharp
public int Attacker { get; init; }
```

The battler choosing a move. While the AI predicts the player's move, it's the player's battler.

Set when the object is created (`init`), read-only after that.

### `BattleAiScoreQuery.Defender`

```csharp
public int Defender { get; init; }
```

The target the AI is considering.

Set when the object is created (`init`), read-only after that.

### `BattleAiScoreQuery.Move`

```csharp
public uint Move { get; init; }
```

The move, a `MOVE_` ID.

Set when the object is created (`init`), read-only after that.

### `BattleAiScoreQuery.IsPrediction`

```csharp
public bool IsPrediction { get; init; }
```

Whether the AI is predicting the player's move (`gAiLogicData->aiPredictionInProgress`), rather than choosing its own.

Set when the object is created (`init`), read-only after that.

## `BattleAiSwitchDecision`

```csharp
public readonly record struct BattleAiSwitchDecision
```

A switching callback's answer. Make one with [`NativeRules`](#battleaiswitchdecisionnativerules),
[`SwitchToBest`](#battleaiswitchdecisionswitchtobest) or [`SwitchTo`](#battleaiswitchdecisionswitchtoint).
`default(BattleAiSwitchDecision)` is the same as `NativeRules`: the game's own rules decide.

### `BattleAiSwitchDecision.Slot`

```csharp
public int Slot { get; }
```

The party slot to switch to, 0 to 5; 6 (`PARTY_SIZE`) for the AI's own best choice; or −1 for no decision.

Read-only.

### `BattleAiSwitchDecision.NativeRules`

```csharp
public static BattleAiSwitchDecision NativeRules { get; }
```

No decision: the game's own switching rules decide, as when the callback returns `FALSE`.

Read-only.

### `BattleAiSwitchDecision.SwitchToBest`

```csharp
public static BattleAiSwitchDecision SwitchToBest { get; }
```

Switch out, to the Pokémon the AI's own rules pick (`AI_monToSwitchIntoId` set to `PARTY_SIZE`).

Read-only.

### `BattleAiSwitchDecision.SwitchTo(int)`

```csharp
public static BattleAiSwitchDecision SwitchTo(int partySlot)
```

Switch to a party slot.

| Parameter | Type | Meaning |
|---|---|---|
| `partySlot` | `int` | The slot, 0 to 5. |

**Returns:** the decision. A slot outside the query's [`EligiblePartyMask`](#battleaiswitchqueryeligiblepartymask)
is ignored when the callback returns, and the game's own rules decide.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside 0 to 5.

## `BattleAiSwitchQuery`

```csharp
public readonly record struct BattleAiSwitchQuery
```

The switching callback's question, from the game's `struct SwitchAiContext`: may this battler switch out now?

### `BattleAiSwitchQuery(int, int, uint, bool)`

```csharp
public BattleAiSwitchQuery(int Battler, int OpposingBattler, uint EligiblePartyMask, bool IsPrediction)
```

Describes the question. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Battler` | `int` | The battler that may switch out. |
| `OpposingBattler` | `int` | The battler it faces. |
| `EligiblePartyMask` | `uint` | The party slots it may switch to. |
| `IsPrediction` | `bool` | Whether the AI is predicting the player's switch. |

### `BattleAiSwitchQuery.Battler`

```csharp
public int Battler { get; init; }
```

The battler that may switch out. While the AI predicts the player's switch, it's the player's battler.

Set when the object is created (`init`), read-only after that.

### `BattleAiSwitchQuery.OpposingBattler`

```csharp
public int OpposingBattler { get; init; }
```

The battler it faces.

Set when the object is created (`init`), read-only after that.

### `BattleAiSwitchQuery.EligiblePartyMask`

```csharp
public uint EligiblePartyMask { get; init; }
```

The party slots it may switch to: bit *n* is slot *n*.

Set when the object is created (`init`), read-only after that.

### `BattleAiSwitchQuery.IsPrediction`

```csharp
public bool IsPrediction { get; init; }
```

Whether the AI is predicting the player's switch, rather than deciding its own.

Set when the object is created (`init`), read-only after that.

## `GameBattleAi`

```csharp
public sealed class GameBattleAi
```

Temporary AI behaviour for one battle: upstream's `setdynamicaifunc` and `setdynamicswitchaifunc` script commands
(`docs/tutorials/ai_dynamic_functions.md` in the Expansion source), from C#.

Install a scorer or a switching callback before a battle starts: in a script function that runs right before
`trainerbattle`, or in field boundary work. The next battle uses it, and the game clears it when that battle ends,
link battles included.

- A **scorer** runs as AI flag 60 (`AI_FLAG_DYNAMIC_FUNC`). While one is installed, the game adds that flag to the
  AI flags it works out for each battler as the battle sets up (`BattleAI_SetupFlags`):
  - the opponents: from the recording in a recorded battle; from fixed flags in Safari, roamer and first battles, and
    in Battle Factory, Battle Frontier, e-Reader and Trainer Hill battles; otherwise from their trainer data, or a
    smart wild Pokémon's;
  - an in-game partner, from its trainer data;
  - the player's battlers, for prediction only: they get the opponents' flags combined. With an in-game partner, the
    player's own battler gets none. In an AI-versus-AI battle, the player's side is AI too: its battlers get the
    partner trainer's flags.

  So the scorer also runs in Safari, roamer and first battles, which count as having AI. A battle without smart AI
  gets no flags at all, so the scorer never runs there: link battles (except a Battle Tower link multi battle),
  secret base and Union Room battles, and ordinary wild battles. Debug battles use the debug menu's flags instead.
  The scorer runs for each move the AI considers, in flag order with the other AI flags.
- A **switching callback** runs before the game's own switching rules. It doesn't run when the battler can't consider
  switching (it's wrapped, can't escape, rooted, trapped by an ability, a Commander, or in a Battle Arena battle), uses
  `AI_FLAG_SEQUENCE_SWITCHING`, or has no Pokémon it may switch to.

Both also run while the AI predicts the player (`IsPrediction`): the switching callback when the AI has
`AI_FLAG_PREDICT_SWITCH`, and the scorer when it has `AI_FLAG_PREDICT_MOVE`. There's one scorer and one switching
callback at a time per game: installing while one is open replaces it, and the old one is cancelled.

If a callback throws, it's cancelled with the reason, and the game carries on as if it weren't there: a scorer's
score is left unchanged, and a switching callback leaves the decision to the game. Two cases stop the game instead,
naming your mod: a callback that throws `OperationCanceledException`, and a throw while the SDK reads the switching
question from the game, before your callback runs.

**Example:**

```csharp
// In a script function that runs right before the battle
var scripts = game.Scripts;
var prefer = scripts.Native("prefer-thunderbolt", call =>
{
    uint thunderbolt = (uint)game.Ids.Moves["MOVE_THUNDERBOLT"];
    game.BattleAi.UseScorer(call.Context, (query, score) =>
        !query.IsPrediction && query.Move == thunderbolt ? score + 10 : score);
});
```

### `GameBattleAi.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What per-battle AI needs from the build: the native setters and getters `ADMG_SetDynamicAiScoreFunc`,
`ADMG_SetDynamicAiSwitchFunc`, `ADMG_GetDynamicAiScoreFunc` and `ADMG_GetDynamicAiSwitchFunc`,
`ResetDynamicAiFunctions` and `BattleAI_SetupFlags`, the symbols `gBattleStruct` and `gAiLogicData`, and the members
the callbacks read and write.

Read-only.

### `GameBattleAi.CurrentScorer`

```csharp
public BattleAiRequest? CurrentScorer { get; }
```

The open move scorer, or `null` if none was installed. A scorer stays here after it closes, until another is
installed; check its [`IsOpen`](#battleairequestisopen).

Read-only.

### `GameBattleAi.CurrentSwitching`

```csharp
public BattleAiRequest? CurrentSwitching { get; }
```

The open switching callback, or `null` if none was installed. Like [`CurrentScorer`](#gamebattleaicurrentscorer), it
stays after it closes.

Read-only.

### `GameBattleAi.Completed`

```csharp
public event Action<BattleAiRequest>? Completed
```

Raised when a request's battle ended and the game cleared it.

**When it fires:** inside the game's `ResetDynamicAiFunctions`, as the battle ends, once for each open request.

### `GameBattleAi.UseScorer(GuestContext, Func<BattleAiScoreQuery, int, int>)`

```csharp
public BattleAiRequest UseScorer(GuestContext context, Func<BattleAiScoreQuery, int, int> scorer)
```

Installs a move scorer for the next battle. `scorer` gets the question and the score so far, and returns the new
score.

Draw any randomness from the game's own `Random`, so link and recorded battles stay in step.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `scorer` | `Func<BattleAiScoreQuery, int, int>` | Given the question and the score so far, returns the new score. |

**Returns:** the request. Its state is `Armed`, or `Refused` if a battle is running; a refused request doesn't replace
the current one.

**When it fires:** `scorer` runs on the game thread, while the AI scores moves in the battle.

**Warnings.** Throws `ArgumentNullException` if `scorer` or `context` is null, and `InvalidOperationException` off the
game thread or with a context that isn't the current one.

### `GameBattleAi.UseSwitching(GuestContext, Func<BattleAiSwitchQuery, BattleAiSwitchDecision>)`

```csharp
public BattleAiRequest UseSwitching(GuestContext context, Func<BattleAiSwitchQuery, BattleAiSwitchDecision> switching)
```

Installs a switching callback for the next battle.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `switching` | `Func<BattleAiSwitchQuery, BattleAiSwitchDecision>` | Given the question, returns the decision. |

**Returns:** the request. Its state is `Armed`, or `Refused` if a battle is running; a refused request doesn't replace
the current one.

**When it fires:** `switching` runs on the game thread, when the AI decides whether a battler switches out.

**Warnings.** Throws `ArgumentNullException` if `switching` or `context` is null, and `InvalidOperationException` off
the game thread or with a context that isn't the current one.
