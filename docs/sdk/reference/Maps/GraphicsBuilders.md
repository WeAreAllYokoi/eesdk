# GraphicsBuilders.cs

Source: `src/EmeraldExpansion.Sdk/Maps/GraphicsBuilders.cs`. Namespace: `EmeraldExpansion.Sdk.Maps`.

How a mod describes a tileset or object-event graphics it adds. Passed to
[`GameMaps.AddTileset`](GameMaps.md#gamemapsaddtilesetstring-bool-actiontilesetbuilder) and
[`GameMaps.AddObjectGraphics`](GameMaps.md#gamemapsaddobjectgraphicsstring-actionobjectgraphicsbuilder).

## `ObjectGraphicsBuilder`

```csharp
public sealed class ObjectGraphicsBuilder
```

Object-event graphics a mod adds: a sheet of frames, shown with the animations, sprite shape and shadow of a base
graphics of the same size, and a palette. An object event shows them by the graphics' ID (`FIRST_ADDED_OBJ_EVENT_GFX`
and up), which [`MapObject.Graphics`](MapBuilder.md#mapobjectgraphics) and scripts name by key. Every method returns
the builder, for chaining.

**Warnings.** The graphics are checked when the game starts, and any of these stops the game from starting:

- no base graphics to be like, no frames, frames that can't be resolved, or a sheet that isn't a whole number of
  frames: `InvalidOperationException`;
- a `Like` or palette name the build lacks: `KeyNotFoundException`;
- a `Like` name whose value is at or past `NUM_OBJ_EVENT_GFX`, so not a base graphics: `ArgumentOutOfRangeException`.

**Example:**

```csharp
var rangerPalette = game.Maps.AddObjectPalette("ranger", ModKey.Of(mod.Manifest.Id, "ranger-palette"));
var ranger = game.Maps.AddObjectGraphics("ranger", gfx => gfx
    .Like("OBJ_EVENT_GFX_HIKER")
    .Frames(ModKey.Of(mod.Manifest.Id, "ranger-frames"))
    .Palette(ContentRef.Added(rangerPalette)));
```

### `ObjectGraphicsBuilder.Key`

```csharp
public ContentKey Key { get; }
```

The graphics' key, `mod-id:name`.

Read-only.

### `ObjectGraphicsBuilder.Like(string)`

```csharp
public ObjectGraphicsBuilder Like(string baseGraphics)
```

Names the base graphics whose size, sprite shape, animations, shadow and tracks these use. The animations show that
graphics' frames, so the sheet needs as many frames, in the same order. A walking person has nine: facing down, up and
left, then two walking frames for each.

| Parameter | Type | Meaning |
|---|---|---|
| `baseGraphics` | `string` | An `OBJ_EVENT_GFX_` name. |

**Returns:** the builder.

### `ObjectGraphicsBuilder.Frames(ModKey)`

```csharp
public ObjectGraphicsBuilder Frames(ModKey sheet)
```

Sets the frames from a resource: a `gba-4bpp` resource or a PNG, with the frames stacked top to bottom, each the base
graphics' width and height.

| Parameter | Type | Meaning |
|---|---|---|
| `sheet` | `ModKey` | The sheet's resource key. |

**Returns:** the builder.

### `ObjectGraphicsBuilder.Frames(byte[])`

```csharp
public ObjectGraphicsBuilder Frames(byte[] tiles4bpp)
```

Sets the frames as 4bpp bytes, one frame after another, each frame's 8×8 tiles row by row.

| Parameter | Type | Meaning |
|---|---|---|
| `tiles4bpp` | `byte[]` | The frames. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `tiles4bpp` is null.

### `ObjectGraphicsBuilder.Palette(ContentRef)`

```csharp
public ObjectGraphicsBuilder Palette(ContentRef palette)
```

Sets the palette. Without it, the graphics keep the palette tag of the base graphics they're like.

| Parameter | Type | Meaning |
|---|---|---|
| `palette` | `ContentRef` | A base palette tag (`OBJ_EVENT_PAL_TAG_`), or the key of a palette a mod adds with [`GameMaps.AddObjectPalette`](GameMaps.md#gamemapsaddobjectpalettestring-modkey) or [its colours overload](GameMaps.md#gamemapsaddobjectpalettestring-ushort). |

**Returns:** the builder.

### `ObjectGraphicsBuilder.Still(bool)`

```csharp
public ObjectGraphicsBuilder Still(bool inanimate = true)
```

Sets whether the object never animates, as a sign or a rock doesn't. Without this, it's as the base graphics are.

| Parameter | Type | Meaning |
|---|---|---|
| `inanimate` | `bool` | Whether it never animates. |

**Returns:** the builder.

**Default:** `inanimate` is `true`.

## `TilesetBuilder`

```csharp
public sealed class TilesetBuilder
```

A tileset a mod adds, drawn by the game's own map renderer. It's 4bpp tiles; palettes of exactly 16 colours each; and
metatiles of eight tile entries each, four on the bottom layer and four on the top, with each metatile's behaviour and
layer type. A primary tileset fills the first part of BG VRAM and the palettes, and a secondary one the rest. Every
method returns the builder, for chaining.

**Warnings.** Each tileset is checked against the build's split (`NUM_TILES_IN_PRIMARY`, `NUM_METATILES_IN_PRIMARY`,
`NUM_PALS_IN_PRIMARY`) when the game starts. Any of these throws `InvalidOperationException` then, and the game
doesn't start:

- no `Tiles` call, or no metatiles (an empty tile resource is accepted);
- a resource that can't be resolved;
- a tile resource that isn't a whole number of 32-byte 4bpp tiles;
- too many tiles or metatiles for its part;
- a metatile entry drawing a tile at or past `NUM_TILES_TOTAL`, or past this tileset's own tiles within its part;
- a palette slot outside its part, or a palette that isn't 16 colours.

### `TilesetBuilder.Key`

```csharp
public ContentKey Key { get; }
```

The tileset's key, `mod-id:name`. Maps name it in [`MapBuilder.Tilesets`](MapBuilder.md#mapbuildertilesetsstring-string-bool).

Read-only.

### `TilesetBuilder.IsSecondary`

```csharp
public bool IsSecondary { get; }
```

Whether it's a secondary tileset.

Read-only.

### `TilesetBuilder.Tiles(ModKey)`

```csharp
public TilesetBuilder Tiles(ModKey resource)
```

Sets the tiles from a resource: a `gba-4bpp` resource, or a PNG that's converted, of 8×8 tiles in order.

| Parameter | Type | Meaning |
|---|---|---|
| `resource` | `ModKey` | The tiles' resource key. |

**Returns:** the builder.

### `TilesetBuilder.Tiles(byte[])`

```csharp
public TilesetBuilder Tiles(byte[] tiles4bpp)
```

Sets the tiles as 4bpp bytes, 32 per tile.

| Parameter | Type | Meaning |
|---|---|---|
| `tiles4bpp` | `byte[]` | The tiles. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentException` if the bytes are empty or not a multiple of 32, and `ArgumentNullException` if
`tiles4bpp` is null.

### `TilesetBuilder.Palette(int, ModKey)`

```csharp
public TilesetBuilder Palette(int slot, ModKey resource)
```

Sets one palette from a resource: a `gba-palette` of 16 colours, or a PNG's palette, padded to 16 colours.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The BG palette it's loaded into: 0 to `NUM_PALS_IN_PRIMARY` − 1 for a primary tileset, from `NUM_PALS_IN_PRIMARY` for a secondary one. |
| `resource` | `ModKey` | The palette's resource key. |

**Returns:** the builder.

### `TilesetBuilder.Palette(int, ushort[])`

```csharp
public TilesetBuilder Palette(int slot, ushort[] colours)
```

Sets one palette from 16 colours given directly, as 15-bit BGR values.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The BG palette it's loaded into, as for the other overload. |
| `colours` | `ushort[]` | The 16 colours. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentException` unless there are exactly 16 colours, and `ArgumentNullException` if
`colours` is null.

### `TilesetBuilder.Metatile(ushort[], int, int)`

```csharp
public TilesetBuilder Metatile(ushort[] tiles, int behavior = 0, int layerType = 0)
```

Adds the next metatile. Its ID is its index in this tileset, plus `NUM_METATILES_IN_PRIMARY` for a secondary tileset.

| Parameter | Type | Meaning |
|---|---|---|
| `tiles` | `ushort[]` | Eight tile entries, bottom layer first. [`Entry`](#tilesetbuilderentryint-int-bool-bool) makes one. |
| `behavior` | `int` | The metatile's behaviour, an `MB_` value, 0 to 255. |
| `layerType` | `int` | 0 normal, 1 covered, 2 split. Up to 15. |

**Returns:** the builder.

**Default:** `behavior` and `layerType` are 0.

**Warnings.** Throws `ArgumentNullException` if `tiles` is null, `ArgumentException` unless there are exactly eight
entries, and `ArgumentOutOfRangeException` for a behaviour or layer type out of range.

### `TilesetBuilder.Entry(int, int, bool, bool)`

```csharp
public static ushort Entry(int tile, int palette, bool hflip = false, bool vflip = false)
```

Makes a tile entry for [`Metatile`](#tilesetbuildermetatileushort-int-int).

The tile number counts across BG VRAM, so a secondary tileset's first tile is `NUM_TILES_IN_PRIMARY`.

| Parameter | Type | Meaning |
|---|---|---|
| `tile` | `int` | The tile number, 0 to 1023. |
| `palette` | `int` | The BG palette, 0 to 15. |
| `hflip` | `bool` | Whether the tile is flipped horizontally. |
| `vflip` | `bool` | Whether the tile is flipped vertically. |

**Returns:** the entry: the tile in bits 0 to 9, horizontal flip in bit 10, vertical flip in bit 11, palette in bits 12
to 15.

**Default:** no flips.

**Warnings.** Throws `ArgumentOutOfRangeException` for a tile or palette out of range.
