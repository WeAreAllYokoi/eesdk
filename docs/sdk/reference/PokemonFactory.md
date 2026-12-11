# PokemonFactory.cs

Source: `src/EmeraldExpansion.Sdk/PokemonFactory.cs`. Namespace: `EmeraldExpansion.Sdk`.

Making Pokémon and eggs with the game's own creation code, and giving them to the player. Get it from
[`ExpansionGame.PokemonFactory`](#expansiongamepokemonfactory).

## `CreatedPokemon`

```csharp
public sealed class CreatedPokemon
```

A Pokémon the game's creation code built, read back from the record it wrote. The SDK decodes it with the same codec
[`Party`](World/Party.md#party) uses. It's a copy, and doesn't follow the record afterwards.

### `CreatedPokemon.Record`

```csharp
public PokemonRecord Record { get; }
```

The decoded record, with its IVs, EVs, moves, met data and the rest. `PokemonRecord` is a platform type.

Read-only.

### `CreatedPokemon.IsBoxRecord`

```csharp
public bool IsBoxRecord { get; }
```

Whether it's a `struct BoxPokemon`, with no level, stats or HP, rather than a party `struct Pokemon`.

Read-only.

### `CreatedPokemon.ChecksumValid`

```csharp
public bool ChecksumValid { get; }
```

Whether the record's checksum matches. The game's creation keeps it right, and the SDK checks it before handing the
Pokémon back, so this is `true`.

Read-only.

### `CreatedPokemon.Species`

```csharp
public int Species { get; }
```

The species.

Read-only.

### `CreatedPokemon.Level`

```csharp
public int Level { get; }
```

The level, for a party record.

**Warnings.** A box record has no level, so this throws for one.

Read-only.

### `CreatedPokemon.Personality`

```csharp
public uint Personality { get; }
```

The personality value.

Read-only.

### `CreatedPokemon.OtId`

```csharp
public uint OtId { get; }
```

The original trainer's full 32-bit ID.

Read-only.

### `CreatedPokemon.OtName`

```csharp
public string OtName { get; }
```

The original trainer's name.

Read-only.

### `CreatedPokemon.IsShiny`

```csharp
public bool IsShiny { get; }
```

Whether it's shiny.

Read-only.

### `CreatedPokemon.IsEgg`

```csharp
public bool IsEgg { get; }
```

Whether it's an egg.

Read-only.

### `ExpansionGame.PokemonFactory`

```csharp
public GamePokemonFactory PokemonFactory { get; }
```

Pokémon and egg creation, and gifts. See [`GamePokemonFactory`](#gamepokemonfactory). Getting it checks nothing; each
method checks what it needs.

Read-only.

## `GamePokemonFactory`

```csharp
public sealed class GamePokemonFactory
```

Pokémon creation through the game's own code. `CreateMon`, `CreateBoxMon`, `CreateMonFromTemplate` and the daycare's
`CreateEgg` build and encrypt the record and keep its checksum, and `GiveScriptedMonToPlayer` gives it the way the
`givemon` script command does. They take the original trainer by value, so the SDK calls them through the `ADMG_Create*`
adapters.

Every method runs inside a game context: a hook, a native callback, or
[field boundary work](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext). The records are built on
that context's stack, which is released when the method returns. Each method throws `ArgumentNullException` if
`context` is null, `InvalidOperationException` off the game thread or with a context that isn't the current one, and
`NotSupportedException` if the SDK has no Pokémon codec for the build.

**Example:**

```csharp
game.RunAtFieldBoundary(context =>
{
    uint mudkip = (uint)game.Ids.Species["SPECIES_MUDKIP"];
    var result = game.PokemonFactory.Give(context, new PokemonCreation { Species = mudkip, Level = 5, Trainer = OriginalTrainer.Preset(0x0001E240) });
    mod.Log.Info(result.Given ? $"Gave {result.Pokemon.Species} to {result.Destination}" : $"Not given: {result.Destination}");
});
```

### `GamePokemonFactory.CreateRequirements`

```csharp
public static Requirements CreateRequirements { get; }
```

What creation needs from the build: the `ADMG_Create*` adapters and `ADMG_SetMonTradeOrigin`, the members of
`OriginalTrainerId` and `PokemonTemplate`, and the constants of trainer IDs, levels, stats, IVs and EVs, moves,
natures, genders, the Dynamax Level and origins. Each creation checks them, and throws `InvalidOperationException`
naming whatever the build lacks.

Read-only.

### `GamePokemonFactory.GiveRequirements`

```csharp
public static Requirements GiveRequirements { get; }
```

What giving needs as well: `GiveScriptedMonToPlayer`, and the constants `PARTY_SIZE`, `MON_GIVEN_TO_PARTY`,
`MON_GIVEN_TO_PC` and `MON_CANT_GIVE`. Each gift checks them.

Read-only.

### `GamePokemonFactory.Create(GuestContext, PokemonCreation)`

```csharp
public CreatedPokemon Create(GuestContext context, PokemonCreation creation)
```

Makes a complete party Pokémon with the game's `CreateMonFromTemplate`, with the requested original trainer. The game
works out its moves, IVs, EVs, stats and form. Nothing is given to the player.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `creation` | `PokemonCreation` | What to make. See [`PokemonCreation`](#pokemoncreation). |

**Returns:** the Pokémon. See [`CreatedPokemon`](#createdpokemon).

**Warnings.** Throws `ArgumentNullException` if `creation` is null, and `ArgumentOutOfRangeException` for a level,
EV, IV, Dynamax Level, gender or origin out of range. Throws `ArgumentException` for the wrong number of EVs, IVs or
moves, or when the game refuses the species. Throws `InvalidDataException` if the record's checksum doesn't match, or
the game refuses the trade origin.

### `GamePokemonFactory.CreateBase(GuestContext, uint, int, uint, OriginalTrainer)`

```csharp
public CreatedPokemon CreateBase(GuestContext context, uint species, int level, uint personality, OriginalTrainer trainer)
```

Runs the game's `CreateMon` alone: the personality, the original trainer, the nickname, the experience for the level,
friendship, met data and the Poké Ball. It sets no IVs, moves or stats, as the game's own callers follow it with steps
of their own. Use [`Create`](#gamepokemonfactorycreateguestcontext-pokemoncreation) for a complete Pokémon.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |
| `level` | `int` | The level, `MIN_LEVEL` to `MAX_LEVEL`. |
| `personality` | `uint` | The personality value. |
| `trainer` | `OriginalTrainer` | The original trainer. |

**Returns:** the Pokémon, a party record.

**Warnings.** Throws `ArgumentOutOfRangeException` for a level out of range or an unknown trainer method, and
`ArgumentException` when the game refuses the species, level or trainer.

### `GamePokemonFactory.CreateBoxBase(GuestContext, uint, int, uint, OriginalTrainer)`

```csharp
public CreatedPokemon CreateBoxBase(GuestContext context, uint species, int level, uint personality, OriginalTrainer trainer)
```

The game's `CreateBoxMon`: the same as [`CreateBase`](#gamepokemonfactorycreatebaseguestcontext-uint-int-uint-originaltrainer),
for a `struct BoxPokemon`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |
| `level` | `int` | The level, `MIN_LEVEL` to `MAX_LEVEL`. |
| `personality` | `uint` | The personality value. |
| `trainer` | `OriginalTrainer` | The original trainer. |

**Returns:** the Pokémon, a box record.

**Warnings.** The same as `CreateBase`.

### `GamePokemonFactory.CreateEgg(GuestContext, uint, bool)`

```csharp
public CreatedPokemon CreateEgg(GuestContext context, uint species, bool hotSpringsLocation = false)
```

Makes an egg with the daycare's `CreateEgg`: random IVs, the level-up moves at the hatch level, the species' egg
cycles as its hatch counter, and the egg's name.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species that hatches. |
| `hotSpringsLocation` | `bool` | Whether it's marked as met at the special egg location, as the hot springs egg is. |

**Returns:** the egg, a party record.

**Default:** `hotSpringsLocation` is `false`.

**Warnings.** Throws `ArgumentException` when the game refuses the species: none, an egg, not a species of the build,
or not enabled.

### `GamePokemonFactory.Give(GuestContext, PokemonCreation, bool)`

```csharp
public GiveResult Give(GuestContext context, PokemonCreation creation, bool allowStorage = true)
```

Makes a Pokémon as [`Create`](#gamepokemonfactorycreateguestcontext-pokemoncreation) does, and gives it to the player
with the game's `GiveScriptedMonToPlayer`: into the first empty party slot, otherwise into the PC if `allowStorage`
lets it. The Pokédex marks it seen and caught.

Call it where the game may change the party: in the field or from a script, not during a battle.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `creation` | `PokemonCreation` | What to make. |
| `allowStorage` | `bool` | Whether it may go to the PC when the party is full. |

**Returns:** where it went, and the Pokémon. With `allowStorage` `false` and a full party, nothing is given, and the
destination is `PartyFull`. See [`GiveResult`](#giveresult).

**Default:** `allowStorage` is `true`.

**Warnings.** The exceptions of `Create`. Throws `InvalidOperationException` if the build lacks
[`GiveRequirements`](#gamepokemonfactorygiverequirements), and `InvalidDataException` if the game's answer doesn't match
where the Pokémon went.

### `GamePokemonFactory.GiveEgg(GuestContext, uint, bool, bool)`

```csharp
public GiveResult GiveEgg(GuestContext context, uint species, bool hotSpringsLocation = false, bool allowStorage = true)
```

Makes an egg as [`CreateEgg`](#gamepokemonfactorycreateeggguestcontext-uint-bool) does, and gives it as
[`Give`](#gamepokemonfactorygiveguestcontext-pokemoncreation-bool) does.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species that hatches. |
| `hotSpringsLocation` | `bool` | Whether it's marked as met at the special egg location. |
| `allowStorage` | `bool` | Whether it may go to the PC when the party is full. |

**Returns:** where it went, and the egg.

**Default:** `hotSpringsLocation` is `false`, and `allowStorage` is `true`.

**Warnings.** The exceptions of `CreateEgg` and `Give`.

## `GiveDestination`

```csharp
public enum GiveDestination
```

Where [`GamePokemonFactory.Give`](#gamepokemonfactorygiveguestcontext-pokemoncreation-bool) put a Pokémon.

| Value | Number | Meaning |
|---|---|---|
| `Party` | 0 | The first empty slot of the party (`MON_GIVEN_TO_PARTY`). |
| `Storage` | 1 | The PC, because the party was full (`MON_GIVEN_TO_PC`). |
| `PartyFull` | 2 | Nowhere: the party was full, and the request didn't allow the PC. The game wasn't asked. |
| `NoSpace` | 3 | Nowhere: the party and the PC were full (`MON_CANT_GIVE`). |

## `GiveResult`

```csharp
public sealed record GiveResult
```

What giving a Pokémon did.

### `GiveResult(GiveDestination, int?, CreatedPokemon)`

```csharp
public GiveResult(GiveDestination Destination, int? PartySlot, CreatedPokemon Pokemon)
```

Describes a result. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Destination` | `GiveDestination` | Where it went. |
| `PartySlot` | `int?` | Its party slot, for `Party`. |
| `Pokemon` | `CreatedPokemon` | The Pokémon made for the request. |

### `GiveResult.Destination`

```csharp
public GiveDestination Destination { get; init; }
```

Where it went. See [`GiveDestination`](#givedestination).

Set when the object is created (`init`), read-only after that.

### `GiveResult.PartySlot`

```csharp
public int? PartySlot { get; init; }
```

Its party slot when [`Destination`](#giveresultdestination) is `Party`; otherwise `null`.

Set when the object is created (`init`), read-only after that.

### `GiveResult.Pokemon`

```csharp
public CreatedPokemon Pokemon { get; init; }
```

The Pokémon made for the request, whether or not it was given.

Set when the object is created (`init`), read-only after that.

### `GiveResult.Given`

```csharp
public bool Given { get; }
```

Whether the player received it, in the party or the PC.

Read-only.

## `OriginalTrainer`

```csharp
public readonly record struct OriginalTrainer
```

The original trainer a made Pokémon records, the build's `struct OriginalTrainerId`. Make one with
[`Player`](#originaltrainerplayer), [`Preset`](#originaltrainerpresetuint) or
[`RandomNoShiny`](#originaltrainerrandomnoshiny).

### `OriginalTrainer(TrainerIdMethod, uint)`

```csharp
public OriginalTrainer(TrainerIdMethod Method, uint Value)
```

Describes the original trainer.

| Parameter | Type | Meaning |
|---|---|---|
| `Method` | `TrainerIdMethod` | How the ID is chosen. |
| `Value` | `uint` | The ID, for `Preset`. |

### `OriginalTrainer.Method`

```csharp
public TrainerIdMethod Method { get; init; }
```

How the ID is chosen. See [`TrainerIdMethod`](#traineridmethod).

Set when the object is created (`init`), read-only after that.

### `OriginalTrainer.Value`

```csharp
public uint Value { get; init; }
```

The full 32-bit ID, for `Preset`; ignored otherwise.

Set when the object is created (`init`), read-only after that.

### `OriginalTrainer.Player`

```csharp
public static OriginalTrainer Player { get; }
```

The player.

Read-only.

### `OriginalTrainer.Preset(uint)`

```csharp
public static OriginalTrainer Preset(uint id)
```

A fixed full 32-bit ID. The ID No. the game shows is its low 16 bits.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The ID. |

**Returns:** the original trainer.

### `OriginalTrainer.RandomNoShiny`

```csharp
public static OriginalTrainer RandomNoShiny { get; }
```

A random ID that never makes the Pokémon shiny.

Read-only.

## `PokemonCreation`

```csharp
public sealed record PokemonCreation
```

What to make: the build's `struct PokemonTemplate`, whose properties the game's `CreateMonFromTemplate` resolves
together. A `null` property keeps the game's default: random IVs, the level-up moves, a random nature and gender, and
the species' ability and Tera type. IDs are the build's full-width IDs. `Species` and `Level` are required.

### `PokemonCreation.Species`

```csharp
public required uint Species { get; init; }
```

The species: one the build has and has enabled.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Level`

```csharp
public required int Level { get; init; }
```

The level, `MIN_LEVEL` to `MAX_LEVEL`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.HeldItem`

```csharp
public uint HeldItem { get; init; }
```

The held item, or 0 for none. Mail and key items aren't held: the game drops them.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Ball`

```csharp
public uint? Ball { get; init; }
```

The Poké Ball it's in, or `null` for a Poké Ball.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Gender`

```csharp
public PokemonGender? Gender { get; init; }
```

The gender, or `null` for random. See [`PokemonGender`](#pokemongender).

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Nature`

```csharp
public uint? Nature { get; init; }
```

The nature, a `NATURE_*` ID, or `null` for random.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.IsShiny`

```csharp
public bool? IsShiny { get; init; }
```

Whether it's shiny, or `null` for the game's roll, which depends on [`Trainer`](#pokemoncreationtrainer).

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.AbilityNum`

```csharp
public int? AbilityNum { get; init; }
```

The ability slot, or `null` for the slot the personality picks.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Evs`

```csharp
public IReadOnlyList<int>? Evs { get; init; }
```

The effort values in stat order (HP, Attack, Defense, Speed, Sp. Atk, Sp. Def), or `null` for none. There must be
`NUM_STATS` of them. Each is 0 to the per-stat limit: the build's `MAX_PER_STAT_EVS`, or else 252 when `P_EV_CAP` is
Gen 6 or later and 255 before. They total at most `MAX_TOTAL_EVS`, unless
[`IgnoreTotalEvCheck`](#pokemoncreationignoretotalevcheck) is set.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Ivs`

```csharp
public IReadOnlyList<int?>? Ivs { get; init; }
```

The individual values in stat order, each 0 to `MAX_PER_STAT_IVS`. `null`, or a `null` entry, is random, with the
species' perfect IVs. There must be `NUM_STATS` of them.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Moves`

```csharp
public IReadOnlyList<uint?>? Moves { get; init; }
```

The move slots, `MOVE_*` IDs, with 0 to empty a slot. `null`, or a `null` entry, is the level-up moves. There must be
one per move slot, 4 in build 46.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.GigantamaxFactor`

```csharp
public bool GigantamaxFactor { get; init; }
```

Whether it has the Gigantamax Factor.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.TeraType`

```csharp
public uint? TeraType { get; init; }
```

The Tera type, a `TYPE_*` ID, or `null` for the species' default.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.DynamaxLevel`

```csharp
public int DynamaxLevel { get; init; }
```

The Dynamax Level, 0 to `MAX_DYNAMAX_LEVEL`.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.IsEgg`

```csharp
public bool IsEgg { get; init; }
```

Whether to mark the record an egg. For an egg that hatches as a daycare egg does, use
[`GamePokemonFactory.CreateEgg`](#gamepokemonfactorycreateeggguestcontext-uint-bool).

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Origin`

```csharp
public PokemonOrigin Origin { get; init; }
```

Where it came from, which decides whether Synchronize and Cute Charm apply. See [`PokemonOrigin`](#pokemonorigin).

**Default:** `Gift`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.IgnoreTotalEvCheck`

```csharp
public bool IgnoreTotalEvCheck { get; init; }
```

Whether to skip the total EV limit, `MAX_TOTAL_EVS`. Each stat stays limited.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Trainer`

```csharp
public OriginalTrainer Trainer { get; init; }
```

The original trainer. See [`OriginalTrainer`](#originaltrainer).

**Default:** the player.

Set when the object is created (`init`), read-only after that.

### `PokemonCreation.Trade`

```csharp
public TradeOrigin? Trade { get; init; }
```

Records the Pokémon as received in an in-game trade from this trainer, or `null` for none. See
[`TradeOrigin`](#tradeorigin).

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

## `PokemonGender`

```csharp
public enum PokemonGender
```

A gender to ask for. A species with a fixed gender, or none, ignores it.

| Value | Number | Meaning |
|---|---|---|
| `Male` | 0 | Male (`MON_MALE`). |
| `Female` | 1 | Female (`MON_FEMALE`). |

## `PokemonOrigin`

```csharp
public enum PokemonOrigin
```

Where a made Pokémon came from, the build's `enum GeneratedMonOrigin`. It decides whether Synchronize and Cute Charm
apply.

| Value | Number | Meaning |
|---|---|---|
| `Undefined` | 0 | Not stated: Synchronize and Cute Charm never apply. |
| `Wild` | 1 | A wild encounter. |
| `StaticWild` | 2 | A static wild encounter. |
| `Roamer` | 3 | A roaming Pokémon. |
| `Gift` | 4 | A gift, as the `givemon` script command makes. |

## `TradeOrigin`

```csharp
public sealed record TradeOrigin
```

An in-game trade origin: the original trainer's name and gender, and the met location `METLOC_IN_GAME_TRADE`.

### `TradeOrigin(string, PokemonGender)`

```csharp
public TradeOrigin(string TrainerName, PokemonGender TrainerGender)
```

Describes the origin.

| Parameter | Type | Meaning |
|---|---|---|
| `TrainerName` | `string` | The original trainer's name. |
| `TrainerGender` | `PokemonGender` | The original trainer's gender. |

### `TradeOrigin.TrainerName`

```csharp
public string TrainerName { get; init; }
```

The original trainer's name, up to the player-name length.

Set when the object is created (`init`), read-only after that.

### `TradeOrigin.TrainerGender`

```csharp
public PokemonGender TrainerGender { get; init; }
```

The original trainer's gender, `MALE` or `FEMALE`.

Set when the object is created (`init`), read-only after that.

## `TrainerIdMethod`

```csharp
public enum TrainerIdMethod
```

How `CreateBoxMon` chooses the original trainer's ID, the build's `enum OtIdMethod`.

| Value | Number | Meaning |
|---|---|---|
| `Player` | 0 | The player's ID. Shininess uses the player's odds, Shiny Charm and chain rerolls included (`OT_ID_PLAYER_ID`). |
| `Preset` | 1 | A given 32-bit ID; shininess follows from it and the personality (`OT_ID_PRESET`). |
| `RandomNoShiny` | 2 | A random ID, never shiny (`OT_ID_RANDOM_NO_SHINY`). |
