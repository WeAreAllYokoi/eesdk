# PartyMon.cs

Source: `src/EmeraldExpansion.Sdk/World/PartyMon.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

One party Pokémon, decoded. A [`Party`](Party.md#party) gives you these.

## `PartyMon`

```csharp
public sealed class PartyMon
```

One party Pokémon (`struct Pokemon`) as it was when it was read. The SDK decodes it with `PokemonRecord.Decode` and the
build's state layout, the same codec the save editor uses.

It's a copy: it doesn't follow later changes in the game, so read the party again to see them. Changing
[`Record`](#partymonrecord) changes only the copy; [`Party.Edit`](Party.md#partyeditint-actionpokemonrecord) writes a
change back. The properties here are the ones mods use most. `Record` has the rest, such as IVs, EVs, experience,
met data and the ability number.

The game treats a Pokémon as a Bad Egg when its checksum fails, or when its `isBadEgg` bit is already set, so check
both [`ChecksumValid`](#partymonchecksumvalid) and [`IsBadEgg`](#partymonisbadegg). When the checksum fails, the other
properties mean nothing.

### `PartyMon.Slot`

```csharp
public int Slot { get; }
```

Its slot in the party.

Read-only.

### `PartyMon.Address`

```csharp
public uint Address { get; }
```

Where its record was when it was read.

Read-only.

### `PartyMon.Record`

```csharp
public PokemonRecord Record { get; }
```

The decoded record, with every field the codec reads: IVs, EVs, experience, met data, PP and the rest.

Read-only. The record itself has setters, which change only this copy.

### `PartyMon.ChecksumValid`

```csharp
public bool ChecksumValid { get; }
```

Whether the record's checksum matches. A Pokémon whose checksum fails is a Bad Egg to the game; one whose checksum
matches can still be one, if [`IsBadEgg`](#partymonisbadegg) is set.

Read-only.

### `PartyMon.HasSpecies`

```csharp
public bool HasSpecies { get; }
```

Whether the slot holds a Pokémon at all (`hasSpecies`). An empty slot is `false`.

Read-only.

### `PartyMon.IsEgg`

```csharp
public bool IsEgg { get; }
```

The box record's `isEgg` bit, which the game reads as `MON_DATA_SANITY_IS_EGG`. The game's own `MON_DATA_IS_EGG`
is also true for a Bad Egg, so for the game's answer check [`IsBadEgg`](#partymonisbadegg) too.

Read-only.

### `PartyMon.IsBadEgg`

```csharp
public bool IsBadEgg { get; }
```

Whether the game has marked it a Bad Egg (`isBadEgg`). The game sets the bit when it reads or writes the Pokémon's
data and finds the checksum doesn't match, so a record can fail its checksum before the bit is set: check
[`ChecksumValid`](#partymonchecksumvalid) too.

Read-only.

### `PartyMon.Species`

```csharp
public int Species { get; }
```

The species, a `SPECIES_` ID. Look its data up in [`ExpansionGame.Species`](../ExpansionGame.Data.md#expansiongamespecies).

Read-only.

### `PartyMon.SpeciesName`

```csharp
public string? SpeciesName { get; }
```

The build's name for [`Species`](#partymonspecies), such as `SPECIES_MUDKIP`, or `null` if the build's source doesn't
name it, as for a species a mod added.

Read-only.

### `PartyMon.Nickname`

```csharp
public string Nickname { get; }
```

The nickname, decoded from the game's character set.

Read-only.

### `PartyMon.Level`

```csharp
public int Level { get; }
```

The level, as the party record stores it.

Read-only.

### `PartyMon.Hp`

```csharp
public int Hp { get; }
```

Its current HP.

Read-only.

### `PartyMon.MaxHp`

```csharp
public int MaxHp { get; }
```

Its maximum HP.

Read-only.

### `PartyMon.Status`

```csharp
public uint Status { get; }
```

Its status condition, as `STATUS1_` bits. It's 0 when the Pokémon is healthy.

Read-only.

### `PartyMon.Attack`

```csharp
public int Attack { get; }
```

Its Attack, as the game last calculated it.

Read-only.

### `PartyMon.Defense`

```csharp
public int Defense { get; }
```

Its Defense, as the game last calculated it.

Read-only.

### `PartyMon.Speed`

```csharp
public int Speed { get; }
```

Its Speed, as the game last calculated it.

Read-only.

### `PartyMon.SpAttack`

```csharp
public int SpAttack { get; }
```

Its Special Attack, as the game last calculated it.

Read-only.

### `PartyMon.SpDefense`

```csharp
public int SpDefense { get; }
```

Its Special Defense, as the game last calculated it.

Read-only.

### `PartyMon.Stat(int)`

```csharp
public int Stat(int stat)
```

A stat by the game's stat index, as the game last calculated it.

| Parameter | Type | Meaning |
|---|---|---|
| `stat` | `int` | 0 max HP, 1 Attack, 2 Defense, 3 Speed, 4 Special Attack, 5 Special Defense. |

**Returns:** the stat.

**Warnings.** Throws `IndexOutOfRangeException` for an index outside 0 to 5.

### `PartyMon.HeldItem`

```csharp
public int HeldItem { get; }
```

The held item, an `ITEM_` ID, or 0 for none.

Read-only.

### `PartyMon.Moves`

```csharp
public IReadOnlyList<int> Moves { get; }
```

The four move slots, as `MOVE_` IDs. An empty slot is 0.

Read-only.

### `PartyMon.Pp(int)`

```csharp
public int Pp(int slot)
```

The PP left in a move slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The move slot, 0 to 3. |

**Returns:** the PP.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside 0 to 3.

### `PartyMon.Nature`

```csharp
public int Nature { get; }
```

The nature, a `NATURE_` ID: the one its personality gives, changed by a mint if one was used (Emerald Expansion's
`hiddenNatureModifier`).

Read-only.

### `PartyMon.IsShiny`

```csharp
public bool IsShiny { get; }
```

Whether it's shiny: the shiny value of its personality and original trainer ID, below `SHINY_ODDS`, flipped by Emerald
Expansion's `shinyModifier`.

Read-only.

### `PartyMon.Personality`

```csharp
public uint Personality { get; }
```

Its personality value.

Read-only.

### `PartyMon.OtId`

```csharp
public uint OtId { get; }
```

The original trainer's full 32-bit ID. The ID No. the game shows is the low 16 bits.

Read-only.

### `PartyMon.OtName`

```csharp
public string OtName { get; }
```

The original trainer's name.

Read-only.

### `PartyMon.Friendship`

```csharp
public int Friendship { get; }
```

Its friendship, 0 to 255.

Read-only.

### `PartyMon.ToString()`

```csharp
public override string ToString()
```

The Pokémon, for logs.

**Returns:** one of `slot <n>: Bad Egg (checksum mismatch)`, `slot <n>: empty`, `slot <n>: Egg`, or
`slot <n>: <species> Lv<level> "<nickname>"`, with the species' name, or its number when the build doesn't name it.
