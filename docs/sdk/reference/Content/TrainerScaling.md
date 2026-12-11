# TrainerScaling.cs

Source: `src/EmeraldExpansion.Sdk/Content/TrainerScaling.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

Fitting a trainer's party to the player's when a battle with that trainer starts: its Pokémon's levels follow the
player's, and its party can shrink to the player's count. A trainer written once then suits a player at any point in
the game.

## `LevelRule`

```csharp
public enum LevelRule
```

How a scaled trainer's levels are chosen from the player's able Pokémon: those in the party that aren't eggs, Bad Eggs
or fainted.

| Value | Number | Meaning |
|---|---|---|
| `Unchanged` | 0 | Keep the levels the party is written with. |
| `PlayerHighest` | 1 | The highest level among the player's able Pokémon. |
| `PlayerAverage` | 2 | The average of their levels, rounded to the nearest (a half rounds up). |

## `PartyScaling`

```csharp
public sealed record PartyScaling
```

One trainer's scaling rule, given to
[`TrainerScaling.Scale`](#trainerscalingscaleexpansiongame-contentref-partyscaling).

### `PartyScaling(LevelRule, int, bool)`

```csharp
public PartyScaling(LevelRule Level, int LevelOffset = 0, bool MatchPartySize = false)
```

| Parameter | Type | Meaning |
|---|---|---|
| `Level` | `LevelRule` | How the trainer's levels are chosen. |
| `LevelOffset` | `int` | Added to the chosen level, then the result is kept within 1 and `MAX_LEVEL`. |
| `MatchPartySize` | `bool` | Whether the party shrinks to the player's number of able Pokémon. |

### `PartyScaling.Level`

```csharp
public LevelRule Level { get; init; }
```

How the trainer's levels are chosen.

Set when the object is created (`init`), read-only after that.

### `PartyScaling.LevelOffset`

```csharp
public int LevelOffset { get; init; }
```

Added to the chosen level: `-5` makes a trainer five levels below the player's strongest. The result is kept within 1
and `MAX_LEVEL`.

Set when the object is created (`init`), read-only after that.

### `PartyScaling.MatchPartySize`

```csharp
public bool MatchPartySize { get; init; }
```

Whether a party with more Pokémon than the player has able ones shrinks to that number. It keeps the first ones in
order and always the last, where a trainer's ace sits (`AI_FLAG_ACE_POKEMON`): six against two keeps the first and the
sixth. It never goes below one, and a party no larger than the player's is unchanged.

Set when the object is created (`init`), read-only after that.

## `TrainerScaling`

```csharp
public static class TrainerScaling
```

Scales the parties of the trainers a mod names, as the game creates them for a battle
(`CreateNPCTrainerPartyFromTrainer`). Each Pokémon gets the experience for its new level from the game's own table for
its species, and the game's `CalculateMonStats` works out its stats, so a full-HP Pokémon stays at full HP. Moves,
items and everything else stay as written. A trainer no rule names is untouched, and so is a scaled trainer's party
when the player has no able Pokémon.

### `TrainerScaling.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What scaling needs from the build: the functions `CreateNPCTrainerPartyFromTrainer`, `CalculateMonStats` and
`ZeroMonData`; `gTrainerBattleParameter`, `gExperienceTables` and `gSpeciesInfo`; the fields
`_TrainerBattleParameter.opponentA`, `_TrainerBattleParameter.opponentB` and `SpeciesInfo.growthRate`; and the
constants `B_TRAINER_OPPONENT_B` and `MAX_LEVEL`. `Scale` also needs the SDK's data feature
([`Capabilities.Data`](../Capabilities.md)), which the species table reads through.

Read-only.

### `TrainerScaling.Scale(ExpansionGame, ContentRef, PartyScaling)`

```csharp
public static void Scale(ExpansionGame game, ContentRef trainer, PartyScaling scaling)
```

Scales `trainer`'s party in each of its battles according to `scaling`. Call it while your mod loads; calling it again
for the same trainer replaces the earlier rule. It works for either opponent of a two-trainer battle.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | Your mod's game. |
| `trainer` | `ContentRef` | The trainer, a base trainer or one a mod added. |
| `scaling` | `PartyScaling` | The rule. |

**Warnings.** Throws `InvalidOperationException` once mods have finished loading, or if the build lacks what
[`Requirements`](#trainerscalingrequirements) lists or the SDK's data feature. A species whose row the game's species
table doesn't hold keeps the level it was written with. Scaling applies to battles the game starts from a trainer's ID
(`gTrainerBattleParameter`); parties the debug menu builds from a trainer it picks itself aren't matched to that ID.

**Example:**

```csharp
// A trainer who always matches the player's strongest Pokémon, and brings no more Pokémon than the player can field
TrainerScaling.Scale(game, ContentRef.Base("TRAINER_CALVIN_1"),
    new PartyScaling(LevelRule.PlayerHighest, MatchPartySize: true));
```
