# TrainerRows.cs

Source: `src/EmeraldExpansion.Sdk/Content/TrainerRows.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

Helpers for trainer rows and their party members, written the way upstream's `src/data/trainers.h` writes them, and
the settings for party pools.

## `PoolPick`

```csharp
public enum PoolPick
```

How party members are picked from a pool, upstream's `POOL_PICK_*`.

| Value | Number | Meaning |
|---|---|---|
| `Default` | 0 | `POOL_PICK_DEFAULT`: at random. |
| `Lowest` | 1 | `POOL_PICK_LOWEST`: the first eligible members, in pool order. |

## `PoolPrune`

```csharp
public enum PoolPrune
```

Which members are removed from a pool before picking, upstream's `POOL_PRUNE_*`.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | `POOL_PRUNE_NONE`: none. |
| `Test` | 1 | `POOL_PRUNE_TEST`. |
| `RandomTag` | 2 | `POOL_PRUNE_RANDOM_TAG`. |

## `PoolRuleset`

```csharp
public enum PoolRuleset
```

The rulesets the game has compiled in for party pools, upstream's `POOL_RULESET_*`.

| Value | Number | Meaning |
|---|---|---|
| `Basic` | 0 | `POOL_RULESET_BASIC`: at most one lead and one ace. |
| `Doubles` | 1 | `POOL_RULESET_DOUBLES`. |
| `WeatherSingles` | 2 | `POOL_RULESET_WEATHER_SINGLES`: needs a weather setter and a weather abuser. |
| `WeatherDoubles` | 3 | `POOL_RULESET_WEATHER_DOUBLES`. |
| `SupportDoubles` | 4 | `POOL_RULESET_SUPPORT_DOUBLES`. |

## `PoolTag`

```csharp
public enum PoolTag
```

Roles a member of a party pool can play, upstream's `MON_POOL_TAG_*`. Combine them with `|` and set them with
[`Tags`](#trainerrowstagsirowwriter-pooltag).

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | No role. |
| `Lead` | 1 | `MON_POOL_TAG_LEAD`: sent out first. The basic ruleset allows one. |
| `Ace` | 2 | `MON_POOL_TAG_ACE`: sent out last. The basic ruleset allows one. |
| `WeatherSetter` | 4 | `MON_POOL_TAG_WEATHER_SETTER`. |
| `WeatherAbuser` | 8 | `MON_POOL_TAG_WEATHER_ABUSER`. |
| `Support` | 16 | `MON_POOL_TAG_SUPPORT`. |
| `Tag6` | 32 | `MON_POOL_TAG_TAG6`. |
| `Tag7` | 64 | `MON_POOL_TAG_TAG7`. |
| `Tag8` | 128 | `MON_POOL_TAG_TAG8`. |

## `TrainerRows`

```csharp
public static class TrainerRows
```

Extension methods on `IRowWriter` for rows of [`ExpansionContent.Trainers`](ExpansionContent.md#expansioncontenttrainers)
(`struct Trainer`) and the members of their `party` (`struct TrainerMon`).

**Example:**

```csharp
game.Content.Add(ExpansionContent.Trainers, "rival-ace", row => row
    .CopyFrom("TRAINER_ROXANNE_1")
    .WithAiFlags(AiFlag.SmartTrainer)
    .WithAce()
    .SetList("party", TrainerTeams.FromShowdown(team)));
```

### `TrainerRows.Ivs(IRowWriter, int, int, int, int, int, int)`

```csharp
public static IRowWriter Ivs(this IRowWriter member, int hp, int attack, int defense, int speed, int spAttack, int spDefense)
```

Sets a party member's IVs, packed into `iv` at 5 bits each, as upstream's `TRAINER_PARTY_IVS` does. The arguments are
in that macro's order, with Speed fourth.

| Parameter | Type | Meaning |
|---|---|---|
| `member` | `IRowWriter` | The party member being written. |
| `hp` | `int` | HP IV, 0 to 31. |
| `attack` | `int` | Attack IV, 0 to 31. |
| `defense` | `int` | Defense IV, 0 to 31. |
| `speed` | `int` | Speed IV, 0 to 31. |
| `spAttack` | `int` | Special Attack IV, 0 to 31. |
| `spDefense` | `int` | Special Defense IV, 0 to 31. |

**Returns:** `member`, for chaining.

**Warnings.** Throws `ArgumentOutOfRangeException` if an IV is outside 0 to 31.

### `TrainerRows.Evs(IRowWriter, int, int, int, int, int, int)`

```csharp
public static IRowWriter Evs(this IRowWriter member, int hp, int attack, int defense, int speed, int spAttack, int spDefense)
```

Sets a party member's EVs. The arguments are in the order of upstream's `TRAINER_PARTY_EVS`, with Speed fourth. They're
stored as the six bytes that macro stores, which put Speed last: HP, Attack, Defense, Special Attack, Special Defense,
Speed.

| Parameter | Type | Meaning |
|---|---|---|
| `member` | `IRowWriter` | The party member being written. |
| `hp` | `int` | HP EVs, 0 to 255. |
| `attack` | `int` | Attack EVs, 0 to 255. |
| `defense` | `int` | Defense EVs, 0 to 255. |
| `speed` | `int` | Speed EVs, 0 to 255. |
| `spAttack` | `int` | Special Attack EVs, 0 to 255. |
| `spDefense` | `int` | Special Defense EVs, 0 to 255. |

**Returns:** `member`, for chaining.

**Warnings.** Throws `ArgumentOutOfRangeException` if an EV is outside 0 to 255. The total isn't checked.

### `TrainerRows.WithAiFlags(IRowWriter, AiFlag)`

```csharp
public static IRowWriter WithAiFlags(this IRowWriter trainer, AiFlag flags)
```

Adds AI options to the trainer's `aiFlags`. The options the row already has are kept: a patched base trainer's own,
or whatever `CopyFrom` copied. All 64 bits can be set.

| Parameter | Type | Meaning |
|---|---|---|
| `trainer` | `IRowWriter` | The trainer row being written. |
| `flags` | `AiFlag` | The options to add. |

**Returns:** `trainer`, for chaining.

### `TrainerRows.WithAce(IRowWriter)`

```csharp
public static IRowWriter WithAce(this IRowWriter trainer)
```

Gives the trainer an ace by adding [`AiFlag.AcePokemon`](AiFlag.md#aiflag). The game's switching then holds the last
party member back until it's the only one left, so put the ace last in the party. A pool trainer should also tag its
ace with [`PoolTag.Ace`](#pooltag).

| Parameter | Type | Meaning |
|---|---|---|
| `trainer` | `IRowWriter` | The trainer row being written. |

**Returns:** `trainer`, for chaining.

### `TrainerRows.Tags(IRowWriter, PoolTag)`

```csharp
public static IRowWriter Tags(this IRowWriter member, PoolTag tags)
```

Sets a party pool member's roles, `tags`.

| Parameter | Type | Meaning |
|---|---|---|
| `member` | `IRowWriter` | The party member being written. |
| `tags` | `PoolTag` | Its roles. |

**Returns:** `member`, for chaining.

### `TrainerRows.PartyPool(IRowWriter, int, IReadOnlyList<Action<IRowWriter>>, PoolRuleset, PoolPick, PoolPrune)`

```csharp
public static IRowWriter PartyPool(this IRowWriter trainer, int sendOut, IReadOnlyList<Action<IRowWriter>> pool, PoolRuleset ruleset = Basic, PoolPick pick = Default, PoolPrune prune = None)
```

Makes the trainer pick its party from a pool. The pool becomes the trainer's party data, and the game's
`DoTrainerPartyPool` chooses `sendOut` of its members for each battle, by the ruleset and the pick and prune rules.

It sets `poolSize` to the pool's length and then `partySize` to `sendOut`. The order matters, because writing the
party list sets `partySize` to the list's length.

| Parameter | Type | Meaning |
|---|---|---|
| `trainer` | `IRowWriter` | The trainer row being written. |
| `sendOut` | `int` | How many members go into battle, from 1 to the pool's size. |
| `pool` | `IReadOnlyList<Action<IRowWriter>>` | One writer per pool member, such as the result of [`TrainerTeams.FromShowdown`](TrainerTeams.md#trainerteamsfromshowdownstring). |
| `ruleset` | `PoolRuleset` | Which compiled ruleset decides what may be picked. |
| `pick` | `PoolPick` | How members are picked. |
| `prune` | `PoolPrune` | Which members are removed before picking. |

**Returns:** `trainer`, for chaining.

**Default:** `ruleset` is `Basic`, `pick` is `Default` (at random) and `prune` is `None`.

**Warnings.** Throws `ArgumentOutOfRangeException` if `sendOut` is below 1 or more than the pool holds, and
`ArgumentNullException` if `pool` is null. To make the random picks repeatable, see
[`TrainerPools.UseSeed`](TrainerAi.md#trainerpoolsuseseedexpansiongame-funcguestcontext-uint).

**Example:**

```csharp
var pool = TrainerTeams.FromShowdown(sixPokemon);
game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base("TRAINER_ROXANNE_1"),
    row => row.PartyPool(3, pool, PoolRuleset.Basic), copies: [1]);
```

`copies: [1]` writes only the normal-difficulty row. Build 46's easy and hard rows are empty, and a party written there
without the rest of the row gives the trainer no name, class or picture on those difficulties.
