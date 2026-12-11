# Moves.cs

Source: `src/EmeraldExpansion.Sdk/Data/Moves.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

Entries of the move table, `game.Moves`, and of the battle move effect table, `game.BattleMoveEffects`. Each is read
from the cartridge in place.

## `BattleMoveEffectInfo`

```csharp
public readonly struct BattleMoveEffectInfo
```

One battle move effect of the build, `gBattleMoveEffects[id]`: the effect's battle script and its flags. The layout
has no names for effect IDs, so look an effect up by the number in a move's [`Effect`](#moveinfoeffect). Every member
of the C struct is on [`View`](#battlemoveeffectinfoview).

**Example:**

```csharp
var effect = game.BattleMoveEffects[game.Moves["MOVE_SOLAR_BEAM"].Effect];
mod.Log.Info($"Solar Beam's effect is two-turn: {effect.IsTwoTurnEffect}");
```

### `BattleMoveEffectInfo.Id`

```csharp
public int Id { get; }
```

The effect's ID, an `enum BattleMoveEffects` value.

Read-only.

### `BattleMoveEffectInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `BattleMoveEffectInfo.View`

```csharp
public BattleMoveEffectView View { get; }
```

Every member of `struct BattleMoveEffect`, as [`BattleMoveEffectView`](BattleMoveEffectView.md#battlemoveeffectview).

Read-only.

### `BattleMoveEffectInfo.BattleScript`

```csharp
public uint BattleScript { get; }
```

The guest address of the battle script the effect runs.

Read-only.

### `BattleMoveEffectInfo.BattleTvScore`

```csharp
public int BattleTvScore { get; }
```

The effect's Battle TV score, a 3-bit value.

Read-only.

### `BattleMoveEffectInfo.BattleFactoryStyle`

```csharp
public int BattleFactoryStyle { get; }
```

The effect's Battle Factory style, a 4-bit value.

Read-only.

### `BattleMoveEffectInfo.EncourageEncore`

```csharp
public bool EncourageEncore { get; }
```

Whether the AI favours Encore after this effect.

Read-only.

### `BattleMoveEffectInfo.IsTwoTurnEffect`

```csharp
public bool IsTwoTurnEffect { get; }
```

Whether the effect takes two turns.

Read-only.

### `BattleMoveEffectInfo.IsSemiInvulnerableEffect`

```csharp
public bool IsSemiInvulnerableEffect { get; }
```

Whether the user is semi-invulnerable while it charges.

Read-only.

### `BattleMoveEffectInfo.UsesProtectCounter`

```csharp
public bool UsesProtectCounter { get; }
```

Whether the effect uses the protect counter.

Read-only.

### `BattleMoveEffectInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** `battle move effect <id> at <address>`.

## `MoveInfo`

```csharp
public readonly struct MoveInfo
```

One move of the build, `gMovesInfo[id]`. The members mods use most are here. Every member of the C struct, including
its flags and battle arguments, is on [`View`](#moveinfoview).

### `MoveInfo.Id`

```csharp
public int Id { get; }
```

The move's ID. `MOVE_POUND` is 1.

Read-only.

### `MoveInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `MoveInfo.View`

```csharp
public MoveInfoView View { get; }
```

Every member of `struct MoveInfo`, as [`MoveInfoView`](MoveInfoView.md#moveinfoview).

Read-only.

### `MoveInfo.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `MOVE_TACKLE`, or `null` if the source names none.

Read-only.

### `MoveInfo.Name`

```csharp
public string? Name { get; }
```

The name the game shows, or `null` when the move has none. It's decoded from the game's character encoding, so on a
build without a state layout in the SDK, reading a name that exists throws `NotSupportedException`.

Read-only.

### `MoveInfo.Effect`

```csharp
public int Effect { get; }
```

The move's battle effect, an index into [`ExpansionGame.BattleMoveEffects`](../ExpansionGame.Data.md#expansiongamebattlemoveeffects).

Read-only.

### `MoveInfo.Type`

```csharp
public int Type { get; }
```

The move's type, a `TYPE_` ID.

Read-only.

### `MoveInfo.Category`

```csharp
public int Category { get; }
```

The damage category: `DAMAGE_CATEGORY_PHYSICAL`, `DAMAGE_CATEGORY_SPECIAL` or `DAMAGE_CATEGORY_STATUS`.

Read-only.

### `MoveInfo.Power`

```csharp
public int Power { get; }
```

The base power, which is 0 for status moves.

Read-only.

### `MoveInfo.Accuracy`

```csharp
public int Accuracy { get; }
```

The accuracy, in percent. 0 means the move never misses.

Read-only.

### `MoveInfo.Target`

```csharp
public int Target { get; }
```

Which battlers the move targets, an `enum MoveTarget` value such as `TARGET_SELECTED` or `TARGET_SMART`. The values
are a plain list, not bit flags.

Read-only.

### `MoveInfo.Pp`

```csharp
public int Pp { get; }
```

The move's base PP.

Read-only.

### `MoveInfo.Priority`

```csharp
public int Priority { get; }
```

The move's priority, from −7 to 7.

Read-only.

### `MoveInfo.StrikeCount`

```csharp
public int StrikeCount { get; }
```

How many times the move strikes, for moves that strike a fixed number of times. It's the raw `strikeCount`, so it's 0
for the many moves that don't set it.

Read-only.

### `MoveInfo.CriticalHitStage`

```csharp
public int CriticalHitStage { get; }
```

The critical-hit stage the move adds.

Read-only.

### `MoveInfo.MakesContact`

```csharp
public bool MakesContact { get; }
```

Whether the move makes contact.

Read-only.

### `MoveInfo.AdditionalEffectCount`

```csharp
public int AdditionalEffectCount { get; }
```

How many additional effects the move has (`numAdditionalEffects`).

Read-only.

### `MoveInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.
