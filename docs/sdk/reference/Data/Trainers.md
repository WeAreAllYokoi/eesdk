# Trainers.cs

Source: `src/EmeraldExpansion.Sdk/Data/Trainers.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

The build's Hoenn trainers and their party data, `game.Trainers`.

## `Trainer`

```csharp
public readonly struct Trainer
```

One trainer of the build, read from the cartridge in place. Every member of the C struct is on
[`View`](#trainerview).

### `Trainer.Id`

```csharp
public int Id { get; }
```

The trainer ID. `TRAINER_SAWYER_1` is 1.

Read-only.

### `Trainer.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `Trainer.View`

```csharp
public TrainerView View { get; }
```

Every member of `struct Trainer`, as [`TrainerView`](TrainerView.md#trainerview).

Read-only.

### `Trainer.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `TRAINER_ROXANNE_1`, or `null` if the source names none.

Read-only.

### `Trainer.Name`

```csharp
public string Name { get; }
```

The name the game shows. It's decoded from the game's character encoding, so on a build without a state layout in
the SDK, reading it throws `NotSupportedException`.

Read-only.

### `Trainer.TrainerClass`

```csharp
public int TrainerClass { get; }
```

The trainer class, a `TRAINER_CLASS_` value.

Read-only.

### `Trainer.TrainerPic`

```csharp
public int TrainerPic { get; }
```

The trainer picture, a `TRAINER_PIC_` value.

Read-only.

### `Trainer.Gender`

```csharp
public int Gender { get; }
```

0 for a male trainer, 1 for a female one.

Read-only.

### `Trainer.BattleType`

```csharp
public int BattleType { get; }
```

The battle type, an `enum TrainerBattleType` value: `TRAINER_BATTLE_TYPE_SINGLES` or `TRAINER_BATTLE_TYPE_DOUBLES`.

Read-only.

### `Trainer.AiFlags`

```csharp
public ulong AiFlags { get; }
```

The trainer's AI options, as `AI_FLAG_` bits. Cast to [`AiFlag`](../Content/AiFlag.md#aiflag) to test them by name.

Read-only.

### `Trainer.Items`

```csharp
public IReadOnlyList<int> Items { get; }
```

The items the trainer uses in battle, one per `MAX_TRAINER_ITEMS` slot, with 0 for an empty slot.

Read-only.

### `Trainer.PartySize`

```csharp
public int PartySize { get; }
```

How many Pokémon the trainer sends into battle (`partySize`).

Read-only.

### `Trainer.PoolSize`

```csharp
public int PoolSize { get; }
```

How many Pokémon the trainer's pool holds, when it picks its team from one. 0 when it doesn't.

Read-only.

### `Trainer.HasParty`

```csharp
public bool HasParty { get; }
```

Whether the trainer has party data at all.

Read-only.

### `Trainer.Party`

```csharp
public IReadOnlyList<TrainerMon> Party { get; }
```

The Pokémon the trainer's party data lists, in order: [`PoolSize`](#trainerpoolsize) of them when it picks from a
pool, otherwise [`PartySize`](#trainerpartysize). These are the templates the game generates the battle party from
(`GenerateMonFromTrainerMon`), not the battle party itself. It's empty when the trainer has no party data.

Read-only.

### `Trainer.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.

## `TrainerMon`

```csharp
public readonly struct TrainerMon
```

One Pokémon of a trainer's party data, a `struct TrainerMon`, read from the cartridge in place.

### `TrainerMon.Index`

```csharp
public int Index { get; }
```

The Pokémon's place in the party data.

Read-only.

### `TrainerMon.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `TrainerMon.View`

```csharp
public TrainerMonView View { get; }
```

Every member of `struct TrainerMon`, as [`TrainerMonView`](TrainerMonView.md#trainermonview).

Read-only.

### `TrainerMon.Species`

```csharp
public int Species { get; }
```

The species, a `SPECIES_` ID.

Read-only.

### `TrainerMon.Level`

```csharp
public int Level { get; }
```

The level.

Read-only.

### `TrainerMon.HeldItem`

```csharp
public int HeldItem { get; }
```

The held item, an `ITEM_` ID, or 0 for none.

Read-only.

### `TrainerMon.Ability`

```csharp
public int Ability { get; }
```

The ability, an `ABILITY_` ID. 0 lets the game choose.

Read-only.

### `TrainerMon.Moves`

```csharp
public IReadOnlyList<int> Moves { get; }
```

The moves, one per `MAX_MON_MOVES` slot. If they're all 0, the Pokémon gets its species' default level-up moves.

Read-only.

### `TrainerMon.Nature`

```csharp
public int Nature { get; }
```

The nature, a `NATURE_` ID.

Read-only.

### `TrainerMon.Gender`

```csharp
public int Gender { get; }
```

How the game picks the Pokémon's gender: 1 is `TRAINER_MON_MALE`, 2 `TRAINER_MON_FEMALE` and 3
`TRAINER_MON_RANDOM_GENDER`.

Read-only.

### `TrainerMon.IsShiny`

```csharp
public bool IsShiny { get; }
```

Whether the Pokémon is shiny.

Read-only.

### `TrainerMon.Ball`

```csharp
public int Ball { get; }
```

The Poké Ball: a `BALL_` ID below `POKEBALL_COUNT`, or `POKEBALL_COUNT` itself. The party data holds
`POKEBALL_COUNT` when it names no ball, which leaves the choice to the game: the trainer class's ball, or a Poké Ball.

Read-only.

### `TrainerMon.Friendship`

```csharp
public int Friendship { get; }
```

The Pokémon's friendship.

Read-only.

### `TrainerMon.TeraType`

```csharp
public int TeraType { get; }
```

The Pokémon's Tera type, a `TYPE_` ID. 0 leaves it to the game.

Read-only.

### `TrainerMon.Iv(int)`

```csharp
public int Iv(int stat)
```

One of the Pokémon's IVs, unpacked from the 5-bit fields that `TRAINER_PARTY_IVS` packs into `iv`.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | The game's stat index: 0 HP, 1 Attack, 2 Defense, 3 Speed, 4 Special Attack, 5 Special Defense. |

**Returns:** the IV, 0 to 31.

**Warnings.** Throws `ArgumentOutOfRangeException` if `stat` is outside 0 to 5.

### `TrainerMon.Evs`

```csharp
public IReadOnlyList<int>? Evs { get; }
```

The six EVs the party data gives, in the order it stores them: HP, Attack, Defense, Special Attack, Special Defense,
Speed. Note that this order puts Speed last, unlike [`Iv`](#trainermonivint). It's `null` when the party data gives
none.

Read-only.

### `TrainerMon.Nickname`

```csharp
public string? Nickname { get; }
```

The Pokémon's nickname, or `null` when it keeps its species name. It's decoded from the game's character encoding,
so on a build without a state layout in the SDK, reading a nickname that exists throws `NotSupportedException`.

Read-only.

### `TrainerMon.ToString()`

```csharp
public override string ToString()
```

The Pokémon, for logs.

**Returns:** its species name, or species ID if it has none, and its level, such as `SPECIES_GEODUDE Lv12`.

## `TrainerTable`

```csharp
public sealed class TrainerTable : IReadOnlyList<Trainer>
```

The build's Hoenn trainers: the `DIFFICULTY_NORMAL` row of `gTrainers`. That's the row the game falls back to for any
trainer whose other difficulties have no party of their own (`GetTrainerDifficultyLevel`). IDs run from
`TRAINER_NONE` to `TRAINERS_COUNT - 1`.

Some trainers aren't here. Trainers that mods add live in `gADMG_AddedTrainers`. ADMG's Kanto trainers (IDs `0x400`
to `0x6FF`) live in `gADMG_KantoTrainers`, which the SDK doesn't read. And battle partners (`gBattlePartners`) are
separate too.

**Warnings.** The table works out where `gTrainers` is once, the first time `game.Trainers` is used, and keeps that
address for the session. On build 46 `gTrainers` can move when mods' content is composed as the game starts. So if
you first use `game.Trainers` before then, in your `Load` for instance, and a mod changes a base trainer, the table
keeps reading the original rows. First use it after the game has started.

**Example:**

```csharp
foreach (var mon in game.Trainers["TRAINER_ROXANNE_1"].Party)
{
    mod.Log.Info(mon.ToString());
}
```

### `TrainerTable.Difficulty`

```csharp
public int Difficulty { get; }
```

The difficulty row the table reads: `DIFFICULTY_NORMAL`. If the build's layout doesn't measure that constant, the
source's value, 1, is used.

Read-only.

### `TrainerTable.Address`

```csharp
public uint Address { get; }
```

Where the row starts: `&gTrainers[DIFFICULTY_NORMAL][0]`, wherever the table is now. Composing content that patches
the game's own trainers moves the table, and this follows it.

Read-only.

### `TrainerTable.Count`

```csharp
public int Count { get; }
```

How many Hoenn trainers the build has (`TRAINERS_COUNT`).

Read-only.

### `TrainerTable[int]`

```csharp
public Trainer this[int id] { get; }
```

The trainer with a Hoenn trainer ID.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The ID, from 0 to `Count - 1`. |

Read-only.

**Warnings.** Throws `NotSupportedException` for one of ADMG's Kanto trainers (`0x400` to `0x6FF`), and
`ArgumentOutOfRangeException` for any other ID outside the table.

### `TrainerTable[string]`

```csharp
public Trainer this[string name] { get; }
```

The trainer with one of the build's `TRAINER_` names, such as `TRAINER_ROXANNE_1`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name. |

Read-only.

**Warnings.** Throws `KeyNotFoundException` if the build has no such name, and `ArgumentNullException` if `name` is
null.

### `TrainerTable.Contains(int)`

```csharp
public bool Contains(int id)
```

Whether an ID is one of the table's Hoenn trainers.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The ID. |

**Returns:** `true` if it's from 0 to `Count - 1`.

### `TrainerTable.GetEnumerator()`

```csharp
public IEnumerator<Trainer> GetEnumerator()
```

Goes through every Hoenn trainer, from ID 0 up.

**Returns:** the enumerator.
