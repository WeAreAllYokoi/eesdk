# GraphicsRows.cs

Source: `src/EmeraldExpansion.Sdk/Assets/GraphicsRows.cs`. Namespace: `EmeraldExpansion.Sdk.Assets`.

Helpers that put graphics into a content row: a species' pictures, palettes, icons and footprint, an item's icon, a
trainer's pictures. [Graphics](https://github.com/WeAreAllYokoi/eesdk/wiki/Graphics) shows them in use.

## `GraphicsRows`

```csharp
public static class GraphicsRows
```

Extension methods on `IRowWriter` that fill a row's graphics members from resources.

Each helper resolves a resource key to the format the member needs, checks the result fits what the game does with
that member, and places it in native memory for the row to point at. A picture the game decompresses is placed
LZ77-compressed. A palette or footprint is placed as it is. An icon is placed as it is too, or compressed in the rlfast
format from build 41 on. A picture or icon that's the wrong size is refused
with the reason, never cut down or padded.

A resource can be registered in a modern format, such as `png`, or already in the game's format (`gba-4bpp`,
`gba-palette`). The resource store converts it to what the member needs. A PNG can be indexed or truecolour. An
indexed PNG keeps its palette and colour indices exactly. A truecolour or greyscale one is indexed in a fixed order:
index 0 is the transparent colour if any pixel is fully transparent, otherwise the top-left pixel's colour, and the
other colours follow in the order they first appear. So use an indexed PNG when the order of the colours matters.

**Palettes.** A palette member takes 16 colours, 32 bytes. Converted from a PNG whose pixels use only indices 0 to 15,
a palette always comes out at 16 colours, with unused entries filled with black, so a PNG with fewer colours is
accepted. A PNG with a pixel at index 16 or above converts to a 256-colour palette and is refused, and so is a
`gba-palette` resource that isn't exactly 32 bytes.

**When it runs.** These helpers are called inside the row function a mod passes when it declares content, such as
`game.Content.Add`. The registry calls that function when it composes every mod's content, after all mods have loaded
and before the game starts. That's when the resource is read and checked, so that's also when a problem shows up.

**Warnings.** Most refusals are an `InvalidOperationException` that names the row member, such as
`SpeciesInfo.frontPic`, and says what was wrong. That includes a resource that isn't registered or can't be converted.
There are three exceptions:

- An icon palette index outside 0 to 255 throws `ArgumentOutOfRangeException`.
- `KeyNotFoundException` means the build's descriptor lacks something a helper reads: a member of the row struct
  (`OverworldPalettes` on a build without overworld palettes, say), the `TrainerFrontPicInfo`, `TrainerBackPicInfo` or
  `SpriteFrameImage` struct or one of their members, or the constant `MON_PIC_SIZE`, `MAX_MON_PIC_FRAMES` or
  `SMOL_IMAGE_SIZE_MULTIPLIER`.
- `OverflowException` means a picture size worked out from those constants doesn't fit in an `int`.

Any exception in a row function stops composition, so the game doesn't start. The host shows "The game's content could
not be put together from the loaded mods, so it was not started", followed by the message.

**Example:**

```csharp
ModKey Own(string name) => ModKey.Of(mod.Manifest.Id, name);
mod.Resources.Add(mod, Own("pixelpup/front"), GbaFormats.Png, () => mod.ReadFile("assets/pixelpup-front.png"));
mod.Resources.Add(mod, Own("pixelpup/back"), GbaFormats.Png, () => mod.ReadFile("assets/pixelpup-back.png"));
mod.Resources.Add(mod, Own("pixelpup/shiny"), GbaFormats.Png, () => mod.ReadFile("assets/pixelpup-shiny.png"));
mod.Resources.Add(mod, Own("pixelpup/icon"), GbaFormats.Tiles4bpp, () => mod.ReadFile("assets/pixelpup-icon.4bpp"));

game.Content.Add(ExpansionContent.Species, "pixelpup", row => row
    .CopyFrom("SPECIES_EEVEE")
    // Eevee's form and evolution tables name Eevee; a new species has none of its own.
    .SetPointer("formSpeciesIdTable", 0)
    .SetPointer("formChangeTable", 0)
    .SetPointer("evolutions", 0)
    .SetText("speciesName", "PIXELPUP")
    .FrontPic(Own("pixelpup/front"))
    .BackPic(Own("pixelpup/back"))
    .Palette(Own("pixelpup/front"))
    .ShinyPalette(Own("pixelpup/shiny"), Own("pixelpup/front"))
    .Icon(Own("pixelpup/icon"), iconPalette: 0));
```

`Palette` takes the front picture's own palette here, so the colours are on the indices the picture uses.

### `GraphicsRows.FrontPic(IRowWriter, ModKey)`

```csharp
public static IRowWriter FrontPic(this IRowWriter row, ModKey key)
```

Sets a species' front picture, `frontPic`.

The picture must decode to the size the game decompresses into for this member. If the row already holds a picture,
that's the decoded size of the picture it holds. A row copied from another species with `CopyFrom` holds that
species' picture, for instance. If the row holds none, the size is `MON_PIC_SIZE` times `MAX_MON_PIC_FRAMES`. A
one-frame picture is used for both frames when the member takes exactly two frames.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The picture's resource key. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` when the picture is the wrong size, or when the row isn't a
`SpeciesInfo` and holds no picture to take the size from. Other refusals are as described under
[`GraphicsRows`](#graphicsrows).

### `GraphicsRows.FrontPicFemale(IRowWriter, ModKey)`

```csharp
public static IRowWriter FrontPicFemale(this IRowWriter row, ModKey key)
```

Sets a species' female front picture, `frontPicFemale`. It follows the same size rules as
[`FrontPic`](#graphicsrowsfrontpicirowwriter-modkey).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The picture's resource key. |

**Returns:** `row`, for chaining.

### `GraphicsRows.BackPic(IRowWriter, ModKey)`

```csharp
public static IRowWriter BackPic(this IRowWriter row, ModKey key)
```

Sets a species' back picture, `backPic`.

The picture must decode to the decoded size of the picture the row holds. If it holds none, the size is one
`MON_PIC_SIZE` frame. A back picture is never doubled from one frame.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The picture's resource key. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` when the picture is the wrong size, or when the row isn't a
`SpeciesInfo` and holds no picture.

### `GraphicsRows.BackPicFemale(IRowWriter, ModKey)`

```csharp
public static IRowWriter BackPicFemale(this IRowWriter row, ModKey key)
```

Sets a species' female back picture, `backPicFemale`. It follows the same size rules as
[`BackPic`](#graphicsrowsbackpicirowwriter-modkey).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The picture's resource key. |

**Returns:** `row`, for chaining.

### `GraphicsRows.Palette(IRowWriter, ModKey)`

```csharp
public static IRowWriter Palette(this IRowWriter row, ModKey key)
```

Sets a species' palette, `palette`. Colour 0 is transparent. The palette rules are under
[`GraphicsRows`](#graphicsrows).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The palette's resource key: a PNG, whose palette is used, or a preconverted `gba-palette`. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` when the result isn't a 16-colour palette.

### `GraphicsRows.ShinyPalette(IRowWriter, ModKey)`

```csharp
public static IRowWriter ShinyPalette(this IRowWriter row, ModKey key)
```

Sets a species' shiny palette, `shinyPalette`, from a PNG or a preconverted palette. The palette rules are under
[`GraphicsRows`](#graphicsrows).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The palette's resource key. |

**Returns:** `row`, for chaining.

### `GraphicsRows.ShinyPalette(IRowWriter, ModKey, ModKey)`

```csharp
public static IRowWriter ShinyPalette(this IRowWriter row, ModKey shiny, ModKey matchingFront)
```

Sets a species' shiny palette, `shinyPalette`, from a shiny picture drawn over the same pixels as the front
picture.

This is for an artist who draws the shiny version as an ordinary truecolour picture rather than as a palette. For each
pixel, the colour index the front picture uses there takes the colour the shiny picture has there. So the shiny
colours land on the same palette indices as the front picture's colours. An index the front picture doesn't use keeps
the front picture's colour at that index, or black if the front palette is shorter.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `shiny` | `ModKey` | The shiny picture, registered as a PNG. |
| `matchingFront` | `ModKey` | The front picture it matches, registered as a PNG. Its colour indices decide where the shiny colours go, so an indexed PNG is the safe choice. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` in these cases:

- Either resource isn't registered, or isn't registered as `png`.
- Either PNG is one the decoder refuses, such as a file that isn't a PNG, a damaged or interlaced one, one with 16
  bits per channel, or a partly transparent colour.
- The two pictures aren't the same size.
- A pixel of the front picture uses a colour index above 15.
- One front colour index meets two different shiny colours.

### `GraphicsRows.Icon(IRowWriter, ModKey, int)`

```csharp
public static IRowWriter Icon(this IRowWriter row, ModKey key, int iconPalette)
```

Sets a species' icon, `iconSprite`, and the shared icon palette it uses, `iconPalIndex`.

An icon is two 32×32 frames of 4bpp tiles, 1,024 bytes. A single 32×32 frame is used for both frames. Icons have no
palette of their own: each picks one of the game's shared icon palettes. When the icon is registered as a PNG, the
host installed the asset catalog ([`GameAssets.Current`](GameAssets.md#gameassetscurrent)), and the build has
`gMonIconPalettes`, every colour the PNG uses, apart from index 0, must be the colour that the chosen palette has at
the same index, compared at the GBA's 15-bit colour depth. Without any of those, the colours aren't checked.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The icon's resource key. |
| `iconPalette` | `int` | Which shared icon palette it uses. The SDK checks only that it's from 0 to 255, so make sure the build has that palette. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `ArgumentOutOfRangeException` if `iconPalette` is outside 0 to 255. Throws
`InvalidOperationException` if the tiles are neither one nor two frames, or if a PNG colour doesn't match the chosen
palette. The message gives the index and both colours.

### `GraphicsRows.IconFemale(IRowWriter, ModKey, int)`

```csharp
public static IRowWriter IconFemale(this IRowWriter row, ModKey key, int iconPalette)
```

Sets a species' female icon, `iconSpriteFemale`, and its icon palette, `iconPalIndexFemale`. It follows the same
rules as [`Icon`](#graphicsrowsiconirowwriter-modkey-int).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The icon's resource key. |
| `iconPalette` | `int` | Which shared icon palette it uses, from 0 to 255. |

**Returns:** `row`, for chaining.

### `GraphicsRows.Footprint(IRowWriter, ModKey)`

```csharp
public static IRowWriter Footprint(this IRowWriter row, ModKey key)
```

Sets a species' footprint, `footprint`: 16×16 at 1 bit per pixel, 32 bytes. The resource is resolved as
[`GameAssets.Footprint1bpp`](GameAssets.md#gameassetsfootprint1bpp), so register it already in that format.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `key` | `ModKey` | The footprint's resource key. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` if it isn't 32 bytes, or can't be resolved as `gba-1bpp`.

### `GraphicsRows.ItemIcon(IRowWriter, ModKey)`

```csharp
public static IRowWriter ItemIcon(this IRowWriter row, ModKey key)
```

Sets an item's icon, `iconPic`. It must decode to the size of the icon the row holds, so copy the row from an item
with an icon first.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The item row being written. |
| `key` | `ModKey` | The icon's resource key. |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` if the row holds no icon, or the icon is the wrong size.

### `GraphicsRows.ItemIconPalette(IRowWriter, ModKey)`

```csharp
public static IRowWriter ItemIconPalette(this IRowWriter row, ModKey key)
```

Sets an item's icon palette, `iconPalette`, following the palette rules under [`GraphicsRows`](#graphicsrows).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The item row being written. |
| `key` | `ModKey` | The palette's resource key. |

**Returns:** `row`, for chaining.

### `GraphicsRows.TrainerFront(IRowWriter, ModKey, ModKey)`

```csharp
public static IRowWriter TrainerFront(this IRowWriter row, ModKey image, ModKey palette)
```

Sets a trainer picture's front picture and palette, `TrainerPicInfo.frontPic`.

The front picture is a record: an image, a palette, and how the picture animates and where its mugshot sits. This
helper copies the record the row points at, swaps in the new image and palette, and points the row at the copy. The
animation and mugshot placement of the original are kept.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The trainer picture row being written, copied from an existing trainer picture. |
| `image` | `ModKey` | The picture's resource key. It must decode to the size of the copied picture. |
| `palette` | `ModKey` | The palette's resource key, following the palette rules under [`GraphicsRows`](#graphicsrows). |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` if the row has no front picture record (copy it from a trainer
picture first), if the image is the wrong size, or if the palette isn't a 16-colour palette.

### `GraphicsRows.TrainerBack(IRowWriter, ModKey, ModKey)`

```csharp
public static IRowWriter TrainerBack(this IRowWriter row, ModKey image, ModKey palette)
```

Sets a trainer picture's back sprite and palette, `TrainerPicInfo.backPic`.

Like [`TrainerFront`](#graphicsrowstrainerfrontirowwriter-modkey-modkey), it copies the row's record and swaps the image
and palette, keeping the coordinates, frame size and animation. The back sprite's frames are raw 4bpp tiles the game
doesn't decompress, so the image is placed as it is.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The trainer picture row being written, copied from an existing trainer picture. |
| `image` | `ModKey` | The frames' resource key. They must be exactly the copied frame image's size (`image.size`). |
| `palette` | `ModKey` | The palette's resource key, following the palette rules under [`GraphicsRows`](#graphicsrows). |

**Returns:** `row`, for chaining.

**Warnings.** Throws `InvalidOperationException` if the row has no back sprite record, if the frames are the wrong
size, or if the palette isn't a 16-colour palette.

### `GraphicsRows.OverworldPalettes(IRowWriter, ModKey, ModKey?, ModKey?, ModKey?)`

```csharp
public static IRowWriter OverworldPalettes(this IRowWriter row, ModKey normal, ModKey? shiny = null, ModKey? female = null, ModKey? shinyFemale = null)
```

Sets the palettes a species uses on the map, for following Pokémon and Pokémon that appear in the overworld. These
are `overworldPalette`, `overworldShinyPalette`, `overworldPaletteFemale` and `overworldShinyPaletteFemale`. Each
follows the palette rules under [`GraphicsRows`](#graphicsrows).

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `normal` | `ModKey` | The ordinary palette. Always set. |
| `shiny` | `ModKey?` | The shiny palette, or `null` to keep the row's. |
| `female` | `ModKey?` | The female palette, or `null` to keep the row's. |
| `shinyFemale` | `ModKey?` | The female shiny palette, or `null` to keep the row's. |

**Returns:** `row`, for chaining.

**Default:** `shiny`, `female` and `shinyFemale` are `null`: the row keeps what it has.

**Warnings.** Throws `InvalidOperationException` if a palette isn't a 16-colour palette.
