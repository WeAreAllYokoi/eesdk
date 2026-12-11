# IndexedImage

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

A picture as [`Png.Decode`](Png.md#pngdecodereadonlyspanbyte) gives it.

## `IndexedImage`

```csharp
public sealed record IndexedImage
```

A decoded picture as palette indices: every pixel is an index into [`Palette`](#indexedimagepalette). A truecolour PNG
is reduced to this form too, so every converter works from the same shape.

### `IndexedImage(int, int, byte[], uint[])`

```csharp
public IndexedImage(int Width, int Height, byte[] Indices, uint[] Palette)
```

Makes a picture from its indices and palette.

| Parameter | Type | Meaning |
|---|---|---|
| `Width` | `int` | Its width in pixels. |
| `Height` | `int` | Its height in pixels. |
| `Indices` | `byte[]` | One palette index per pixel, row by row from the top left. |
| `Palette` | `uint[]` | Its colours, as `0xAARRGGBB`, in palette order. |

### `IndexedImage.Width`

```csharp
public int Width { get; init; }
```

The width in pixels.

Set when the object is created (`init`), read-only after that.

### `IndexedImage.Height`

```csharp
public int Height { get; init; }
```

The height in pixels.

Set when the object is created (`init`), read-only after that.

### `IndexedImage.Indices`

```csharp
public byte[] Indices { get; init; }
```

One palette index per pixel, row by row from the top left: the pixel at (`x`, `y`) is `Indices[y * Width + x]`.

Set when the object is created (`init`), read-only after that.

### `IndexedImage.Palette`

```csharp
public uint[] Palette { get; init; }
```

The colours, as `0xAARRGGBB`, in palette order. A transparent entry has an alpha of 0.

Set when the object is created (`init`), read-only after that.

### `IndexedImage.MaxIndexUsed`

```csharp
public int MaxIndexUsed { get; }
```

The highest palette index any pixel uses: 15 or below means the picture fits in 4 bits per pixel.

**Returns:** the index, or -1 for a picture with no pixels.

Read-only.
