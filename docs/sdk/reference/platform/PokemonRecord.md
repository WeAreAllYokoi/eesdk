# PokemonRecord

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

One Pokémon, decoded from its stored bytes. The SDK hands them out from the party, the PC and
[`GameStateView`](GameStateView.md).

## `PokemonRecord`

```csharp
public sealed class PokemonRecord
```

One Pokémon, decoded from its stored bytes: a party record, the game's `struct Pokemon`, or a PC box record, its
`struct BoxPokemon`, which stores no level, HP or stats.

- In a flash-save build, the record's secure area is four 12-byte parts, in an order the personality picks, encrypted
  with the personality and the original trainer's ID. Its checksum is the 16-bit sum of each decrypted word and its high
  half.
- A native-save build stores the parts unencrypted in a fixed order, checksummed as the 16-bit sum of their halfwords.
  See [`StateLayout.IsNativeSave`](StateLayout.md#statelayoutisnativesave).

A record whose checksum doesn't match is a Bad Egg to the game, and is never written back.

Fields a build lacks read as their neutral value. A vanilla record has no Tera type, no nature or shiny modifier, no
`hpLost` or compressed status, a 10-byte nickname, and its ball in the fourth part; nature and shininess then come from
the personality alone. Nothing here changes a Pokémon's personality.

Stats are numbered as the game numbers them: 0 HP, 1 Attack, 2 Defense, 3 Speed, 4 Sp. Atk, 5 Sp. Def. Move slots are 0
to 3.

**Example:**

```csharp
game.Storage.Edit(ctx, box: 0, position: 0, mon =>
{
    mon.Friendship = 255;
    mon.Heal();
});
```

### `PokemonRecord.Iv(int)`

```csharp
public int Iv(int stat)
```

A stat's stored IV. A Hyper Trained stat still stores its own; see [`HyperTrained`](#pokemonrecordhypertrainedint).

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | The stat, 0 to 5. |

**Returns:** the IV, 0 to 31.

**Warnings.** Throws `IndexOutOfRangeException` for a stat outside 0 to 5.

### `PokemonRecord.HyperTrained(int)`

```csharp
public bool HyperTrained(int stat)
```

Whether a stat has had Hyper Training: the game then treats its IV as 31, without changing the stored IV.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | The stat, 0 to 5. |

**Returns:** `true` if it has.

**Warnings.** Throws `ArgumentOutOfRangeException` for a stat outside 0 to 5, and `NotSupportedException` if the
build's layout has no Hyper Training bits.

### `PokemonRecord.EvolutionTracker(int)`

```csharp
public int EvolutionTracker(int index)
```

One of the two counters evolution conditions advance, `evolutionTracker1` and `evolutionTracker2`.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The counter, 0 or 1. |

**Returns:** its value, 0 to 31.

**Warnings.** Throws `ArgumentOutOfRangeException` for another index, and `NotSupportedException` if the build's
layout has no evolution counters.

### `PokemonRecord.SetHyperTrained(int, bool)`

```csharp
public void SetHyperTrained(int stat, bool trained)
```

Sets or clears Hyper Training of a stat. The stored IV is left alone.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | The stat, 0 to 5. |
| `trained` | `bool` | `true` to set it. |

**Warnings.** The same as [`HyperTrained`](#pokemonrecordhypertrainedint).

### `PokemonRecord.SetEvolutionTracker(int, int)`

```csharp
public void SetEvolutionTracker(int index, int value)
```

Sets an evolution counter, as the game's own update would leave it.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The counter, 0 or 1. |
| `value` | `int` | Its value, 0 to 31. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a value outside 0 to 31. Otherwise the same as
[`EvolutionTracker`](#pokemonrecordevolutiontrackerint).

### `PokemonRecord.Ev(int)`

```csharp
public int Ev(int stat)
```

A stat's EV.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | The stat, 0 to 5. |

**Returns:** the EV, 0 to 255.

**Warnings.** Throws `IndexOutOfRangeException` for a stat outside 0 to 5.

### `PokemonRecord.Stat(int)`

```csharp
public int Stat(int stat)
```

A party record's stored stat: 0 is maximum HP.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | The stat, 0 to 5. |

**Returns:** the stat.

**Warnings.** Throws `InvalidOperationException` for a box record, and `IndexOutOfRangeException` for a stat outside 0
to 5.

### `PokemonRecord.Move(int)`

```csharp
public int Move(int slot)
```

The move in a slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to 3. |

**Returns:** the move, or 0 for an empty slot.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside 0 to 3.

### `PokemonRecord.Pp(int)`

```csharp
public int Pp(int slot)
```

The PP of the move in a slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to 3. |

**Returns:** the PP.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside 0 to 3.

### `PokemonRecord.SetMove(int, int, int)`

```csharp
public void SetMove(int slot, int move, int pp)
```

Sets a move slot; move 0 clears it. The PP is set as given: the game's own PP Up and maximum rules aren't applied.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to 3. |
| `move` | `int` | The move, or 0. |
| `pp` | `int` | Its PP, 0 to 127. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot or PP outside its range, and `ArgumentException` for a
move the build's names don't have (unless the record was decoded with it among the [`AddedIds`](AddedIds.md), as most
of the SDK's records are once the content is composed), or one another slot already holds.

### `PokemonRecord.Heal()`

```csharp
public void Heal()
```

Gives the Pokémon full HP and no status. PP is left as it is, because restoring it needs move data.

### `PokemonRecord.ToString()`

```csharp
public override string ToString()
```

The Pokémon for a log line.

**Returns:** `Egg`, or the species, the level for a party record, and the nickname, such as `SPECIES_RALTS Lv12 "RALTS"`.

### `PokemonRecord.Decode(StateLayout, ReadOnlySpan<byte>, AddedIds?)`

```csharp
public static PokemonRecord Decode(StateLayout layout, ReadOnlySpan<byte> stored, AddedIds? added = null)
```

Decodes a stored record, decrypting it in a flash-save build, and checks its checksum.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `StateLayout` | The build's state layout. See [`StateLayout`](StateLayout.md). |
| `stored` | `ReadOnlySpan<byte>` | The stored bytes: a party record's size or a box record's. |
| `added` | `AddedIds?` | The items and moves mods added, which the setters accept too. See [`AddedIds`](AddedIds.md). |

**Default:** `added` is `null`: only the build's own items and moves.

**Returns:** the record, with [`ChecksumValid`](#pokemonrecordchecksumvalid) saying whether it's sound.

**Warnings.** Throws `ArgumentException` for bytes of any other size.

### `PokemonRecord.Encode()`

```csharp
public byte[] Encode()
```

The record's bytes to store, with a fresh checksum, encrypted again in a flash-save build.

**Returns:** the bytes.

**Warnings.** Throws `InvalidOperationException` for a record whose checksum failed when it was decoded.

### `PokemonRecord.ChecksumValid`

```csharp
public bool ChecksumValid { get; }
```

Whether the checksum matched when the record was decoded. `false` means the game shows a Bad Egg.

Read-only.

### `PokemonRecord.IsParty`

```csharp
public bool IsParty { get; }
```

Whether it's a party record; `false` for a box record, which stores no level, HP or stats.

Read-only.

### `PokemonRecord.Personality`

```csharp
public uint Personality { get; }
```

The personality value.

Read-only.

### `PokemonRecord.OtId`

```csharp
public uint OtId { get; }
```

The original trainer's full ID.

Read-only.

### `PokemonRecord.HasSpecies`

```csharp
public bool HasSpecies { get; }
```

Whether the record holds a Pokémon.

Read-only.

### `PokemonRecord.IsBadEgg`

```csharp
public bool IsBadEgg { get; }
```

Whether the game marked it a Bad Egg.

Read-only.

### `PokemonRecord.IsEgg`

```csharp
public bool IsEgg { get; }
```

Whether it's an egg.

Read-only.

### `PokemonRecord.Species`

```csharp
public int Species { get; }
```

The species.

Read-only.

### `PokemonRecord.HeldItem`

```csharp
public int HeldItem { get; set; }
```

The held item, or 0 for none.

Read-write.

**Warnings.** Setting it throws `ArgumentException` for an item the build's names don't have, unless the record was
decoded with it among the [`AddedIds`](AddedIds.md). Most of the SDK's records are, once the content is composed; see
[`AddedIds`](AddedIds.md) for which.

### `PokemonRecord.Experience`

```csharp
public uint Experience { get; set; }
```

The experience points. Setting them doesn't change a party record's stored level.

Read-write.

**Warnings.** Setting a value that doesn't fit the save's field, 21 bits in build 46 (up to 2,097,151), throws
`ArgumentOutOfRangeException`.

### `PokemonRecord.Friendship`

```csharp
public int Friendship { get; set; }
```

The friendship, 0 to 255.

Read-write.

**Warnings.** Setting it throws `ArgumentOutOfRangeException` outside 0 to 255.

### `PokemonRecord.Ball`

```csharp
public int Ball { get; }
```

The ball it was caught in.

Read-only.

### `PokemonRecord.AbilityNum`

```csharp
public int AbilityNum { get; }
```

Which of its species' abilities it has.

Read-only.

### `PokemonRecord.MetLevel`

```csharp
public int MetLevel { get; }
```

The level it was met at.

Read-only.

### `PokemonRecord.MetLocation`

```csharp
public int MetLocation { get; }
```

The region map section it was met in, including a section a mod added (from `0x100` up): on a native save the field is
32 bits wide.

Read-only.

### `PokemonRecord.OtGender`

```csharp
public int OtGender { get; }
```

The original trainer's gender: 0 male, 1 female.

Read-only.

### `PokemonRecord.OtName`

```csharp
public string OtName { get; }
```

The original trainer's name.

Read-only.

### `PokemonRecord.HpLost`

```csharp
public int HpLost { get; }
```

The HP a stored Pokémon is missing, the Expansion's box field; 0 in a build without one.

Read-only.

### `PokemonRecord.CompressedStatus`

```csharp
public int CompressedStatus { get; }
```

A stored Pokémon's status, as the Expansion's box field packs it; 0 in a build without one.

Read-only.

### `PokemonRecord.Nature`

```csharp
public int Nature { get; }
```

Its nature: the personality's, changed by the Expansion's mint field where the build has one.

Read-only.

### `PokemonRecord.IsShiny`

```csharp
public bool IsShiny { get; }
```

Whether it's shiny: from the personality and the original trainer's ID, flipped by the Expansion's shiny field where the
build has one.

Read-only.

### `PokemonRecord.Level`

```csharp
public int Level { get; }
```

A party record's stored level.

Read-only.

**Warnings.** Throws `InvalidOperationException` for a box record.

### `PokemonRecord.Hp`

```csharp
public int Hp { get; }
```

A party record's current HP.

Read-only.

**Warnings.** Throws `InvalidOperationException` for a box record.

### `PokemonRecord.MaxHp`

```csharp
public int MaxHp { get; }
```

A party record's maximum HP.

Read-only.

**Warnings.** Throws `InvalidOperationException` for a box record.

### `PokemonRecord.Status`

```csharp
public uint Status { get; }
```

A party record's status condition.

Read-only.

**Warnings.** Throws `InvalidOperationException` for a box record.

### `PokemonRecord.Nickname`

```csharp
public string Nickname { get; set; }
```

The nickname: 12 characters in the Expansion, 10 in vanilla.

Read-write.

**Warnings.** Setting it throws `ArgumentException` for a name that's empty, too long, or has a character the game
can't write.
