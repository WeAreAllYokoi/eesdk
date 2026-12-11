# Species.cs

Source: `src/EmeraldExpansion.Sdk/Data/Species.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

Entries of the species table, `game.Species`, with their level-up learnsets and evolutions.

## `Evolution`

```csharp
public sealed record Evolution
```

One way a species evolves, a `struct Evolution`. Get them from [`SpeciesInfo.Evolutions`](#speciesinfoevolutions).

### `Evolution(int, int, int, IReadOnlyList<EvolutionCondition>)`

```csharp
public Evolution(int Method, int Param, int TargetSpecies, IReadOnlyList<EvolutionCondition> Conditions)
```

Describes an evolution. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Method` | `int` | The `EVO_` method. |
| `Param` | `int` | The method's parameter. |
| `TargetSpecies` | `int` | What it evolves into. |
| `Conditions` | `IReadOnlyList<EvolutionCondition>` | Its extra conditions. |

### `Evolution.Method`

```csharp
public int Method { get; init; }
```

The evolution method, an `EVO_` value, or a mod's own method number from `0x8000` up.

Set when the object is created (`init`), read-only after that.

### `Evolution.Param`

```csharp
public int Param { get; init; }
```

The method's parameter, such as a level or an item.

Set when the object is created (`init`), read-only after that.

### `Evolution.TargetSpecies`

```csharp
public int TargetSpecies { get; init; }
```

What the species evolves into, a `SPECIES_` ID.

Set when the object is created (`init`), read-only after that.

### `Evolution.Conditions`

```csharp
public IReadOnlyList<EvolutionCondition> Conditions { get; init; }
```

The evolution's extra conditions (its `params`), all of which must hold. It's empty when there are none.

Set when the object is created (`init`), read-only after that.

## `EvolutionCondition`

```csharp
public readonly record struct EvolutionCondition
```

An extra condition of an evolution, a `struct EvolutionParam`.

### `EvolutionCondition(int, int, int, int)`

```csharp
public EvolutionCondition(int Condition, int Arg1, int Arg2, int Arg3)
```

Describes a condition. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Condition` | `int` | The `IF_` condition. |
| `Arg1` | `int` | Its first argument. |
| `Arg2` | `int` | Its second argument. |
| `Arg3` | `int` | Its third argument. |

### `EvolutionCondition.Condition`

```csharp
public int Condition { get; init; }
```

The condition, an `IF_` value such as `IF_HOLD_ITEM`.

Set when the object is created (`init`), read-only after that.

### `EvolutionCondition.Arg1`

```csharp
public int Arg1 { get; init; }
```

The condition's first argument.

Set when the object is created (`init`), read-only after that.

### `EvolutionCondition.Arg2`

```csharp
public int Arg2 { get; init; }
```

The condition's second argument.

Set when the object is created (`init`), read-only after that.

### `EvolutionCondition.Arg3`

```csharp
public int Arg3 { get; init; }
```

The condition's third argument.

Set when the object is created (`init`), read-only after that.

## `LearnsetMove`

```csharp
public readonly record struct LearnsetMove
```

A move a species learns by level. Get them from [`SpeciesInfo.LevelUpLearnset`](#speciesinfoleveluplearnset).

### `LearnsetMove(int, int)`

```csharp
public LearnsetMove(int Move, int Level)
```

Describes the move. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Move` | `int` | The move. |
| `Level` | `int` | The level it's learned at. |

### `LearnsetMove.Move`

```csharp
public int Move { get; init; }
```

The move, a `MOVE_` ID.

Set when the object is created (`init`), read-only after that.

### `LearnsetMove.Level`

```csharp
public int Level { get; init; }
```

The level the move is learned at. 0 means it's learned on evolution.

Set when the object is created (`init`), read-only after that.

## `SpeciesInfo`

```csharp
public readonly struct SpeciesInfo
```

One species of the build, `gSpeciesInfo[id]`, read from the cartridge in place. The members mods use most are here.
Every member of the C struct is on [`View`](#speciesinfoview).

**Example:**

```csharp
var torchic = game.Species["SPECIES_TORCHIC"];
foreach (var move in torchic.LevelUpLearnset)
{
    mod.Log.Info($"Lv{move.Level}: {game.Moves[move.Move].Name}");
}
```

### `SpeciesInfo.Id`

```csharp
public int Id { get; }
```

The species ID. `SPECIES_BULBASAUR` is 1.

Read-only.

### `SpeciesInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `SpeciesInfo.View`

```csharp
public SpeciesInfoView View { get; }
```

Every member of `struct SpeciesInfo`, as [`SpeciesInfoView`](SpeciesInfoView.md#speciesinfoview).

Read-only.

### `SpeciesInfo.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `SPECIES_BULBASAUR`, or `null` if the source names none.

Read-only.

### `SpeciesInfo.Name`

```csharp
public string Name { get; }
```

The name the game shows (`speciesName`). It's decoded from the game's character encoding, so on a build without a
state layout in the SDK, reading it throws `NotSupportedException`.

Read-only.

### `SpeciesInfo.IsEnabled`

```csharp
public bool IsEnabled { get; }
```

Whether the build has the species, as the game's `IsSpeciesEnabled` decides: its base HP is above 0, or it's
`SPECIES_EGG`. Species the build's configuration leaves out are all zeros.

Read-only.

### `SpeciesInfo.BaseHP`

```csharp
public int BaseHP { get; }
```

Base HP.

Read-only.

### `SpeciesInfo.BaseAttack`

```csharp
public int BaseAttack { get; }
```

Base Attack.

Read-only.

### `SpeciesInfo.BaseDefense`

```csharp
public int BaseDefense { get; }
```

Base Defense.

Read-only.

### `SpeciesInfo.BaseSpeed`

```csharp
public int BaseSpeed { get; }
```

Base Speed.

Read-only.

### `SpeciesInfo.BaseSpAttack`

```csharp
public int BaseSpAttack { get; }
```

Base Special Attack.

Read-only.

### `SpeciesInfo.BaseSpDefense`

```csharp
public int BaseSpDefense { get; }
```

Base Special Defense.

Read-only.

### `SpeciesInfo.Type1`

```csharp
public int Type1 { get; }
```

The first type, a `TYPE_` ID.

Read-only.

### `SpeciesInfo.Type2`

```csharp
public int Type2 { get; }
```

The second type. For a single-type species, it's the same as [`Type1`](#speciesinfotype1).

Read-only.

### `SpeciesInfo.Abilities`

```csharp
public IReadOnlyList<int> Abilities { get; }
```

The ability slots, as `ABILITY_` IDs, with the hidden ability last. There are `NUM_ABILITY_SLOTS` of them, three on
Emerald Expansion, and 0 is an empty slot.

Read-only.

### `SpeciesInfo.CatchRate`

```csharp
public int CatchRate { get; }
```

The catch rate.

Read-only.

### `SpeciesInfo.ExpYield`

```csharp
public int ExpYield { get; }
```

The base experience yield.

Read-only.

### `SpeciesInfo.GenderRatio`

```csharp
public int GenderRatio { get; }
```

The gender ratio: 0 is always male (`MON_MALE`), 254 always female (`MON_FEMALE`) and 255 genderless
(`MON_GENDERLESS`). Anything else is the threshold for being female.

Read-only.

### `SpeciesInfo.EggCycles`

```csharp
public int EggCycles { get; }
```

How many egg cycles it takes to hatch.

Read-only.

### `SpeciesInfo.Friendship`

```csharp
public int Friendship { get; }
```

The friendship a newly caught one starts with.

Read-only.

### `SpeciesInfo.GrowthRate`

```csharp
public int GrowthRate { get; }
```

The growth rate, an index into the game's experience tables.

Read-only.

### `SpeciesInfo.NatDexNum`

```csharp
public int NatDexNum { get; }
```

The species' National Pokédex number.

Read-only.

### `SpeciesInfo.CryId`

```csharp
public int CryId { get; }
```

The species' cry (`cryId`).

Read-only.

### `SpeciesInfo.Height`

```csharp
public int Height { get; }
```

Height, in decimetres.

Read-only.

### `SpeciesInfo.Weight`

```csharp
public int Weight { get; }
```

Weight, in hectograms.

Read-only.

### `SpeciesInfo.LevelUpLearnset`

```csharp
public IReadOnlyList<LearnsetMove> LevelUpLearnset { get; }
```

The moves the species learns by level, in order, up to the game's `LEVEL_UP_MOVE_END`. As in the game's
`GetSpeciesLevelUpLearnset`, a species without a learnset of its own gets `SPECIES_NONE`'s.

Read-only.

**Warnings.** Throws `InvalidDataException` if the list has no end marker within `MOVES_COUNT_ALL` entries.

### `SpeciesInfo.Evolutions`

```csharp
public IReadOnlyList<Evolution> Evolutions { get; }
```

How the species evolves, in order, up to the game's `EVOLUTIONS_END`. It's empty when the species doesn't evolve.
Each evolution carries its extra conditions, up to `CONDITIONS_END`.

Read-only.

**Warnings.** Throws `InvalidDataException` if a list has no end marker where the layout says it ends.

### `SpeciesInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.
