# MultiBattles.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/MultiBattles.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Multi battles a script starts: the player and a partner against one or two trainers.

## `MultiBattle`

```csharp
public sealed record MultiBattle
```

A multi battle that a script starts with [`ScriptBuilder.StartMultiBattle`](ScriptBuilder.md#scriptbuilderstartmultibattlemultibattle-scriptlabel).
It's the player's first three Pokémon and a partner trainer's team against one or two trainers, as upstream's
`multi_fixed_2_vs_2` and `multi_fixed_2_vs_1` macros start.

**Example:**

```csharp
game.Scripts.Define("double-trouble", s => s
    .StartMultiBattle(new MultiBattle(MultiBattleFormat.TwoVsTwo, "TRAINER_GRUNT_SEAFLOOR_CAVERN_1", Partner: 1)
    {
        OpponentB = "TRAINER_GRUNT_SEAFLOOR_CAVERN_2",
        DefeatTextA = "Argh!",
        DefeatTextB = "We lost?",
    }, s.Label("refused"))
    .End()
    .Mark(s.Label("refused"))
    .MsgBox("You can't battle right now.", MessageBox.Default)
    .End());
```

### `MultiBattle(MultiBattleFormat, ContentRef, int)`

```csharp
public MultiBattle(MultiBattleFormat Format, ContentRef OpponentA, int Partner)
```

Describes the battle.

| Parameter | Type | Meaning |
|---|---|---|
| `Format` | `MultiBattleFormat` | Who's on each side. |
| `OpponentA` | `ContentRef` | The first, or only, opposing trainer. |
| `Partner` | `int` | The partner's `PARTNER_*` number. `PARTNER_STEVEN` is 1. |

### `MultiBattle.Format`

```csharp
public MultiBattleFormat Format { get; init; }
```

Who's on each side.

Set when the object is created (`init`), read-only after that.

### `MultiBattle.OpponentA`

```csharp
public ContentRef OpponentA { get; init; }
```

The first, or only, opposing trainer.

Set when the object is created (`init`), read-only after that.

### `MultiBattle.Partner`

```csharp
public int Partner { get; init; }
```

The partner's `PARTNER_*` number.

Set when the object is created (`init`), read-only after that.

### `MultiBattle.DefeatTextA`

```csharp
public string? DefeatTextA { get; init; }
```

Trainer A's text when beaten.

Set when the object is created (`init`), read-only after that.

### `MultiBattle.OpponentB`

```csharp
public ContentRef? OpponentB { get; init; }
```

The second opposing trainer, for `TwoVsTwo` only.

Set when the object is created (`init`), read-only after that.

### `MultiBattle.DefeatTextB`

```csharp
public string? DefeatTextB { get; init; }
```

Trainer B's text when beaten.

Set when the object is created (`init`), read-only after that.

## `MultiBattleFormat`

```csharp
public enum MultiBattleFormat
```

A multi battle's format, the build's `enum ADMG_MultiBattleFormat`.

| Value | Number | Meaning |
|---|---|---|
| `TwoVsTwo` | 1 | The player and a partner against two trainers (`multi_2_vs_2`). |
| `TwoVsOne` | 2 | The player and a partner against one trainer who sends out two Pokémon (`multi_2_vs_1`). |

## `MultiBattleRefusal`

```csharp
public enum MultiBattleRefusal
```

What `VAR_RESULT` holds after [`ScriptBuilder.StartMultiBattle`](ScriptBuilder.md#scriptbuilderstartmultibattlemultibattle-scriptlabel)
when the battle didn't start, the build's `enum ADMG_BattleRequestStatus`. When a battle did start and finish,
`VAR_RESULT` is its `B_OUTCOME_*` instead. The refusals start at `0x100`; the script `StartMultiBattle` writes treats
any result from `0x100` up as a refusal.

| Value | Number | Meaning |
|---|---|---|
| `InvalidFormat` | 256 | Not a format the game starts. |
| `InvalidPartner` | 257 | No such partner: `PARTNER_NONE`, or `PARTNER_COUNT` and above. |
| `InvalidOpponent` | 258 | `OpponentA` is `TRAINER_NONE`; for 2 vs 2, the second opponent is missing or the same trainer as the first; for 2 vs 1, a second opponent is given; or the game refuses an opponent in that role. |
| `NotEnoughPokemon` | 259 | None of the player's first three Pokémon can battle. |
| `Refused` | 260 | The battle start was refused after the checks. |
