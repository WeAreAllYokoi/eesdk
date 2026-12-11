# GameData

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

The ROM data a save editor needs and the save doesn't hold.

## `GameData`

```csharp
public sealed class GameData
```

Game data a save editor needs but the save doesn't hold: species stats and learnsets, move PP, natures, experience
tables and item pockets. It's read from the player's own ROM, checked by SHA-1 against the state layout, at the
addresses the build's ELF gives. Nothing from the ROM is copied into the repository.

It reads either ROM data model. See [`StateLayout.DataModel`](StateLayout.md#statelayoutdatamodel).

### `GameData.RomPathFor(string, string)`

```csharp
public static string RomPathFor(string userData, string gameId)
```

Where the native host keeps a build's ROM: `game-id.gba` in the user data folder, or `game-id.admgrom` for an extended
ROM when there's no `.gba` and the `.admgrom` exists. The runtime tries them in the same order.

| Parameter | Type | Meaning |
|---|---|---|
| `userData` | `string` | The user data folder. |
| `gameId` | `string` | The build's game ID. |

**Returns:** the path.

### `GameData.Load(StateLayout, string, Func<byte[], IEnumerable<GameImageSegment>>?)`

```csharp
public static GameData Load(StateLayout layout, string romPath, Func<byte[], IEnumerable<GameImageSegment>>? segments = null)
```

Reads a ROM file, and checks it's the build the layout describes.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `StateLayout` | The build's state layout. |
| `romPath` | `string` | The ROM's path. |
| `segments` | `Func<byte[], IEnumerable<GameImageSegment>>?` | For an extended ROM, reads the file's segment table and returns where its data past the cartridge loads. Without it, the file is read as a cartridge. |

**Returns:** the data.

**Warnings.** Throws `FileNotFoundException` if there's no file there, `ArgumentException` if `segments` returns a segment
outside the file or the extended ROM's addresses, or two that overlap, and `InvalidDataException` if its SHA-1 isn't the
layout's.

### `GameData.FromBytes(StateLayout, byte[])`

```csharp
public static GameData FromBytes(StateLayout layout, byte[] rom)
```

Uses a ROM in memory, and checks it's the build the layout describes.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `StateLayout` | The build's state layout. |
| `rom` | `byte[]` | The ROM. |

**Returns:** the data.

**Warnings.** Throws `InvalidDataException` if its SHA-1 isn't the layout's.

### `GameData.FromImage(StateLayout, GameImage)`

```csharp
public static GameData FromImage(StateLayout layout, GameImage rom)
```

Uses a ROM read by the game's addresses, and checks it's the build the layout describes. Table addresses are read from
the cartridge or, for an extended ROM, from its data past the cartridge. See [`GameImage`](GameImage.md).

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `StateLayout` | The build's state layout. |
| `rom` | `GameImage` | The ROM. Its SHA-1 is taken over the whole file. |

**Returns:** the data.

**Warnings.** Throws `ArgumentNullException` if `rom` is null, and `InvalidDataException` if its SHA-1 isn't the
layout's.

### `GameData.Species(int)`

```csharp
public SpeciesData Species(int id)
```

A species' data: its name, base stats, types, gender ratio, friendship, growth rate, abilities and level-up learnset.
It's read once, then kept.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The species. |

**Returns:** the species' data.

**Warnings.** Throws `ArgumentException` for 0, a number the layout's species names don't have, or a placeholder
species with no data. Throws `InvalidDataException` if a table address is outside the ROM.

### `GameData.ExperienceFor(int, int)`

```csharp
public uint ExperienceFor(int growthRate, int level)
```

The experience a growth rate needs to reach a level, from `gExperienceTables`.

| Parameter | Type | Meaning |
|---|---|---|
| `growthRate` | `int` | The growth rate. |
| `level` | `int` | The level, from 0 to the build's maximum. |

**Returns:** the experience.

**Warnings.** Throws `ArgumentOutOfRangeException` for a level outside 0 to 100, or above the build's maximum.

### `GameData.LevelFromExperience(int, uint)`

```csharp
public int LevelFromExperience(int speciesId, uint experience)
```

The level a species has with an amount of experience, as `GetLevelFromBoxMonExp` works it out.

| Parameter | Type | Meaning |
|---|---|---|
| `speciesId` | `int` | The species. |
| `experience` | `uint` | The experience. |

**Returns:** the level.

**Warnings.** The same as [`Species`](#gamedataspeciesint).

### `GameData.MovePp(int)`

```csharp
public int MovePp(int move)
```

A move's PP, as `GetMovePP` reads it.

| Parameter | Type | Meaning |
|---|---|---|
| `move` | `int` | The move. |

**Returns:** its PP, or 0 for move 0.

**Warnings.** Throws `ArgumentException` for a number the layout's move names don't have.

### `GameData.NatureStats(int)`

```csharp
public (int Up, int Down) NatureStats(int nature)
```

The stats a nature raises and lowers, as the game's stat indexes. A neutral nature in pret's data gives `(0, 0)`, which
changes no stat.

| Parameter | Type | Meaning |
|---|---|---|
| `nature` | `int` | The nature. |

**Returns:** the stat it raises and the one it lowers.

**Warnings.** Throws `ArgumentOutOfRangeException` for a nature the build doesn't have.

### `GameData.NatureName(int)`

```csharp
public string NatureName(int nature)
```

A nature's name, as the game spells it.

| Parameter | Type | Meaning |
|---|---|---|
| `nature` | `int` | The nature. |

**Returns:** the name.

**Warnings.** Throws `InvalidDataException` if its name is outside the ROM.

### `GameData.ResolveNature(string)`

```csharp
public int ResolveNature(string text)
```

A nature by its number or its name, without regard to case.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The number or name. |

**Returns:** the nature.

**Warnings.** Throws `ArgumentException` for a number outside the build's natures, or a name none has.

### `GameData.ItemPocket(int)`

```csharp
public int ItemPocket(int item)
```

The pocket an item goes in, as the game numbers its pockets.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | The item. |

**Returns:** the pocket's number.

**Warnings.** Throws `ArgumentException` for 0, or a number the layout's item names don't have.

### `GameData.Layout`

```csharp
public StateLayout Layout { get; }
```

The state layout it reads by. See [`StateLayout`](StateLayout.md).

Read-only.
