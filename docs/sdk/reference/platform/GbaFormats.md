# GbaFormats

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

The names of the GBA's graphics formats, as the [resource store](IResourceStore.md#iresourcestore) knows them. Pass one as
the `format` when you register a resource, or ask for one when you resolve it.

## `GbaFormats`

```csharp
public static class GbaFormats
```

The resource formats of GBA graphics, shared by every GBA game.

`png` is the format to prefer: the runtime converts it to the others, as the table below says. Register a game format only
for bytes already in it. Emerald
Expansion adds one format of its own, `gba-1bpp` for footprints,
[`GameAssets.Footprint1bpp`](../Assets/GameAssets.md#gameassetsfootprint1bpp).

**The runtime's own conversions.** [`Resolve`](IResourceStore.md#iresourcestoreresolvemodkey-string) uses one of these
when no mod or game SDK provides a converter for the same pair; a converter a mod provides always comes first.

| From | To | `Id` | What it does |
|---|---|---|---|
| `png` | `gba-4bpp` | `png-to-gba-4bpp/1` | Encodes the picture as tiles, left to right and top to bottom. |
| `png` | `gba-8bpp` | `png-to-gba-8bpp/1` | The same, at 8 bits per pixel. |
| `png` | `gba-palette` | `png-to-gba-palette/1` | Takes the picture's palette. |
| `png` | `gba-4bpp-lz77` | `png-to-gba-4bpp-lz77/1` | Encodes the tiles, then compresses them. |
| `png` | `gba-8bpp-lz77` | `png-to-gba-8bpp-lz77/1` | The same, at 8 bits per pixel. |
| `gba-4bpp` | `gba-4bpp-lz77` | `gba-4bpp-to-lz77/1` | Compresses the tiles. |
| `gba-8bpp` | `gba-8bpp-lz77` | `gba-8bpp-to-lz77/1` | Compresses the tiles. |
| `gba-4bpp-lz77` | `gba-4bpp` | `gba-4bpp-lz77-to-4bpp/1` | Decompresses the tiles. |
| `gba-8bpp-lz77` | `gba-8bpp` | `gba-8bpp-lz77-to-8bpp/1` | Decompresses the tiles. |

From a PNG:

- **Tiles.** Both sides of the picture must be multiples of 8. Tiles are taken in rows, which is the order the GBA reads
  a sprite as wide as the picture, so a sheet of frames is the frames stacked top to bottom. At 4 bits per pixel, no
  pixel can use an index above 15, which is 16 colours; at 8 bits, above 255.
- **Palette.** Each colour keeps the top five bits of each channel. The palette is 16 colours long when every pixel
  uses an index below 16, and 256 otherwise. Entries past the end of the PNG's own palette are black; entries it has
  but no pixel uses keep their colours.

There's no converter to `gba-1bpp`, so a footprint is registered already in that format, unless a mod provides one
([`IResourceConverter`](IResourceConverter.md#iresourceconverter) has an example). Tiles registered as `gba-4bpp` or
`gba-8bpp` must be a whole number of tiles.

**Warnings.** A source that can't be converted throws `InvalidDataException`, with a message that starts with the
resource's key and says why: a side that isn't a multiple of 8, an index the format can't hold, a PNG the decoder
refuses, bytes that aren't whole tiles, or LZ77 data that's damaged.

### `GbaFormats.Png`

```csharp
public const string Png = "png"
```

A PNG picture, indexed or truecolour. See [`Png`](Png.md#png) for what's accepted, and how colours are given indices.

### `GbaFormats.Tiles4bpp`

```csharp
public const string Tiles4bpp = "gba-4bpp"
```

Tiles at 4 bits per pixel: 8×8 tiles of 32 bytes, with the left pixel of each pair in the low four bits. Each pixel is
an index into a 16-colour palette. Pokémon pictures, icons and most sprites are in this format.

### `GbaFormats.Tiles8bpp`

```csharp
public const string Tiles8bpp = "gba-8bpp"
```

Tiles at 8 bits per pixel: 8×8 tiles of 64 bytes, one byte per pixel, each an index into a 256-colour palette.

### `GbaFormats.Palette`

```csharp
public const string Palette = "gba-palette"
```

A palette: 16 or 256 colours, each two bytes, little-endian, in the GBA's 15-bit BGR form. A 16-colour palette is 32
bytes.

### `GbaFormats.Tiles4bppLz77`

```csharp
public const string Tiles4bppLz77 = "gba-4bpp-lz77"
```

[`gba-4bpp`](#gbaformatstiles4bpp) tiles compressed with the GBA BIOS's LZ77 (type `0x10`), the way the game stores the
pictures it decompresses. The runtime's compressor makes data that both the BIOS's byte and VRAM routines decompress
correctly.

### `GbaFormats.Tiles8bppLz77`

```csharp
public const string Tiles8bppLz77 = "gba-8bpp-lz77"
```

[`gba-8bpp`](#gbaformatstiles8bpp) tiles compressed with the GBA BIOS's LZ77, as for
[`Tiles4bppLz77`](#gbaformatstiles4bpplz77).
