# Png

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

ModApi's PNG decoder. The runtime's own converters use it, and a converter of your own can too.

## `Png`

```csharp
public static class Png
```

Decodes PNG pictures into palette indices, the form the GBA draws.

It reads every colour type at 1, 2, 4 and 8 bits per channel, with every filter, and checks every chunk's checksum. A
picture comes out in one of two ways:

- **Indexed:** its palette and indices are kept exactly. A palette entry the `tRNS` chunk gives an alpha of 0 is
  transparent.
- **Truecolour or greyscale:** it's given indices in a fixed way, so the same file always gives the same result. Index
  0 is the transparent colour if any pixel is fully transparent, and otherwise the colour of the top-left pixel, since
  the GBA draws index 0 as transparent. The other colours follow in the order they first appear, row by row.

So if the order of the colours matters to you, as it does when several pictures share a palette, use an indexed PNG.

### `Png.Decode(ReadOnlySpan<byte>)`

```csharp
public static IndexedImage Decode(ReadOnlySpan<byte> data)
```

Decodes a PNG file.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `ReadOnlySpan<byte>` | The file's bytes. |

**Returns:** the picture, as an [`IndexedImage`](IndexedImage.md#indexedimage).

**Warnings.** Throws `InvalidDataException`, with the reason, for a file that isn't a PNG, or is damaged or cut short,
and for a picture a GBA graphic can't be made of: wider or taller than 4,096 pixels, 16 bits per channel, interlacing,
a partly transparent colour, or more than 256 colours.
