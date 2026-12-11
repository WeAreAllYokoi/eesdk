# PresentationImage

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Presentation`.

An RGBA image a game's adapter supplies. See [`IPresentationImageSource`](IPresentationImageSource.md).

## `PresentationImage`

```csharp
public sealed record PresentationImage
```

An RGBA image a game's adapter supplies.

### `PresentationImage(ModKey, ulong, int, int, byte[], int, ResourceScope)`

```csharp
public PresentationImage(ModKey Key, ulong Revision, int Width, int Height, byte[] Rgba, int TileSize, ResourceScope Scope)
```

Describes an image.

| Parameter | Type | Meaning |
|---|---|---|
| `Key` | `ModKey` | Its name. |
| `Revision` | `ulong` | Changes when its pixels change. |
| `Width` | `int` | Its width. |
| `Height` | `int` | Its height. |
| `Rgba` | `byte[]` | Its pixels. |
| `TileSize` | `int` | Its tile size. |
| `Scope` | `ResourceScope` | How long it's kept. |

### `PresentationImage.Key`

```csharp
public ModKey Key { get; init; }
```

The image's name. See [`ModKey`](ModKey.md).

Set when the object is created (`init`), read-only after that.

### `PresentationImage.Revision`

```csharp
public ulong Revision { get; init; }
```

A number that changes when the image's pixels change.

Set when the object is created (`init`), read-only after that.

### `PresentationImage.Width`

```csharp
public int Width { get; init; }
```

Its width, in pixels.

Set when the object is created (`init`), read-only after that.

### `PresentationImage.Height`

```csharp
public int Height { get; init; }
```

Its height, in pixels.

Set when the object is created (`init`), read-only after that.

### `PresentationImage.Rgba`

```csharp
public byte[] Rgba { get; init; }
```

Its pixels, row by row, four bytes each: red, green, blue and alpha.

Set when the object is created (`init`), read-only after that.

### `PresentationImage.TileSize`

```csharp
public int TileSize { get; init; }
```

For a tile sheet, the size of one tile, in pixels; otherwise 0.

Set when the object is created (`init`), read-only after that.

### `PresentationImage.Scope`

```csharp
public ResourceScope Scope { get; init; }
```

How long the renderer keeps it.

Set when the object is created (`init`), read-only after that.
