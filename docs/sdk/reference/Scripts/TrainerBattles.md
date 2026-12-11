# TrainerBattles.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/TrainerBattles.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Trainer battles written into scripts, and the game's trainer battle snippets. [Trainer battles](https://github.com/WeAreAllYokoi/eesdk/wiki/Trainer-battles)
shows them in use.

## `TrainerBattle`

```csharp
public sealed record TrainerBattle
```

What a `trainerbattle` command carries, `struct _TrainerBattleParameter`. [`ScriptBuilder.TrainerBattle`](ScriptBuilder.md#scriptbuildertrainerbattletrainerbattle)
writes it.

Texts are placed after the script's code. Scripts are keys (`name` or `mod-id:name`). Trainers are base ones
(`TRAINER_...`) or ones a mod added. Upstream's tutorial for the same command is
`docs/tutorials/how_to_dynamic_trainer_script.md` in the Expansion source.

**Example:**

```csharp
game.Scripts.Define("ranger", s => s
    .TrainerBattle(new TrainerBattle("TRAINER_ROXANNE_1")
    {
        IntroTextA = "Let's see what you've got!",
        DefeatTextA = "Not bad at all.",
        AfterWinScriptA = "ranger-after",
    })
    .End());
```

### `TrainerBattle(ContentRef)`

```csharp
public TrainerBattle(ContentRef TrainerA)
```

A battle against one trainer.

| Parameter | Type | Meaning |
|---|---|---|
| `TrainerA` | `ContentRef` | The trainer fought (`opponentA`). |

### `TrainerBattle.TrainerA`

```csharp
public ContentRef TrainerA { get; init; }
```

The trainer fought (`opponentA`).

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.LocalIdA`

```csharp
public int LocalIdA { get; init; }
```

The map object of trainer A (`objEventLocalIdA`).

Set when the object is created (`init`), read-only after that.

**Default:** 0, `LOCALID_NONE`, which means the object the player talked to.

### `TrainerBattle.IntroTextA`

```csharp
public string? IntroTextA { get; init; }
```

Trainer A's intro text. `null` shows no intro: the battle has no `ShowIntroMessage` step.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.DefeatTextA`

```csharp
public string? DefeatTextA { get; init; }
```

Trainer A's text when beaten, shown in the battle.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.AfterWinScriptA`

```csharp
public string? AfterWinScriptA { get; init; }
```

A script to run after the battle is won (`battleScriptRetAddrA`). Without one, the game's
`EventScript_TryGetTrainerScript` runs: with one trainer, it releases the field and ends the script.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.TrainerB`

```csharp
public ContentRef? TrainerB { get; init; }
```

A second trainer. The player battles both at once, two Pokémon a side, as `trainerbattle_two_trainers` does.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.LocalIdB`

```csharp
public int LocalIdB { get; init; }
```

The map object of trainer B.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.IntroTextB`

```csharp
public string? IntroTextB { get; init; }
```

Trainer B's intro text, shown when B approaches the player.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.DefeatTextB`

```csharp
public string? DefeatTextB { get; init; }
```

Trainer B's text when beaten.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.AfterWinScriptB`

```csharp
public string? AfterWinScriptB { get; init; }
```

A script to run after the battle is won, for trainer B (`battleScriptRetAddrB`). In a battle against two approaching
trainers, it runs after trainer A's.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.VictoryText`

```csharp
public string? VictoryText { get; init; }
```

The trainer's text when the player loses (`victoryText`), as in the early rival battles.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.CannotBattleText`

```csharp
public string? CannotBattleText { get; init; }
```

The text shown when the player has too few Pokémon for a [`Double`](#trainerbattledouble) battle.

Set when the object is created (`init`), read-only after that.

### `TrainerBattle.Double`

```csharp
public bool Double { get; init; }
```

`isDoubleBattle`: the player needs two Pokémon that can battle, or [`CannotBattleText`](#trainerbattlecannotbattletext)
is shown instead. The battle's format itself comes from the trainer row.

Set when the object is created (`init`), read-only after that.

**Default:** `false`.

### `TrainerBattle.PlayMusicA`

```csharp
public bool PlayMusicA { get; init; }
```

`playMusicA`: trainer A's encounter music plays before the intro.

Set when the object is created (`init`), read-only after that.

**Default:** `true`.

### `TrainerBattle.PlayMusicB`

```csharp
public bool PlayMusicB { get; init; }
```

`playMusicB`: trainer B's encounter music plays when B approaches. Like
[`IntroTextB`](#trainerbattleintrotextb), only the builder for approaching trainers reads it.

Set when the object is created (`init`), read-only after that.

**Default:** `false`.

### `TrainerBattle.Rematch`

```csharp
public bool Rematch { get; init; }
```

`isRematch`: a rematch, with the team the rematch table picks, but only when the trainer is ready for one.

Set when the object is created (`init`), read-only after that.

**Default:** `false`.

### `TrainerBattle.ContinueScript`

```csharp
public bool ContinueScript { get; init; }
```

`continueScript`: after a won battle, the script goes on with the commands written after the `trainerbattle`.
Otherwise nothing after it runs.

Set when the object is created (`init`), read-only after that.

**Default:** `false`.

### `TrainerBattle.FacePlayer`

```csharp
public bool FacePlayer { get; init; }
```

`facePlayer`: the trainer turns to face the player.

Set when the object is created (`init`), read-only after that.

**Default:** `true`.

### `TrainerBattle.SkipDefeatedCheck`

```csharp
public bool SkipDefeatedCheck { get; init; }
```

`skipFlagCheck`: battle even when the trainer has already been beaten.

Set when the object is created (`init`), read-only after that.

**Default:** `false`.

## `TrainerSnippet`

```csharp
public enum TrainerSnippet
```

The game's trainer battle snippets, `EventSnippet_*` in `data/scripts/trainer_battle.inc`: the steps a `trainerbattle`
runs. The game's builders choose them, and a [`GameTrainerScripts`](TrainerScripts.md#gametrainerscripts) composer
may change them.

| Value | Number | Meaning |
|---|---|---|
| `Lock` | 0 | `EventSnippet_Lock`: `lock`. |
| `FacePlayer` | 1 | `EventSnippet_FacePlayer`: the trainer faces the player. |
| `StartTrainerApproach` | 2 | `EventSnippet_StartTrainerApproach`: selects the approaching trainer and locks for it. |
| `TrainerApproach` | 3 | `EventSnippet_TrainerApproach`: the trainer walks up to the player. |
| `RevealTrainer` | 4 | `EventSnippet_RevealTrainer`: a hidden trainer reveals itself, with `FLAG_SAFE_FOLLOWER_MOVEMENT` set while it does. |
| `PlayEncounterMusic` | 5 | `EventSnippet_PlayTrainerEncounterMusic`: the trainer row's encounter music. |
| `SetFacingDirection` | 6 | `EventSnippet_SetTrainerFacingDirection`. |
| `ShowIntroMessage` | 7 | `EventSnippet_ShowTrainerIntroMsg`: the intro text, until a button is pressed. |
| `PrepareSecondTrainerApproach` | 8 | `EventSnippet_PrepareSecondTrainerApproach`. |
| `GotoPostBattleScript` | 9 | `EventSnippet_GotoPostBattleScript`: goes on with the commands written after the `trainerbattle`. The builders use it for [`ContinueScript`](#trainerbattlecontinuescript), and in place of the battle when the trainer is already beaten or isn't ready for a rematch. |
| `DoTrainerBattle` | 10 | `EventSnippet_DoTrainerBattle`: the battle. |
| `DoRematchTrainerBattle` | 11 | `EventSnippet_DoRematchTrainerBattle`: the rematch battle. |
| `EndTrainerBattle` | 12 | `EventSnippet_EndTrainerBattle`: the trainer's beaten script, `releaseall`, `end`. |
| `NotEnoughMonsForDoubleBattle` | 13 | `EventSnippet_NotEnoughMonsForDoubleBattle`: the cannot-battle text, then `end`. |
| `Refused` | 14 | `EventSnippet_ADMG_RefusedTrainerBattle`: `releaseall`, `end`. What a refused battle runs. |

## `TrainerSnippets`

```csharp
public static class TrainerSnippets
```

The game script labels of the [`TrainerSnippet`](#trainersnippet) values.

### `TrainerSnippets.Label(TrainerSnippet)`

```csharp
public static string Label(TrainerSnippet snippet)
```

The label of a snippet in the game's scripts.

| Parameter | Type | Meaning |
|---|---|---|
| `snippet` | `TrainerSnippet` | The snippet. |

**Returns:** its `EventSnippet_...` label, as in the table above.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value that isn't a `TrainerSnippet`.
