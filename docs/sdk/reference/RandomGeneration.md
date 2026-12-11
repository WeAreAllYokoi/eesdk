# RandomGeneration.cs

Source: `src/EmeraldExpansion.Sdk/RandomGeneration.cs`. Namespace: `EmeraldExpansion.Sdk`.

Expansion's random species and item generation, with rulesets that mods define: which species or items a draw picks
from and which it leaves out. Get it from [`ExpansionGame.RandomGeneration`](#expansiongamerandomgeneration).

### `ExpansionGame.RandomGeneration`

```csharp
public GameRandomGeneration RandomGeneration { get; }
```

Random species and item generation. See [`GameRandomGeneration`](#gamerandomgeneration).

Read-only.

**Warnings.** Getting it checks [`GameRandomGeneration.Requirements`](#gamerandomgenerationrequirements), until a check
passes, and throws `InvalidOperationException` naming whatever the build lacks.

## `GameRandomGeneration`

```csharp
public sealed class GameRandomGeneration
```

Random species and item generation, through the game's own `GetRandomSpecies`, `GetRandomItem` and `GetRandomBall`.

A mod defines a ruleset while it loads. Once mods have loaded, each ruleset gets an option ID after the game's own,
in the sorted order of every mod's ruleset keys, so the same mods give the same IDs in every session. Scripts pass the
ID to `getrandomspecies` and `getrandomitem`; C# passes the ruleset to
[`GenerateSpecies`](#gamerandomgenerationgeneratespeciesguestcontext-randomruleset-uint-uint) and
[`GenerateItem`](#gamerandomgenerationgenerateitemguestcontext-randomruleset-uint-uint). The SDK answers the game's
lookup of an option ID's options (`ADMG_GetRandomSpeciesOptions`, `ADMG_GetRandomItemOptions`) for every mod's ruleset.

The game draws with its own random numbers, so a draw comes out the same on every machine with the same mods and seed.

The methods that take a context throw `ArgumentNullException` if it's null, and `InvalidOperationException` off the
game thread or with a context that isn't the current one.

Rulesets last until the game is closed: a soft reset keeps them and their [`OptionId`](#randomrulesetoptionid), because
mods don't load again after a reset.

**Example:**

```csharp
// While the mod loads
var starters = game.RandomGeneration.DefineSpecies("starters", new SpeciesRuleset
{
    Pool = [new((uint)game.Ids.Species["SPECIES_TREECKO"]), new((uint)game.Ids.Species["SPECIES_TORCHIC"]), new((uint)game.Ids.Species["SPECIES_MUDKIP"])],
});

// Later, on the game thread
var result = game.RandomGeneration.GenerateSpecies(ctx, starters);
```

### `GameRandomGeneration.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What generation needs from the build: `GetRandomSpecies`, `GetRandomItem` and `GetRandomBall`, the option lookups
and the candidate counters, members of `RandomSpeciesGeneratorOptions`, `RandomItemGeneratorOptions` and
`FilterFuncArgs`, and the constants `RANDOM_SPECIES_OPTIONS_COUNT`, `RANDOM_ITEM_OPTIONS_COUNT`, `FILTER_FUNC_ARG_NONE`
and `RANDOM_MON_DEX_HOENN`. They're checked when you get [`ExpansionGame.RandomGeneration`](#expansiongamerandomgeneration).

Read-only.

### `GameRandomGeneration.DefineSpecies(string, SpeciesRuleset)`

```csharp
public RandomRuleset DefineSpecies(string name, SpeciesRuleset rules)
```

Defines a species ruleset, keyed `your-mod-id:name`. Call it while your mod loads. The key always includes your mod's
ID, so no other mod can define the same ruleset. If your mod defines the same name again, the later
definition replaces the earlier one.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The ruleset's name within your mod. |
| `rules` | `SpeciesRuleset` | What it draws from. See [`SpeciesRuleset`](#speciesruleset). |

**Returns:** the ruleset. See [`RandomRuleset`](#randomruleset).

**Warnings.** Throws:

- `ArgumentNullException` if `rules` is null, and `ArgumentException` if `name` is null or blank;
- `ArgumentException` for a pool with no entries or more than 2047 after weighting, a weight below 1, more than 2047
  banned species, or the `HeldItemsOnly` filter;
- `InvalidOperationException` once the game has started.

### `GameRandomGeneration.DefineItems(string, ItemRuleset)`

```csharp
public RandomRuleset DefineItems(string name, ItemRuleset rules)
```

Defines an item ruleset, keyed `your-mod-id:name`, as [`DefineSpecies`](#gamerandomgenerationdefinespeciesstring-speciesruleset)
does.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The ruleset's name within your mod. |
| `rules` | `ItemRuleset` | What it draws from. See [`ItemRuleset`](#itemruleset). |

**Returns:** the ruleset.

**Warnings.** The same as `DefineSpecies`, except that a pool holds 1 to 65535 entries after weighting, at most 65535
hold effects can be banned, and the `BaseStatTotal` filter is the one refused.

### `GameRandomGeneration.BuiltIn(string)`

```csharp
public RandomRuleset BuiltIn(string sourceName)
```

One of the game's own rulesets, by its source name, such as `SPECIES_GENERATOR_NO_SUPERMONS` or
`ITEM_GENERATOR_STANDARD`.

| Parameter | Type | Meaning |
|---|---|---|
| `sourceName` | `string` | The constant's name. |

**Returns:** the ruleset.

**Warnings.** Throws `KeyNotFoundException` if the descriptor has no such constant, and `ArgumentException` if the name
starts with neither `SPECIES_GENERATOR_` nor `ITEM_GENERATOR_`.

### `GameRandomGeneration.GenerateSpecies(GuestContext, RandomRuleset, uint, uint)`

```csharp
public RandomResult GenerateSpecies(GuestContext context, RandomRuleset ruleset, uint arg1 = 4294967295, uint arg2 = 4294967295)
```

Draws a species with the game's own generator. The game's random numbers move on as the game's own draws would move
them.

The SDK counts the candidates first, which uses no random numbers. With none, it doesn't ask the game to draw, since
the game would stop on its own error.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `ruleset` | `RandomRuleset` | A species ruleset. |
| `arg1` | `uint` | The filter's first argument, or `uint.MaxValue` for none. |
| `arg2` | `uint` | The filter's second argument, or `uint.MaxValue` for none. |

**Returns:** the result. See [`RandomResult`](#randomresult).

**Default:** both arguments are `uint.MaxValue`. For a `BaseStatTotal` ruleset, giving neither uses its own centre and
leniency; otherwise "none" is passed to the game as `FILTER_FUNC_ARG_NONE`.

**Warnings.** Throws `ArgumentException` for an item ruleset, and what [`OptionId`](#randomrulesetoptionid) throws.

### `GameRandomGeneration.GenerateItem(GuestContext, RandomRuleset, uint, uint)`

```csharp
public RandomResult GenerateItem(GuestContext context, RandomRuleset ruleset, uint arg1 = 4294967295, uint arg2 = 4294967295)
```

Draws an item with the game's own generator, as [`GenerateSpecies`](#gamerandomgenerationgeneratespeciesguestcontext-randomruleset-uint-uint)
draws a species.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `ruleset` | `RandomRuleset` | An item ruleset. |
| `arg1` | `uint` | The filter's first argument, or `uint.MaxValue` for none. |
| `arg2` | `uint` | The filter's second argument, or `uint.MaxValue` for none. |

**Returns:** the result.

**Default:** both arguments are `uint.MaxValue`.

**Warnings.** Throws `ArgumentException` for a species ruleset, and what `OptionId` throws.

### `GameRandomGeneration.CountSpecies(GuestContext, RandomRuleset, uint, uint)`

```csharp
public uint CountSpecies(GuestContext context, RandomRuleset ruleset, uint arg1 = 4294967295, uint arg2 = 4294967295)
```

How many species a ruleset allows, without drawing. The game's random numbers are untouched.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `ruleset` | `RandomRuleset` | The ruleset. |
| `arg1` | `uint` | The filter's first argument, or `uint.MaxValue` for none. |
| `arg2` | `uint` | The filter's second argument, or `uint.MaxValue` for none. |

**Returns:** the number of species.

**Default:** both arguments are `uint.MaxValue`.

**Warnings.** What `OptionId` throws. It doesn't check that the ruleset is a species one.

### `GameRandomGeneration.CountItems(GuestContext, RandomRuleset, uint, uint)`

```csharp
public uint CountItems(GuestContext context, RandomRuleset ruleset, uint arg1 = 4294967295, uint arg2 = 4294967295)
```

How many items a ruleset allows, without drawing.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `ruleset` | `RandomRuleset` | The ruleset. |
| `arg1` | `uint` | The filter's first argument, or `uint.MaxValue` for none. |
| `arg2` | `uint` | The filter's second argument, or `uint.MaxValue` for none. |

**Returns:** the number of items.

**Default:** both arguments are `uint.MaxValue`.

**Warnings.** What `OptionId` throws. It doesn't check that the ruleset is an item one.

### `GameRandomGeneration.RandomBall(GuestContext)`

```csharp
public uint RandomBall(GuestContext context)
```

A random Poké Ball, as the game picks one for `BALL_RANDOM`: any ball from the Poké Ball up. It uses the game's random
numbers.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the ball.

## `ItemRuleset`

```csharp
public sealed record ItemRuleset
```

Which items a ruleset draws from, as the game's `RandomItemGeneratorOptions`.

### `ItemRuleset.Pool`

```csharp
public IReadOnlyList<WeightedId>? Pool { get; init; }
```

The items to draw from, or `null` for every item. An `ITEM_NONE` entry weights "no item". There can be at most 65535
after weighting.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `ItemRuleset.BannedHoldEffects`

```csharp
public IReadOnlyList<uint> BannedHoldEffects { get; init; }
```

Hold effects the drawn item must not have.

**Default:** empty.

Set when the object is created (`init`), read-only after that.

### `ItemRuleset.Filter`

```csharp
public RandomFilter? Filter { get; init; }
```

A filter every candidate must pass, or `null` for none: [`HeldItemsOnly`](#randomfilterhelditemsonly) or
[`Custom`](#randomfiltercustomfuncuint-bool).

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

## `RandomFilter`

```csharp
public abstract record RandomFilter
```

A filter the game calls for each candidate: `true` keeps it. Make one with the static members.

### `RandomFilter.BaseStatTotal(ushort, ushort)`

```csharp
public static RandomFilter BaseStatTotal(ushort centre, ushort leniency)
```

Species whose base species' stat total is within `leniency` of `centre`, with the game's own `IsInBstRangeFilterFunc`.
For species rulesets only.

| Parameter | Type | Meaning |
|---|---|---|
| `centre` | `ushort` | The stat total aimed at. |
| `leniency` | `ushort` | How far from it a species may be. |

**Returns:** the filter.

### `RandomFilter.HeldItemsOnly`

```csharp
public static RandomFilter HeldItemsOnly { get; }
```

Items with a hold effect, with the game's own `IsHeldItemFilterFunc`. For item rulesets only.

Read-only.

### `RandomFilter.Custom(Func<uint, bool>)`

```csharp
public static RandomFilter Custom(Func<uint, bool> keep)
```

Your mod's own test of a candidate ID, registered as a native function.

| Parameter | Type | Meaning |
|---|---|---|
| `keep` | `Func<uint, bool>` | Gets a candidate's ID, and returns whether to keep it. |

**Returns:** the filter.

**When it fires:** on the game thread, inside the game's search, possibly once per pool entry for each draw.

**Warnings.** Throws `ArgumentNullException` if `keep` is null. `keep` must not change the game's state or use its
random numbers. If it throws, the game stops and names your mod.

## `RandomGenerationStatus`

```csharp
public enum RandomGenerationStatus
```

Why a generation returned what it did.

| Value | Number | Meaning |
|---|---|---|
| `Generated` | 0 | The game picked a candidate. |
| `NoEligibleCandidate` | 1 | The ruleset allows no candidate at all; the game wasn't asked to draw. |
| `SearchExhausted` | 2 | There are candidates, but the game's sampled search of a large pool gave up: it draws as many times as the pool is long, and reports it as an error. Drawing again may succeed; the SDK never retries by itself. |

## `RandomResult`

```csharp
public sealed record RandomResult
```

A generated species or item.

### `RandomResult(RandomGenerationStatus, uint, uint)`

```csharp
public RandomResult(RandomGenerationStatus Status, uint Id, uint EligibleCount)
```

Describes a result. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Status` | `RandomGenerationStatus` | What happened. |
| `Id` | `uint` | The species or item, or 0. |
| `EligibleCount` | `uint` | How many candidates the ruleset allows. |

### `RandomResult.Status`

```csharp
public RandomGenerationStatus Status { get; init; }
```

What happened. See [`RandomGenerationStatus`](#randomgenerationstatus).

Set when the object is created (`init`), read-only after that.

### `RandomResult.Id`

```csharp
public uint Id { get; init; }
```

The species or item drawn, or 0 unless it's `Generated`.

Set when the object is created (`init`), read-only after that.

### `RandomResult.EligibleCount`

```csharp
public uint EligibleCount { get; init; }
```

How many candidates the ruleset allows.

Set when the object is created (`init`), read-only after that.

## `RandomRuleset`

```csharp
public sealed class RandomRuleset
```

A species or item ruleset: a mod's own, or one of the game's own option IDs.

### `RandomRuleset.Key`

```csharp
public string Key { get; }
```

The ruleset's name: `mod-id:name` for a mod's own, or the game's source name, such as
`SPECIES_GENERATOR_NO_SUPERMONS`, for a built-in one.

Read-only.

### `RandomRuleset.IsSpecies`

```csharp
public bool IsSpecies { get; }
```

`true` for a species ruleset, `false` for an item ruleset.

Read-only.

### `RandomRuleset.OptionId`

```csharp
public uint OptionId { get; }
```

The option ID the game takes, the one `getrandomspecies` and `getrandomitem` are given. It's the same for the same
mods in every session.

Read-only.

**Warnings.** For a mod's ruleset, it's known only once mods have loaded: before that, it throws
`InvalidOperationException`. It also throws `InvalidOperationException` if mods define more rulesets than a script's
16-bit option can hold.

## `SpeciesRuleset`

```csharp
public sealed record SpeciesRuleset
```

Which species a ruleset draws from and which it refuses, as the game's `RandomSpeciesGeneratorOptions`.

### `SpeciesRuleset.Pool`

```csharp
public IReadOnlyList<WeightedId>? Pool { get; init; }
```

The species to draw from, or `null` for a Pokédex: the national one, or the Hoenn one with
[`HoennDex`](#speciesrulesethoenndex). There can be at most 2047 after weighting.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.HoennDex`

```csharp
public bool HoennDex { get; init; }
```

Whether to draw from the Hoenn Pokédex instead of the national one, when there's no `Pool`.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.BannedSpecies`

```csharp
public IReadOnlyList<uint> BannedSpecies { get; init; }
```

Species to refuse, compared by base species as the game does. At most 2047.

**Default:** empty.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.BanRestrictedLegendary`

```csharp
public bool BanRestrictedLegendary { get; init; }
```

Refuses species the game marks as restricted legendaries (`isRestrictedLegendary`).

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.BanMythical`

```csharp
public bool BanMythical { get; init; }
```

Refuses species the game marks as mythical (`isMythical`).

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.BanSubLegendary`

```csharp
public bool BanSubLegendary { get; init; }
```

Refuses species the game marks as sub-legendaries (`isSubLegendary`).

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.BanUltraBeast`

```csharp
public bool BanUltraBeast { get; init; }
```

Refuses species the game marks as Ultra Beasts (`isUltraBeast`).

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.BanParadox`

```csharp
public bool BanParadox { get; init; }
```

Refuses species the game marks as Paradox Pokémon (`isParadox`).

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.RandomizeForms`

```csharp
public bool RandomizeForms { get; init; }
```

Whether to pick one of the drawn species' allowed forms at random.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `SpeciesRuleset.Filter`

```csharp
public RandomFilter? Filter { get; init; }
```

A filter every candidate must pass, or `null` for none: [`BaseStatTotal`](#randomfilterbasestattotalushort-ushort) or
[`Custom`](#randomfiltercustomfuncuint-bool).

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

## `WeightedId`

```csharp
public readonly record struct WeightedId
```

A pool entry. A weight of *n* repeats it *n* times, as the game's own pools weight entries.

### `WeightedId(uint, int)`

```csharp
public WeightedId(uint Id, int Weight = 1)
```

Describes an entry.

| Parameter | Type | Meaning |
|---|---|---|
| `Id` | `uint` | The species or item. |
| `Weight` | `int` | How many times it counts, 1 or more. |

**Default:** `Weight` is 1.

### `WeightedId.Id`

```csharp
public uint Id { get; init; }
```

The species or item.

Set when the object is created (`init`), read-only after that.

### `WeightedId.Weight`

```csharp
public int Weight { get; init; }
```

How many times the entry counts. Defining a ruleset refuses a weight below 1.

Set when the object is created (`init`), read-only after that.
