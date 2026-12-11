# ExpansionGame.Data.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Data.cs`. Namespace: `EmeraldExpansion.Sdk`.

The build's data tables, read where the game keeps them, and its type chart. The tables' own pages are under
[`Data/`](Data/Tables.md#datatablet).

Getting a table checks [`Capabilities.Data`](Capabilities.md#capabilitiesdata), until a check passes: the table
symbols, and the members the typed entries read, with their API types. Every table throws `InvalidOperationException`
if the build lacks one of them, and `NotSupportedException` if the build has no API descriptor. A table getter also
throws `InvalidDataException` if the build's layout doesn't describe the symbol as a one-dimensional table.

### `ExpansionGame.Species`

```csharp
public DataTable<SpeciesInfo> Species { get; }
```

The build's species, `gSpeciesInfo`, by `SPECIES_` ID or name: base stats, types, abilities, the name the game shows,
the level-up learnset and evolutions. IDs run from `SPECIES_NONE` to `NUM_SPECIES`, and the build leaves some out
([`SpeciesInfo.IsEnabled`](Data/Species.md#speciesinfoisenabled)). See [`SpeciesInfo`](Data/Species.md#speciesinfo).

Read-only.

**Example:**

```csharp
var mudkip = game.Species["SPECIES_MUDKIP"];
foreach (var move in mudkip.LevelUpLearnset)
    mod.Log.Info($"Lv{move.Level}: {game.Moves[move.Move].Name}");
```

### `ExpansionGame.Moves`

```csharp
public DataTable<MoveInfo> Moves { get; }
```

The build's moves, `gMovesInfo`, by `MOVE_` ID or name, Z-Moves and Max Moves included. See
[`MoveInfo`](Data/Moves.md#moveinfo).

Read-only.

### `ExpansionGame.Items`

```csharp
public DataTable<ItemInfo> Items { get; }
```

The build's items, `gItemsInfo`, by `ITEM_` ID or name. See [`ItemInfo`](Data/Items.md#iteminfo).

Read-only.

### `ExpansionGame.Abilities`

```csharp
public DataTable<AbilityInfo> Abilities { get; }
```

The build's abilities, `gAbilitiesInfo`, by `ABILITY_` ID or name.

Read-only.

### `ExpansionGame.Types`

```csharp
public DataTable<TypeInfo> Types { get; }
```

The build's types, `gTypesInfo`, by `TYPE_` ID or name. See [`TypeInfo`](Data/TypeChart.md#typeinfo). The type chart
is [`TypeEffectiveness`](#expansiongametypeeffectivenessint-int).

Read-only.

### `ExpansionGame.Natures`

```csharp
public DataTable<NatureInfo> Natures { get; }
```

The build's natures, `gNaturesInfo`, by `NATURE_` ID or name.

Read-only.

### `ExpansionGame.Trainers`

```csharp
public TrainerTable Trainers { get; }
```

The build's Hoenn trainers and their parties, as the `DIFFICULTY_NORMAL` row of `gTrainers` has them. The ADMG
Kanto trainers aren't here. See [`TrainerTable`](Data/Trainers.md#trainertable).

Read-only.

### `ExpansionGame.WildEncounters`

```csharp
public WildEncounterTable WildEncounters { get; }
```

The build's wild Pokémon by map, `gWildMonHeaders`. See [`WildEncounterTable`](Data/WildEncounters.md#wildencountertable).

Read-only.

### `ExpansionGame.BattleMoveEffects`

```csharp
public DataTable<BattleMoveEffectInfo> BattleMoveEffects { get; }
```

The build's battle move effects, `gBattleMoveEffects`, by the effect ID a move carries
([`MoveInfo.Effect`](Data/Moves.md#moveinfoeffect)). The layout has no names for effect IDs, so look them up by
number.

Read-only.

### `ExpansionGame.TypeEffectiveness(int, int)`

```csharp
public double TypeEffectiveness(int attackingType, int defendingType)
```

How effective a move of one type is against a Pokémon of another, from the game's type chart,
`gTypeEffectivenessTable[attacker][defender]`. The chart stores fixed-point values (`uq4_12_t`, where 4096 is 1×); this
returns them as multipliers, which are 0, 0.5, 1 or 2 for the standard types.

It reads the build's own chart. Abilities, items and the like aren't taken into account, and neither is an Inverse
Battle, which the game works out from the chart in its own code.

| Parameter | Type | Meaning |
|---|---|---|
| `attackingType` | `int` | The move's type, a `TYPE_` ID. |
| `defendingType` | `int` | The defending Pokémon's type, a `TYPE_` ID. |

**Returns:** the multiplier.

**Warnings.** Before the content is composed, as the game starts, the chart covers the build's own
`NUMBER_OF_MON_TYPES` types. When mods add types or set pairs, composing moves the chart and widens it to every type,
the added ones included, and this reads it there.

Throws `ArgumentOutOfRangeException` for a type that isn't in the chart: the chart covers its types from 0. Throws `InvalidDataException` if the build's layout doesn't describe `gTypeEffectivenessTable` as a
square table of fixed-point values. Until a call succeeds, each call also checks
[`Capabilities.Data`](Capabilities.md#capabilitiesdata), with the tables' exceptions.

**Example:**

```csharp
double fireOnGrass = game.TypeEffectiveness(game.Ids.Types["TYPE_FIRE"], game.Ids.Types["TYPE_GRASS"]);  // 2
```

### `ExpansionGame.TypeEffectiveness(string, string)`

```csharp
public double TypeEffectiveness(string attackingType, string defendingType)
```

[`TypeEffectiveness`](#expansiongametypeeffectivenessint-int) by `TYPE_` names, such as
`TypeEffectiveness("TYPE_FIRE", "TYPE_GRASS")`.

| Parameter | Type | Meaning |
|---|---|---|
| `attackingType` | `string` | The move's type, a `TYPE_` name. |
| `defendingType` | `string` | The defending Pokémon's type, a `TYPE_` name. |

**Returns:** the multiplier.

**Warnings.** Throws `ArgumentNullException` if either is null, and `KeyNotFoundException` if the build has no such
type name, plus the exceptions of the other overload.
