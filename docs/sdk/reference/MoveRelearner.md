# MoveRelearner.cs

Source: `src/EmeraldExpansion.Sdk/MoveRelearner.cs`. Namespace: `EmeraldExpansion.Sdk`.

The move relearner from C#: which of its lists are offered, the moves each list offers a Pokémon, and rules from mods
that add or remove moves. Get it from [`ExpansionGame.MoveRelearner`](#expansiongamemoverelearner).

### `ExpansionGame.MoveRelearner`

```csharp
public GameMoveRelearner MoveRelearner { get; }
```

The move relearner's lists and their rules. See [`GameMoveRelearner`](#gamemoverelearner).

Read-only.

**Warnings.** Getting it checks [`GameMoveRelearner.Requirements`](#gamemoverelearnerrequirements), until a check
passes, and throws `InvalidOperationException` naming whatever the build lacks.

## `GameMoveRelearner`

```csharp
public sealed class GameMoveRelearner
```

The move relearner's lists, through the game's own collector, `ADMG_CollectRelearnerMoves`. The game builds every
list with it: the relearner's menu, the summary screen's "has moves to relearn" prompt, and the party menu's. So a rule
a mod adds changes all three.

Which lists the relearner offers depends on the game's options: `P_ENABLE_MOVE_RELEARNERS`, `P_TM_MOVES_RELEARNER`,
and the egg and tutor move flags (`P_FLAG_EGG_MOVES`, `P_FLAG_TUTOR_MOVES`).

The methods that call the game throw `ArgumentNullException` if `context` is null, and `InvalidOperationException` off
the game thread or with a context that isn't the current one. A list that isn't a `RelearnerList` throws
`ArgumentOutOfRangeException`.

**Example:**

```csharp
// Every Pokémon can relearn Protect from the level-up list
uint protect = (uint)game.Ids.Moves["MOVE_PROTECT"];
game.MoveRelearner.AddEligibility(RelearnerList.LevelUp, new AlwaysOffer(protect));

sealed class AlwaysOffer(uint move) : IRelearnerEligibility
{
    public void Adjust(RelearnerQuery query, IList<uint> moves) => moves.Add(move);
}
```

### `GameMoveRelearner.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the relearner API needs from the build: `ADMG_CollectRelearnerMoves`, `ADMG_IsRelearnerListActive`,
`GetBoxedMonPtr`, `GetBoxMonData2`, `GetLevelFromBoxMonExp` and `BoxMonKnowsMove`, and the constants
`MAX_RELEARNER_MOVES` and `MON_DATA_SPECIES`. They're checked when you get
[`ExpansionGame.MoveRelearner`](#expansiongamemoverelearner).

Read-only.

### `GameMoveRelearner.IsActive(GuestContext, RelearnerList)`

```csharp
public bool IsActive(GuestContext context, RelearnerList list)
```

Whether the relearner offers a list now, under the game's options. A relearner opened by a script offers every list.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `list` | `RelearnerList` | The list. |

**Returns:** `true` if the list is offered.

### `GameMoveRelearner.Moves(GuestContext, PokemonLocation, RelearnerList, bool)`

```csharp
public IReadOnlyList<uint> Moves(GuestContext context, PokemonLocation where, RelearnerList list, bool fromScript = false)
```

The moves a list offers a Pokémon now, with every mod's rules applied. They're in the game's order, before
`P_SORT_MOVES` sorts the menu, and there are at most `MAX_RELEARNER_MOVES`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `where` | `PokemonLocation` | The Pokémon. See [`PokemonLocation`](#pokemonlocation). |
| `list` | `RelearnerList` | The list. |
| `fromScript` | `bool` | Whether to build it as a script's relearner does, where TMs and HMs needn't be in the bag. |

**Returns:** the moves.

**Default:** `fromScript` is `false`.

**Warnings.** Throws `ArgumentOutOfRangeException` for a party slot beyond the party, or a box position that doesn't
exist. A location with neither a party slot nor a box, or a box or position above 255, throws `ArgumentException`
from the game call.

### `GameMoveRelearner.AddEligibility(RelearnerList, IRelearnerEligibility)`

```csharp
public void AddEligibility(RelearnerList list, IRelearnerEligibility rule)
```

Adds a rule for a list. The first rule installs the SDK's wrap of `ADMG_CollectRelearnerMoves`.

Each time the game builds the list, its own rules run first. Then each of your mod's rules for the list runs, in the
order you added them, and can add or remove moves. Then the SDK drops repeats, 0, and moves the Pokémon already knows,
and writes the result back in its new order.

| Parameter | Type | Meaning |
|---|---|---|
| `list` | `RelearnerList` | The list the rule is for. |
| `rule` | `IRelearnerEligibility` | The rule. |

**When it fires:** `rule.Adjust` runs on the game thread, inside the game's collector, whenever it builds that list.

**Warnings.** Throws `ArgumentNullException` if `rule` is null. A rule only sees the moves that fit in the game's list,
`MAX_RELEARNER_MOVES` of them. Moves it adds past that limit aren't shown. If `Adjust` throws, the game stops and names
your mod, as for any hook.

## `IRelearnerEligibility`

```csharp
public interface IRelearnerEligibility
```

A mod's rule for a relearner list, for
[`GameMoveRelearner.AddEligibility`](#gamemoverelearneraddeligibilityrelearnerlist-irelearnereligibility).

### `IRelearnerEligibility.Adjust(RelearnerQuery, IList<uint>)`

```csharp
void Adjust(RelearnerQuery query, IList<uint> moves)
```

Changes the moves a list offers. Add moves to offer them, in the order they'll be taught; remove moves to stop
offering them.

| Parameter | Type | Meaning |
|---|---|---|
| `query` | `RelearnerQuery` | The Pokémon and the list being built. |
| `moves` | `IList<uint>` | The moves the game's rules and earlier rules offer. Change it in place. |

**When it fires:** on the game thread, while the game builds the list. Moves the Pokémon already knows are dropped
afterwards, so there's no need to check.

## `PokemonLocation`

```csharp
public readonly record struct PokemonLocation
```

Which Pokémon a relearner query is about: one in a party slot, or one at a position in a PC box. Make one with
[`Party`](#pokemonlocationpartyint) or [`Stored`](#pokemonlocationstoredint-int).

### `PokemonLocation(int, int, int)`

```csharp
public PokemonLocation(int PartySlot = -1, int Box = -1, int Position = -1)
```

Describes a location. A party slot of 0 or more wins over a box.

| Parameter | Type | Meaning |
|---|---|---|
| `PartySlot` | `int` | The party slot, or −1. |
| `Box` | `int` | The PC box, or −1. |
| `Position` | `int` | The position in the box, or −1. |

**Default:** each argument you leave out is −1. But `default(PokemonLocation)` and `new PokemonLocation()` don't call
this constructor: they're all zeros, which is party slot 0.

### `PokemonLocation.PartySlot`

```csharp
public int PartySlot { get; init; }
```

The party slot, from 0, or −1 for a stored Pokémon.

Set when the object is created (`init`), read-only after that.

### `PokemonLocation.Box`

```csharp
public int Box { get; init; }
```

The PC box, from 0, or −1 for a party Pokémon.

Set when the object is created (`init`), read-only after that.

### `PokemonLocation.Position`

```csharp
public int Position { get; init; }
```

The position in the box, from 0, or −1 for a party Pokémon.

Set when the object is created (`init`), read-only after that.

### `PokemonLocation.Party(int)`

```csharp
public static PokemonLocation Party(int slot)
```

The Pokémon in a party slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The party slot, from 0. |

**Returns:** the location.

### `PokemonLocation.Stored(int, int)`

```csharp
public static PokemonLocation Stored(int box, int position)
```

The Pokémon at a position in a PC box.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box, from 0. |
| `position` | `int` | The position, from 0. |

**Returns:** the location.

## `RelearnerList`

```csharp
public enum RelearnerList
```

The relearner's lists, the build's `enum MoveRelearnerStates`. Every list leaves out moves the Pokémon already knows.

| Value | Number | Meaning |
|---|---|---|
| `LevelUp` | 0 | Level-up moves from the species' learnset, up to the Pokémon's level, or at every level with `P_ENABLE_ALL_LEVEL_UP_MOVES`. With `P_PRE_EVO_MOVES`, its pre-evolutions' too, up to the same level (`MOVE_RELEARNER_LEVEL_UP_MOVES`). |
| `Egg` | 1 | Egg moves of the species' earliest pre-evolution, or of the species itself when it has none (`MOVE_RELEARNER_EGG_MOVES`). |
| `Machine` | 2 | TM and HM moves the species can learn, from the machines the game counts as available (`MOVE_RELEARNER_TM_MOVES`). |
| `Tutor` | 3 | Tutor moves the species can learn (`MOVE_RELEARNER_TUTOR_MOVES`). |

## `RelearnerQuery`

```csharp
public sealed record RelearnerQuery
```

The list being built, for [`IRelearnerEligibility.Adjust`](#irelearnereligibilityadjustrelearnerquery-ilistuint).

### `RelearnerQuery(uint, uint, uint, RelearnerList, bool)`

```csharp
public RelearnerQuery(uint BoxMon, uint Species, uint Level, RelearnerList List, bool FromScript)
```

Describes the list. The SDK makes these from the game's call; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `BoxMon` | `uint` | The address of the Pokémon's stored record. |
| `Species` | `uint` | Its species. |
| `Level` | `uint` | Its level. |
| `List` | `RelearnerList` | The list. |
| `FromScript` | `bool` | Whether a script's relearner is building it. |

### `RelearnerQuery.BoxMon`

```csharp
public uint BoxMon { get; init; }
```

The address of the Pokémon's stored record, its `struct BoxPokemon`. For a party Pokémon, that's the start of its
party record.

Set when the object is created (`init`), read-only after that.

### `RelearnerQuery.Species`

```csharp
public uint Species { get; init; }
```

The Pokémon's species.

Set when the object is created (`init`), read-only after that.

### `RelearnerQuery.Level`

```csharp
public uint Level { get; init; }
```

The Pokémon's level, worked out from its experience.

Set when the object is created (`init`), read-only after that.

### `RelearnerQuery.List`

```csharp
public RelearnerList List { get; init; }
```

The list being built.

Set when the object is created (`init`), read-only after that.

### `RelearnerQuery.FromScript`

```csharp
public bool FromScript { get; init; }
```

Whether a script's relearner is building the list. For `Machine`, TMs and HMs then needn't be in the bag.

Set when the object is created (`init`), read-only after that.
