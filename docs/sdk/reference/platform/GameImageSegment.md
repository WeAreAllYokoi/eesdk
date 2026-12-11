# GameImageSegment

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

One piece of an extended ROM's data, as a [`GameImage`](GameImage.md) holds it.

## `GameImageSegment`

```csharp
public readonly record struct GameImageSegment
```

One piece of an extended ROM's data: where the game loads it and where its bytes are in the file. `GameImage` checks it
fits the file and the extended ROM's addresses.

### `GameImageSegment(uint, int, int)`

```csharp
public GameImageSegment(uint Address, int Size, int FileOffset)
```

A segment of `Size` bytes, at `FileOffset` in the file, that the game reads at `Address`.

| Parameter | Type | Meaning |
|---|---|---|
| `Address` | `uint` | The address the game reads it at, from `0x40000000`. |
| `Size` | `int` | Its length in bytes. |
| `FileOffset` | `int` | Where its bytes start in the file. |

### `GameImageSegment.Address`

```csharp
public uint Address { get; init; }
```

The address the game reads it at, from `0x40000000`.

Set when the object is created (`init`), read-only after that.

### `GameImageSegment.Size`

```csharp
public int Size { get; init; }
```

Its length in bytes.

Set when the object is created (`init`), read-only after that.

### `GameImageSegment.FileOffset`

```csharp
public int FileOffset { get; init; }
```

Where its bytes start in the file.

Set when the object is created (`init`), read-only after that.
