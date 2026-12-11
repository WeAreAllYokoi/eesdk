# TrainerAi.cs

Source: `src/EmeraldExpansion.Sdk/Content/TrainerAi.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

Trainer AI decisions made in C#, on top of the AI options a trainer row carries ([`AiFlag`](AiFlag.md#aiflag)):
which party member is the ace, move scoring of your own, and repeatable party pool picks.

All of these work by wrapping a game function through `game.Functions`, so the usual rules for wraps apply, including
the caveat that a call the compiler inlined doesn't reach the wrap. That's explained in
[Mod lifecycle](https://github.com/WeAreAllYokoi/eesdk/wiki/Mod-lifecycle).

## `AiBehaviours`

```csharp
public static class AiBehaviours
```

AI behaviours of a mod's own: a new AI flag with a scoring function, the way upstream's AI tutorial adds an
`AI_FLAG_*` bit and an entry in `sBattleAiFuncTable`, but written in C#.

Bits 38 to 59, which no upstream behaviour uses, are the mod flags (`ADMG_AI_FLAG_MOD_FIRST` to
`ADMG_AI_FLAG_MOD_LAST`). For a trainer with one of them, the battle runs `ADMG_ModAiFlagScore` for each mod flag in
flag order, for every move the AI considers. That happens after the game's own move filters: PP, the score, and
`ShouldConsiderMoveForBattler`.

### `AiBehaviours.Claim(ExpansionGame, string, Func<AiScoreQuery, int, int>)`

```csharp
public static AiFlag Claim(ExpansionGame game, string key, Func<AiScoreQuery, int, int> score)
```

Claims a mod AI flag and gives it a scoring function.

Within a session, the same key always gets the same flag. Give trainers the flag with
[`TrainerRows.WithAiFlags`](TrainerRows.md#trainerrowswithaiflagsirowwriter-aiflag). The function runs only for a
battler whose AI flags include it, and the game decides those flags as described under
[`UseDynamicScorer`](#traineraiusedynamicscorerexpansiongame-contentref-funcaiscorequery-int-int): a trainer's row
doesn't count in every kind of battle.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `key` | `string` | The behaviour's key, by convention `mod-id:name`. |
| `score` | `Func<AiScoreQuery, int, int>` | Gets the move and the score so far, and returns the new score. The query's [`MoveIndex`](../Behaviours/GameBehaviours.md#aiscorequerymoveindex) is −1, because the game doesn't pass it. |

**Returns:** the flag claimed.

**When it fires:** while the AI scores a move, for a battler whose AI flags include this one. Claim it while your mod
loads.

**Warnings.** If `score` throws, the score is left as it was, the fault isn't recorded and the function isn't retired.
Nothing is copied beforehand either, so any change `score` made to game memory before it threw stays. The one
exception is `OperationCanceledException`, which isn't caught: it leaves the wrap and stops the game, naming your mod.

It throws:

- `ArgumentNullException` if `game` or `score` is null, and `ArgumentException` if `key` is null or blank;
- `NotSupportedException` on a build without mod AI flags;
- `InvalidOperationException` once all 23 flags are claimed;
- `ArgumentException` if the build has no `gAiThinkingStruct` symbol, or more than one.

**Example:**

```csharp
// protect is game.Ids.Moves["MOVE_PROTECT"]
var cautious = AiBehaviours.Claim(game, "my-mod:cautious", (query, score) =>
{
    var self = Battle.Battler(query.Attacker);
    return self.Hp < self.MaxHp / 3 && query.Move == protect ? score + 5 : score;
});
game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base("TRAINER_ROXANNE_1"), row => row.WithAiFlags(cautious));
```

### `AiBehaviours.FlagOf(string)`

```csharp
public static AiFlag? FlagOf(string key)
```

The flag already claimed for a key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `string` | The behaviour's key. |

**Returns:** the flag, or `null` if nothing has claimed that key in this session.

## `TrainerAi`

```csharp
public static class TrainerAi
```

Trainer AI choices made in C#.

### `TrainerAi.AceSlot(ExpansionGame, Func<GuestContext, int, int, bool?>)`

```csharp
public static void AceSlot(ExpansionGame game, Func<GuestContext, int, int, bool?> isAce)
```

Decides which party member is a trainer's ace, the one the AI holds back until last. It wraps the game's
`IsAceMon(battler, monId)`, which the game's switching asks before sending a Pokémon out.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `isAce` | `Func<GuestContext, int, int, bool?>` | Gets the call's context, the battler and the party slot. Returns `true` or `false` as the answer, or `null` to leave it to the game. |

**When it fires:** each time the game calls `IsAceMon`. Without your answer, the game's rule applies. With
[`AiFlag.AcePokemon`](AiFlag.md#aiflag), the last party slot is the ace, and with `AiFlag.DoubleAcePokemon` the last
two are. Neither applies when the battler is being forced to switch.

**Warnings.** Call sites where the compiler inlined `IsAceMon` don't reach the wrap. Nothing catches what `isAce`
throws, unlike a [`Claim`](#aibehavioursclaimexpansiongame-string-funcaiscorequery-int-int) function: it leaves the
wrap and stops the game, naming your mod. Throws `ArgumentNullException` if `game` or `isAce` is null.

### `TrainerAi.UseDynamicScorer(ExpansionGame, ContentRef, Func<AiScoreQuery, int, int>)`

```csharp
public static void UseDynamicScorer(ExpansionGame game, ContentRef trainer, Func<AiScoreQuery, int, int> scorer)
```

Gives a trainer the game's dynamic AI flag, and adds a move scorer to the game's one dynamic scoring function. The
scorer isn't private to the trainer: see the warnings.

It does two things. It adds [`AiFlag.DynamicFunc`](AiFlag.md#aiflag) to the trainer's row. And it wraps
`AI_DynamicFunc(battlerAtk, battlerDef, move, score)`, so the game's function runs first and then `scorer` changes its
result. The game runs `AI_DynamicFunc` on every move's score for a battler whose AI flags include `DynamicFunc`.

Which flags a battler has is the game's `GetAiFlags` decision, not the row's alone:

- Outside a smart battle, an AI battler has no flags at all.
- In recorded, Safari, roamer, first, Battle Factory, Battle Frontier, e-Reader, Trainer Hill and Secret Base
  battles, the game uses flags of its own, and the trainer row's are ignored.
- A wild battler gets the game's wild flags.
- Whenever a dynamic AI function is set, by an event script's `setdynamicaifunc` or by
  [`GameBattleAi.UseScorer`](../BattleAi.md#gamebattleaiusescorerguestcontext-funcbattleaiscorequery-int-int), the game
  adds `DynamicFunc` to every AI battler, wild ones included.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `trainer` | `ContentRef` | The trainer to give the flag to. |
| `scorer` | `Func<AiScoreQuery, int, int>` | Gets the move and the score so far, and returns the new score. The query's `MoveIndex` is −1. |

**When it fires:** while the AI scores a move, for any AI battler whose flags include `AiFlag.DynamicFunc`, as the
game decides them above.

**Warnings.** The wrap isn't tied to `trainer`. It runs for every AI battler that has `AiFlag.DynamicFunc`. Call this
for two trainers and both scorers run, one after the other, in both trainers' battles. If the scorers must differ,
check who the AI is from inside the scorer. Call it while your mod loads, since it declares content. If `scorer` throws,
the score is left as the game made it, as for a [`Claim`](#aibehavioursclaimexpansiongame-string-funcaiscorequery-int-int)
function; `OperationCanceledException` isn't caught. Throws `ArgumentNullException` if `game` or `scorer` is null.

## `TrainerPools`

```csharp
public static class TrainerPools
```

Control over how trainers with a party pool ([`TrainerRows.PartyPool`](TrainerRows.md#trainerrowspartypoolirowwriter-int-ireadonlylistactionirowwriter-poolruleset-poolpick-poolprune))
pick their party.

### `TrainerPools.UseSeed(ExpansionGame, Func<GuestContext, uint>)`

```csharp
public static void UseSeed(ExpansionGame game, Func<GuestContext, uint> seedFor)
```

Makes pool picks repeatable. It wraps `DoTrainerPartyPool` so that it runs with the game's random number generator
seeded from `seedFor`, then puts the game's own generator back. The same seed picks the same party, and the rest of
the game's random numbers come out as they would have.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `seedFor` | `Func<GuestContext, uint>` | Gets the call's context and returns the seed for this pick. |

**When it fires:** each time the game builds a trainer's party from a pool.

**Warnings.** It only fixes which random numbers the pick uses. Rules about what may be picked come from the trainer's
[`PoolRuleset`](TrainerRows.md#poolruleset), or from writing a pool that already meets them. Throws
`ArgumentNullException` if `game` or `seedFor` is null.
