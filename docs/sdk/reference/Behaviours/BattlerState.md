# BattlerState.cs

Source: `src/EmeraldExpansion.Sdk/Behaviours/BattlerState.cs`. Namespace: `EmeraldExpansion.Sdk.Behaviours`.

Reading and changing the battlers in a battle, from a behaviour provider or a battle script function.

## `Battle`

```csharp
public static class Battle
```

The battle's battlers.

### `Battle.Battler(int)`

```csharp
public static BattlerState Battler(int index)
```

Gets a battler as it is now.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The battler, 0 to 3. |

**Returns:** the battler, read and changed in place in `gBattleMons`.

**Warnings.** Throws `ArgumentOutOfRangeException` if `index` is outside 0 to 3. Throws `InvalidOperationException`
on a build where behaviours aren't installed, which is any build without a battle layout in its descriptor. On a
registry-capable build the host installs them before mods load, so battlers can be read whether or not any mod claims
a behaviour.

**Example:**

```csharp
var battler = Battle.Battler(e.Battler);
if (battler.Hp < battler.MaxHp / 4) battler.SetStatStage(BattleStat.Defense, battler.StatStage(BattleStat.Defense) + 1);
```

## `BattleStat`

```csharp
public enum BattleStat
```

The game's battle stats, as indices for [`BattlerState.StatStage`](#battlerstatestatstagebattlestat). They match the
build's `enum Stat`.

| Value | Number | Meaning |
|---|---|---|
| `Hp` | 0 | `STAT_HP`. |
| `Attack` | 1 | `STAT_ATK`. |
| `Defense` | 2 | `STAT_DEF`. |
| `Speed` | 3 | `STAT_SPEED`. |
| `SpAttack` | 4 | `STAT_SPATK`. |
| `SpDefense` | 5 | `STAT_SPDEF`. |
| `Accuracy` | 6 | `STAT_ACC`. |
| `Evasion` | 7 | `STAT_EVASION`. |

## `BattlerState`

```csharp
public readonly struct BattlerState
```

One battler, a `struct BattlePokemon` in `gBattleMons`, read and changed in place.

Reads and writes cost the game no cycles. So when a behaviour provider changes a battler and then throws, the change
is undone exactly, as described under [`GameBehaviours`](GameBehaviours.md#gamebehaviours). Get one from
[`Battle.Battler`](#battlebattlerint).

### `BattlerState(uint)`

```csharp
public BattlerState(uint address)
```

A battler at an address. Use [`Battle.Battler`](#battlebattlerint) instead, which works out the address for you.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | Where the `struct BattlePokemon` is. |

### `BattlerState.Address`

```csharp
public uint Address { get; }
```

Where the battler's `struct BattlePokemon` is.

Read-only.

### `BattlerState.Species`

```csharp
public uint Species { get; }
```

The battler's species.

Read-only.

### `BattlerState.Ability`

```csharp
public uint Ability { get; }
```

The battler's ability as the battle has it now, which can differ from its usual one after a move such as Skill Swap.

Read-only.

### `BattlerState.Item`

```csharp
public uint Item { get; }
```

The battler's held item, or 0.

Read-only.

### `BattlerState.Hp`

```csharp
public int Hp { get; }
```

The battler's current HP. Change it with [`SetHp`](#battlerstatesethpint).

Read-only.

### `BattlerState.MaxHp`

```csharp
public int MaxHp { get; }
```

The battler's maximum HP.

Read-only.

### `BattlerState.Level`

```csharp
public int Level { get; }
```

The battler's level.

Read-only.

### `BattlerState.Move(int)`

```csharp
public uint Move(int index)
```

The move in one of the battler's move slots.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The slot, 0 to 3. |

**Returns:** the move's ID, or 0 for an empty slot.

### `BattlerState.StatStage(BattleStat)`

```csharp
public int StatStage(BattleStat stat)
```

One of the battler's stat stages.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `BattleStat` | The stat. |

**Returns:** the stage, from 0 to 12. 6 is unchanged (`DEFAULT_STAT_STAGE`), 7 is +1, 5 is −1.

### `BattlerState.SetStatStage(BattleStat, int)`

```csharp
public void SetStatStage(BattleStat stat, int stage)
```

Sets one of the battler's stat stages, in place. A value below 0 is stored as 0, and one above 12 as 12
(`MAX_STAT_STAGE`).

This only changes the number. The game shows no animation or message for it; start a battle script for that.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `BattleStat` | The stat. |
| `stage` | `int` | The new stage, 0 to 12, where 6 is unchanged. |

### `BattlerState.SetHp(int)`

```csharp
public void SetHp(int hp)
```

Sets the battler's HP, in place. A value below 0 is stored as 0, and one above the battler's maximum HP as its maximum.

This only changes the number, the same as [`SetStatStage`](#battlerstatesetstatstagebattlestat-int): the game shows no
animation or message for it.

| Parameter | Type | Meaning |
|---|---|---|
| `hp` | `int` | The new HP. |
