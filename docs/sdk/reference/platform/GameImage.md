# GameImage

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

The game's file read by the addresses the game uses, for code that reads game data before the game starts.

## `GameImage`

```csharp
public sealed class GameImage
```

The game's file as the host verified it, read by the addresses the game uses: the cartridge at `0x08000000`, and for a
game built past 32 MiB (an extended ROM, `.admgrom`) the data it loads at `0x40000000` and up. A game's data can be in
either, so code that reads it before the game runs asks here rather than taking an address less `0x08000000` as an offset
in the file. Once the game runs, `IGuestMemory.TryGetGameData` answers the same question from the
game's memory.

A plugin gets the stored game's image from [`IPluginContext.StoredGame`](IPluginContext.md#iplugincontextstoredgame).
For a plain ROM it has no segments, and everything is cartridge.

### `GameImage.CartridgeStart`

```csharp
public const uint CartridgeStart = 134217728
```

Where the cartridge starts in the game's address space: `0x08000000`.

Read-only.

### `GameImage.CartridgeSize`

```csharp
public const int CartridgeSize = 33554432
```

The largest cartridge, and the cartridge part of an extended ROM: 32 MiB (`0x2000000`).

Read-only.

### `GameImage.ExtendedStart`

```csharp
public const uint ExtendedStart = 1073741824
```

Where an extended ROM's data may load: from `0x40000000`.

Read-only.

### `GameImage.ExtendedEnd`

```csharp
public const ulong ExtendedEnd = 1342177280
```

The address just past the last one an extended ROM's data may use: `0x50000000`.

Read-only.

### `GameImage(ReadOnlyMemory<byte>, IEnumerable<GameImageSegment>)`

```csharp
public GameImage(ReadOnlyMemory<byte> file, IEnumerable<GameImageSegment> segments)
```

A view of `file`: its first 32 MiB, or all of it when it's smaller, is the cartridge, and each of `segments` is a run of
the file the game loads at its address. The file isn't copied.

| Parameter | Type | Meaning |
|---|---|---|
| `file` | `ReadOnlyMemory<byte>` | The game's file. |
| `segments` | `IEnumerable<GameImageSegment>` | Where the extended ROM's data loads and where it is in the file; empty for a plain ROM. |

**Warnings.** Throws `ArgumentException`: a segment lies outside the file or outside the extended ROM's addresses
([`ExtendedStart`](#gameimageextendedstart) up to [`ExtendedEnd`](#gameimageextendedend)), or two segments overlap.

### `GameImage.IsGameData(uint, int)`

```csharp
public bool IsGameData(uint address, int length)
```

Whether the `length` bytes from `address` are in the cartridge or wholly in one segment.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The first byte's address. |
| `length` | `int` | How many bytes. |

**Returns:** true when they are; false when they aren't, run past the cartridge or a segment's end, or `length` is
negative.

### `GameImage.TryGetGameData(uint, int, ReadOnlySpan<byte>)`

```csharp
public bool TryGetGameData(uint address, int length, out ReadOnlySpan<byte> span)
```

The game's data at `address`, or false when the bytes aren't wholly in the cartridge or one segment.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The first byte's address. |
| `length` | `int` | How many bytes. |
| `span` | `ReadOnlySpan<byte>` | The bytes, in the file; empty when it returns false. |

**Returns:** whether the bytes are game data, as [`IsGameData`](#gameimageisgamedatauint-int) answers it.

### `GameImage.File`

```csharp
public ReadOnlyMemory<byte> File { get; }
```

The whole verified file, cartridge and extended ROM alike.

Read-only.

### `GameImage.Segments`

```csharp
public IReadOnlyList<GameImageSegment> Segments { get; }
```

The extended ROM's segments; none for a plain ROM.

Read-only.
