# PokemonFactory

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

Makes and converts Pokémon records offline, as the game's own code does. It's for save tools; a running game makes its
Pokémon through the SDK's own [`PokemonFactory`](../PokemonFactory.md).

## `PokemonFactory`

```csharp
public sealed class PokemonFactory
```

Makes and converts Pokémon offline, as the game's own code does, from the build's layout and the ROM's data:

- `CreateBoxMon`: the personality, original trainer, nickname, language, experience, friendship, met data, ball, Tera
  type where the build has one, and the ability rule;
- `GiveBoxMonInitialMoveset`: the default moves, with PP from the move data;
- `CalculateMonStats`: the stats from base stats, IVs, EVs and nature;
- `BoxMonToMon`: withdrawing from the PC.

Each record it makes is checksummed and encoded like any of the game's, and read back to check it before you get it.

### `PokemonFactory(GameData)`

```csharp
public PokemonFactory(GameData data)
```

A factory for one build.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `GameData` | The build's ROM data. See [`GameData`](GameData.md). |

### `PokemonFactory.CreateParty(PokemonSpec, GameStateView)`

```csharp
public PokemonRecord CreateParty(PokemonSpec spec, GameStateView trainer)
```

Makes a party Pokémon, with its stats worked out. What the spec leaves out takes the game's own defaults. A personality
that gives the nature, gender and shininess asked for is drawn at random.

| Parameter | Type | Meaning |
|---|---|---|
| `spec` | `PokemonSpec` | What to make. |
| `trainer` | `GameStateView` | The save whose trainer is the original trainer, unless the spec names one. See [`GameStateView`](GameStateView.md). |

**Returns:** the record. See [`PokemonRecord`](PokemonRecord.md).

**Warnings.**

- Throws `ArgumentOutOfRangeException` for a level outside 1 to the build's maximum, a ball outside the build's, or an
  IV or EV outside its range.
- Throws `ArgumentException` for a species without data, IVs or EVs that aren't six values, EVs over their total, an
  item or move the build doesn't have, a nickname or OT name that's empty, too long or has a character the game can't write,
  an ability slot the species doesn't fill, more than four moves, or a personality, nature or gender that disagree.
- Throws `InvalidOperationException` if no personality fits the nature, gender and shininess, or the record doesn't
  check out.

### `PokemonFactory.CreateBox(PokemonSpec, GameStateView)`

```csharp
public PokemonRecord CreateBox(PokemonSpec spec, GameStateView trainer)
```

Makes a PC box Pokémon, as [`CreateParty`](#pokemonfactorycreatepartypokemonspec-gamestateview) does, without the party
fields.

| Parameter | Type | Meaning |
|---|---|---|
| `spec` | `PokemonSpec` | What to make. |
| `trainer` | `GameStateView` | The save whose trainer is the original trainer, unless the spec names one. |

**Returns:** the record.

**Warnings.** The same as [`CreateParty`](#pokemonfactorycreatepartypokemonspec-gamestateview).

### `PokemonFactory.Withdraw(PokemonRecord)`

```csharp
public PokemonRecord Withdraw(PokemonRecord boxed)
```

The party record for a PC record, as the game's `BoxMonToMon` makes it: the level from experience, the stats by the
game's rules, and HP of the maximum less the HP the box record has lost.

| Parameter | Type | Meaning |
|---|---|---|
| `boxed` | `PokemonRecord` | A box record. |

**Returns:** the party record.

**Warnings.** Throws `ArgumentException` for a party record, and `InvalidOperationException` for a record whose checksum
fails, one with a status stored in the box, or one that doesn't check out.

### `PokemonFactory.Deposit(PokemonRecord)`

```csharp
public static PokemonRecord Deposit(PokemonRecord party)
```

The PC record for a party Pokémon: its box part, as the game copies it when depositing.

| Parameter | Type | Meaning |
|---|---|---|
| `party` | `PokemonRecord` | A party record. |

**Returns:** the box record.

**Warnings.** Throws `ArgumentException` for a box record, and `InvalidOperationException` for a record whose checksum
fails, or one with a status in a build that keeps stored status but hasn't stored it.

### `PokemonFactory.InitialMoveset(SpeciesData, int)`

```csharp
public IReadOnlyList<int> InitialMoveset(SpeciesData species, int level)
```

The level-up moves the game gives a new Pokémon, as `GiveBoxMonInitialMoveset` does: the last four distinct moves its
learnset teaches at or below the level, leaving out moves learned at level 0.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `SpeciesData` | The species' data, from [`GameData.Species`](GameData.md#gamedataspeciesint). |
| `level` | `int` | The level. |

**Returns:** up to four moves, oldest first.

### `PokemonFactory.Gender(SpeciesData, uint)`

```csharp
public int Gender(SpeciesData species, uint pid)
```

The gender a personality gives a species, as `GetGenderFromSpeciesAndPersonality` works it out.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `SpeciesData` | The species' data. |
| `pid` | `uint` | The personality. |

**Returns:** the build's value for male, female or genderless.
