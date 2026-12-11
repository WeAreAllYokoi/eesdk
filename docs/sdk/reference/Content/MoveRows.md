# MoveRows.cs

Source: `src/EmeraldExpansion.Sdk/Content/MoveRows.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

Helpers for two-turn and semi-invulnerable moves, for rows of [`ExpansionContent.Moves`](ExpansionContent.md#expansioncontentmoves)
and [`ExpansionContent.MoveEffects`](ExpansionContent.md#expansioncontentmoveeffects).

## `MoveRows`

```csharp
public static class MoveRows
```

Extension methods on `IRowWriter` for moves that take two turns, upstream's `EFFECT_TWO_TURNS_ATTACK`,
`EFFECT_SOLAR_BEAM` and `EFFECT_SEMI_INVULNERABLE`.

On the first turn the move charges, showing its charge message through `BattleScript_TwoTurnMoveCharging`. On the
second turn the effect's own battle script runs. Power Herb, and the move's own weather if it has one, skip the
charging turn. A move effect a mod adds can be two-turn or semi-invulnerable too.

Two things go together: the move effect row says the effect charges
([`SetTwoTurn`](#moverowssettwoturnirowwriter-bool)), and each move that uses it says what its charging turn looks like
([`SetTwoTurnAttack`](#moverowssettwoturnattackirowwriter-int-int) or
[`SetSemiInvulnerableAttack`](#moverowssetsemiinvulnerableattackirowwriter-expansiongame-int-semiinvulnerablephase)).

### `MoveRows.SetTwoTurn(IRowWriter, bool)`

```csharp
public static IRowWriter SetTwoTurn(this IRowWriter effect, bool semiInvulnerable = false)
```

Makes a move effect charge for a turn before it acts, by setting `twoTurnEffect`. With `semiInvulnerable`, the user is
also out of reach while it charges (`semiInvulnerableEffect`).

| Parameter | Type | Meaning |
|---|---|---|
| `effect` | `IRowWriter` | The move effect row being written. |
| `semiInvulnerable` | `bool` | Whether the user is out of reach during the charging turn. |

**Returns:** `effect`, for chaining.

**Default:** `semiInvulnerable` is `false`, which also clears `semiInvulnerableEffect`.

### `MoveRows.SetTwoTurnAttack(IRowWriter, int, int)`

```csharp
public static IRowWriter SetTwoTurnAttack(this IRowWriter move, int chargeStringId, int fireAtOnceInWeather = 0)
```

Sets a two-turn move's charging turn: the message, and optionally a weather in which the move doesn't charge. It
writes `argument.twoTurnAttack`, and sets its `state` to 0.

| Parameter | Type | Meaning |
|---|---|---|
| `move` | `IRowWriter` | The move row being written. |
| `chargeStringId` | `int` | The battle string shown on the charging turn, a `STRINGID_*` value of the build such as `STRINGID_PKMNTOOKSUNLIGHT`. |
| `fireAtOnceInWeather` | `int` | A `BATTLE_WEATHER_*` value in which the move fires at once, as Solar Beam does in sun. |

**Returns:** `move`, for chaining.

**Default:** `fireAtOnceInWeather` is 0, `BATTLE_WEATHER_NONE`: the move always charges.

### `MoveRows.SetSemiInvulnerableAttack(IRowWriter, ExpansionGame, int, SemiInvulnerablePhase)`

```csharp
public static IRowWriter SetSemiInvulnerableAttack(this IRowWriter move, ExpansionGame game, int chargeStringId, SemiInvulnerablePhase phase)
```

Sets a semi-invulnerable move's charging turn: the message, and where the user is meanwhile. The phase is written as
the running build numbers its `STATE_*` value, and the weather is set to none.

| Parameter | Type | Meaning |
|---|---|---|
| `move` | `IRowWriter` | The move row being written. |
| `game` | `ExpansionGame` | The running game, whose build numbers the phases. |
| `chargeStringId` | `int` | The battle string shown on the charging turn, a `STRINGID_*` value. |
| `phase` | `SemiInvulnerablePhase` | Where the user is during the charging turn. |

**Returns:** `move`, for chaining.

**Warnings.** Throws `ArgumentNullException` if `game` is null, `ArgumentOutOfRangeException` for a value outside
[`SemiInvulnerablePhase`](#semiinvulnerablephase), and `NotSupportedException` if the build has no such `STATE_*`.

**Example:**

```csharp
// dugHole is the build's STRINGID_PKMNDUGHOLE value
var burrow = game.Content.Add(ExpansionContent.Moves, "burrow", row => row
    .CopyFrom("MOVE_DIG")
    .SetText("name", "BURROW")
    .SetSemiInvulnerableAttack(game, dugHole, SemiInvulnerablePhase.Underground));
```

## `SemiInvulnerablePhase`

```csharp
public enum SemiInvulnerablePhase
```

Where a semi-invulnerable move's user is during its charging turn, the build's `enum SemiInvulnerableState`. Sky
Drop's and Commander's states belong to those moves and can't be chosen.

| Value | Number | Meaning |
|---|---|---|
| `Underground` | 0 | `STATE_UNDERGROUND`, as with Dig. Earthquake and Magnitude hit it, for double damage. |
| `Underwater` | 1 | `STATE_UNDERWATER`, as with Dive. Surf and Whirlpool hit it, for double damage. |
| `InTheAir` | 2 | `STATE_ON_AIR`, as with Fly and Bounce. Gust, Twister, Thunder, Sky Uppercut and Hurricane hit it. |
| `Vanished` | 3 | `STATE_PHANTOM_FORCE`, as with Phantom Force and Shadow Force. Nothing hits it. |
