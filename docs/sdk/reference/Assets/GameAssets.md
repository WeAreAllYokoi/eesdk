# GameAssets.cs

Source: `src/EmeraldExpansion.Sdk/Assets/GameAssets.cs`. Namespace: `EmeraldExpansion.Sdk.Assets`.

The catalog of the game's own graphics. The SDK gives every species, item and trainer picture a resource key, such as
`game:pokemon/eevee/front`, and registers it with the resource store. A mod can then require it, read it or replace it.
[Graphics](https://github.com/WeAreAllYokoi/eesdk/wiki/Graphics) shows how to use it.

## `AssetSite`

```csharp
public sealed record AssetSite
```

The table row member that points at an asset.

Most assets hang off one member of a table row, `Table[Row].Field`. A trainer picture goes through one more step: the row
points at a record, and the record points at the image or palette, `Table[Row].Field->Inner`. When a replacement is
served, the SDK changes the pointer at this site. For a trainer picture, it copies the record, changes the inner pointer in the
copy and points the row at the copy, as [`AssetReplacement`](AssetReplacement.md#assetreplacement) describes.

### `AssetSite(string, string, uint, string, string?, string?)`

```csharp
public AssetSite(string Table, string RowStruct, uint Row, string Field, string? Inner = null, string? InnerStruct = null)
```

Describes a site. The SDK makes these when it builds the catalog; one a mod makes itself points at nothing in the
game.

| Parameter | Type | Meaning |
|---|---|---|
| `Table` | `string` | The table's symbol, such as `gSpeciesInfo`. |
| `RowStruct` | `string` | The struct of one row, such as `SpeciesInfo`. |
| `Row` | `uint` | The row's index. |
| `Field` | `string` | The row member that points at the asset, or at the record that does. |
| `Inner` | `string?` | The member of that record that points at the asset, or `null` when `Field` points at it directly. |
| `InnerStruct` | `string?` | The record's struct, or `null` when there's no record. |

### `AssetSite.Table`

```csharp
public string Table { get; init; }
```

The table's symbol: `gSpeciesInfo`, `gItemsInfo` or `gTrainerPicInfo`.

Set when the object is created (`init`), read-only after that.

### `AssetSite.RowStruct`

```csharp
public string RowStruct { get; init; }
```

The struct of one row of the table.

Set when the object is created (`init`), read-only after that.

### `AssetSite.Row`

```csharp
public uint Row { get; init; }
```

The row's index: the species, item or trainer picture ID.

Set when the object is created (`init`), read-only after that.

### `AssetSite.Field`

```csharp
public string Field { get; init; }
```

The row member that points at the asset (`frontPic`, `palette`), or at the record that does.

Set when the object is created (`init`), read-only after that.

### `AssetSite.Inner`

```csharp
public string? Inner { get; init; }
```

The member of the record that `Field` points at, such as `imageData` in a trainer's `TrainerFrontPicInfo`. It's `null`
when `Field` points at the asset itself. A trainer's back sprite uses a two-step member here, `image.data`.

Set when the object is created (`init`), read-only after that.

### `AssetSite.InnerStruct`

```csharp
public string? InnerStruct { get; init; }
```

The struct of the record that `Field` points at, or `null` when there's no record.

Set when the object is created (`init`), read-only after that.

### `AssetSite.ToString()`

```csharp
public override string ToString()
```

The site in C notation, for log messages.

**Returns:** `Table[Row].Field`, followed by `->Inner` when there's an inner member. For example,
`gTrainerPicInfo[3].frontPic->imageData`.

## `AssetStorage`

```csharp
public enum AssetStorage
```

How the game stores one of its graphics. The SDK uses it to decide how to read the original and in what form to
place a replacement.

| Value | Number | Meaning |
|---|---|---|
| `Compressed` | 0 | Compressed with a header that the game's `DecompressDataWithHeader*` routines read: LZ77, or smol, Expansion's own format. A replacement is placed LZ77-compressed. |
| `Raw` | 1 | Stored as the game uses it: palettes, footprints and uncompressed sprite frames, and icons in builds before 41. A replacement is placed as it is. |
| `RlFast` | 2 | A Pokémon icon compressed in Expansion's rlfast format, from build 41 on. A replacement is stored in the same format. |

## `GameAsset`

```csharp
public sealed record GameAsset
```

One of the game's graphics: its key, its format, where the build keeps it and the row member that points at it.

### `GameAsset(ModKey, string, AssetStorage, uint, int, AssetSite)`

```csharp
public GameAsset(ModKey Key, string Format, AssetStorage Storage, uint Address, int Size, AssetSite Site)
```

Describes an asset. The SDK makes these when it builds the catalog; a mod gets them from
[`GameAssets.TryGet`](#gameassetstrygetmodkey-gameasset) or [`GameAssets.All`](#gameassetsall).

| Parameter | Type | Meaning |
|---|---|---|
| `Key` | `ModKey` | Its resource key, such as `game:pokemon/eevee/front`. |
| `Format` | `string` | The format of its decoded bytes: `gba-4bpp`, `gba-palette` or `gba-1bpp`. |
| `Storage` | `AssetStorage` | How the build stores it. |
| `Address` | `uint` | Where the build keeps it. For a compressed asset, that's the compressed stream. |
| `Size` | `int` | Its decoded size in bytes. |
| `Site` | `AssetSite` | The table row member that points at it. |

### `GameAsset.Key`

```csharp
public ModKey Key { get; init; }
```

The asset's resource key. A mod passes it to `mod.Resources.Replace` to replace the asset, and a manifest names it to
require the asset (`resource/game:pokemon/eevee/front`).

Set when the object is created (`init`), read-only after that.

### `GameAsset.Format`

```csharp
public string Format { get; init; }
```

The format of the asset's decoded bytes: `gba-4bpp` for pictures, icons and sprite frames, `gba-palette` for palettes,
and `gba-1bpp` for footprints.

Set when the object is created (`init`), read-only after that.

### `GameAsset.Storage`

```csharp
public AssetStorage Storage { get; init; }
```

How the build stores the asset.

Set when the object is created (`init`), read-only after that.

### `GameAsset.Address`

```csharp
public uint Address { get; init; }
```

Where the build keeps the asset, as a ROM address. For a compressed asset, this is the start of the compressed
stream, header included.

Set when the object is created (`init`), read-only after that.

### `GameAsset.Size`

```csharp
public int Size { get; init; }
```

The asset's decoded size in bytes.

For a compressed asset it comes from the compression header, worked out the way the game works it out
([`DecodedSize`](#gameassetsdecodedsizeuint-long)). A palette is always 32 bytes, an icon 1,024 and a footprint 32. A
trainer's back sprite takes the frame size its record gives. A replacement must decode to exactly this size.

Set when the object is created (`init`), read-only after that.

### `GameAsset.Site`

```csharp
public AssetSite Site { get; init; }
```

The table row member that points at the asset.

Set when the object is created (`init`), read-only after that.

## `GameAssets`

```csharp
public sealed class GameAssets
```

The game's own graphics as resources.

The host builds the catalog with [`Install`](#gameassetsinstallgameapidescriptor-funcstring-uint-readonlymemorybyte-actionstring)
while it prepares the game. It reads every species, item and trainer picture from the validated ROM, gives each one a
key by what it is, and registers it with `IResourceStore.AddGame`. All of this happens before any mod manifest is
checked, so a manifest can require one of these keys. These are the keys:

| Source table | Key | Parts |
|---|---|---|
| `gSpeciesInfo` | `game:pokemon/<name>/<part>` | `front`, `back`, `front-female`, `back-female`, `palette`, `shiny-palette`, `palette-female`, `shiny-palette-female`, `icon`, `icon-female`, `footprint` |
| `gItemsInfo` | `game:item/<name>/<part>` | `icon`, `icon-palette` |
| `gTrainerPicInfo` | `game:trainer/<name>/<part>` | `front`, `palette`, `back`, `back-palette` |

A name comes from the build's constant with its prefix dropped, in lower case with hyphens: `SPECIES_MR_MIME` is
`mr-mime`, and `TRAINER_PIC_HIKER` is `hiker`. When two constants have the same value, only the first in the build's
name table names that row. Only the base game's rows are named, not rows that mods add. A part
whose pointer is null is skipped. When two rows share a picture (a form drawn like its base species, say), each row
still gets its own key, and replacing one doesn't change the other.

**Warnings.** Expansion compresses some pictures with smol, its own format, which only the game itself can decode.
[`Read`](#gameassetsreadgameasset) refuses those, but they can still be required and replaced. The catalog exists
only on a build with content registries; on any other build, `Current` stays `null`.

### `GameAssets.Current`

```csharp
public static GameAssets? Current { get; }
```

The catalog the host installed.

It's `null` whenever the host didn't install it: on a build without content registries, when the host has no API
descriptor or stored ROM for the game, and when installing failed, in which case the host logs why. The host installs
it before mods load, so a mod's `Load` can use it whenever it isn't `null`.

Read-only.

**Example:**

```csharp
if (GameAssets.Current is { } assets
    && assets.TryGet(ModKey.Parse("game:pokemon/eevee/front"), out var eevee))
{
    mod.Log.Info($"Eevee's front picture is {eevee.Size} bytes, pointed at by {eevee.Site}.");
}
```

### `GameAssets.Descriptor`

```csharp
public GameApiDescriptor Descriptor { get; }
```

The API descriptor of the build that the catalog was read from.

Read-only.

### `GameAssets.IconPalettes`

```csharp
public uint? IconPalettes { get; }
```

Where `gMonIconPalettes` is: the game's shared Pokémon icon palettes. Each icon picks one of them through its
`iconPalIndex`. It's `null` if the build has no such symbol.

[`GraphicsRows.Icon`](GraphicsRows.md#graphicsrowsiconirowwriter-modkey-int) uses it to check that a PNG icon is drawn
in the colours of the palette it picks.

Read-only.

### `GameAssets.All`

```csharp
public IReadOnlyCollection<GameAsset> All { get; }
```

Every asset in the catalog.

Read-only.

### `GameAssets.TryGet(ModKey, GameAsset?)`

```csharp
public bool TryGet(ModKey key, out GameAsset? asset)
```

Looks up one of the game's graphics by key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The key, such as `game:item/potion/icon`. |
| `asset` | `GameAsset?` | The asset, when there is one; otherwise `null`. |

**Returns:** `true` if the catalog has an asset by that key. Keys that mods add aren't in the catalog.

### `GameAssets.Install(GameApiDescriptor, Func<string, uint?>, GameImage, Action<string>)`

```csharp
public static GameAssets Install(GameApiDescriptor descriptor, Func<string, uint?> address, GameImage rom, Action<string> log)
```

Builds the catalog from the ROM and registers each asset as a game resource. The host calls this; a mod doesn't need to.

It reads everything from `rom`, in the cartridge or an extended ROM's data, so it works before the game starts. Each
asset is registered with `IResourceStore.AddGame` unless the game already has a claim on that key. Installing a second
time replaces `Current` and registers no key twice. At the end it logs how many graphics it named and how many it
registered.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor, which gives the table layouts, name tables and constants. |
| `address` | `Func<string, uint?>` | Looks up a data symbol's address, returning `null` when the build has no symbol by that name. |
| `rom` | `GameImage` | The validated ROM by the game's addresses ([`IPluginContext.StoredGame`](../platform/IPluginContext.md#iplugincontextstoredgame)). |
| `log` | `Action<string>` | Receives a line for a table the build doesn't have, for missing trainer picture records, for each pointer outside the game's data and each compressed picture with a header the game wouldn't read, and the totals. A null pointer, a missing name table, and a species or item member the row struct lacks are skipped without a line. |

**Returns:** the catalog, which is also `Current` from then on.

**Warnings.** It throws:

- `NotSupportedException` if the build has no content registries;
- `ArgumentNullException` if `descriptor`, `address` or `rom` is null;
- `KeyNotFoundException` if the descriptor lacks something it reads: the `SpeciesInfo`, `ItemInfo`, `TrainerPicInfo` or
  `SpriteFrameImage` struct, a member of a trainer picture's row or records, a `FIRST_ADDED_*` constant when the
  descriptor didn't measure the table's length, or `SMOL_IMAGE_SIZE_MULTIPLIER` once it finds a compressed picture;
- `OverflowException` if a `FIRST_ADDED_*` constant it reads is below 1, or a smol image's size doesn't fit in an `int`
  ([`DecodedSize`](#gameassetsdecodedsizeuint-long)).

Some things are skipped with a log line rather than an error: a table the build doesn't have, a build that describes
no `TrainerFrontPicInfo` or `TrainerBackPicInfo`, a pointer outside the cartridge and the extended ROM's data, and a
compressed picture whose header the game wouldn't read.

### `GameAssets.Install(GameApiDescriptor, Func<string, uint?>, ReadOnlyMemory<byte>, Action<string>)`

```csharp
public static GameAssets Install(GameApiDescriptor descriptor, Func<string, uint?> address, ReadOnlyMemory<byte> rom, Action<string> log)
```

The same, for a plain ROM's bytes: `rom` is read as a cartridge, its first 32 MiB at `0x08000000`, with no extended
data. It works as the [`GameImage` overload](#gameassetsinstallgameapidescriptor-funcstring-uint-gameimage-actionstring)
does, with an image that has no segments; pass a `GameImage` for an extended ROM.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor, which gives the table layouts, name tables and constants. |
| `address` | `Func<string, uint?>` | Looks up a data symbol's address, returning `null` when the build has no symbol by that name. |
| `rom` | `ReadOnlyMemory<byte>` | The validated ROM (`Recomp.StoredROM`). |
| `log` | `Action<string>` | Receives the same lines. |

**Returns:** the catalog, which is also `Current` from then on.

**Warnings.** It throws as the `GameImage` overload does:

- `NotSupportedException` if the build has no content registries;
- `ArgumentNullException` if `descriptor` or `address` is null;
- `KeyNotFoundException` if the descriptor lacks something it reads: the `SpeciesInfo`, `ItemInfo`, `TrainerPicInfo` or
  `SpriteFrameImage` struct, a member of a trainer picture's row or records, a `FIRST_ADDED_*` constant when the
  descriptor didn't measure the table's length, or `SMOL_IMAGE_SIZE_MULTIPLIER` once it finds a compressed picture;
- `OverflowException` if a `FIRST_ADDED_*` constant it reads is below 1, or a smol image's size doesn't fit in an `int`
  ([`DecodedSize`](#gameassetsdecodedsizeuint-long)).

Some things are skipped with a log line rather than an error: a table the build doesn't have, a build that describes
no `TrainerFrontPicInfo` or `TrainerBackPicInfo`, a pointer outside the ROM, and a compressed picture whose header the
game wouldn't read.

### `GameAssets.PaletteBytes`

```csharp
public const int PaletteBytes = 32
```

The size of a 16-colour palette, at two bytes per colour.

Read-only.

### `GameAssets.IconBytes`

```csharp
public const int IconBytes = 1024
```

The size of a Pokémon icon: two 32×32 frames at 4 bits per pixel.

Read-only.

### `GameAssets.FootprintBytes`

```csharp
public const int FootprintBytes = 32
```

The size of a footprint: 16×16 at 1 bit per pixel.

Read-only.

### `GameAssets.Footprint1bpp`

```csharp
public const string Footprint1bpp = "gba-1bpp"
```

The resource format of a footprint: 1-bit-per-pixel tiles. A footprint is accepted only already converted to this
format.

Read-only.

### `GameAssets.DecodedSize(uint, long)`

```csharp
public static int DecodedSize(uint headerWord, long smolMultiplier)
```

Works out the decoded size from a compression header, the way the game's `GetDecompressedDataSize` does.

The low four bits of the header select the format:

- `0`: LZ77. The size is the top 24 bits.
- `8`: a smol tilemap. The size is bits 4 to 17.
- Anything else: a smol image. The size is bits 4 to 17 times `smolMultiplier`.

| Parameter | Type | Meaning |
|---|---|---|
| `headerWord` | `uint` | The first 32-bit word of the compressed data. |
| `smolMultiplier` | `long` | The build's `SMOL_IMAGE_SIZE_MULTIPLIER`. |

**Returns:** the decoded size in bytes.

**Warnings.** It throws `OverflowException` if a smol image's size doesn't fit in an `int`.

### `GameAssets.Read(GameAsset)`

```csharp
public byte[] Read(GameAsset asset)
```

Reads an asset's decoded bytes from the ROM, in its [`Format`](#gameassetformat). This is also what the resource store
returns when something reads one of the game's resources by key.

| Parameter | Type | Meaning |
|---|---|---|
| `asset` | `GameAsset` | The asset to read. |

**Returns:** a raw asset's bytes as they're stored, or an LZ77 asset's bytes decompressed.

**Warnings.** It throws `NotSupportedException` for a smol-compressed asset, because only the game decodes smol, and
`ArgumentNullException` if `asset` is null.

### `GameAssets.ReplaceSpeciesArt(Mod, string, Func<string, Func<byte[]>?>)`

```csharp
public IReadOnlyList<ModKey> ReplaceSpeciesArt(Mod mod, string species, Func<string, Func<byte[]>?> file)
```

Replaces a species' art as a set.

It's meant for a mod that ships a species' art in a style of its own. To switch to Emerald Expansion's GBA-style art,
which build 46's ROM holds for the species that have it, select `P_GBA_STYLE_SPECIES_GFX` instead; see
[configuration](https://github.com/WeAreAllYokoi/eesdk/wiki/Configuration). For each part the catalog names for the species (`front`, `back`, `palette`,
`shiny-palette`, the female parts, `icon` and so on), it calls `file` with the part's name. When `file` returns a
source, that source replaces the part through `mod.Resources.Replace`, registered in the part's own format. When it
returns `null`, the game's own part is kept.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The mod that owns the replacements. |
| `species` | `string` | The species, by its asset name (`mr-mime`) or its constant (`SPECIES_MR_MIME`). |
| `file` | `Func<string, Func<byte[]>?>` | Given a part's name, returns the source of the replacement's bytes, or `null` to keep the game's part. |

**Returns:** the keys it replaced.

**Warnings.** The bytes must already be in the part's format: 4bpp tiles for a picture or icon, a palette for a
palette. They're registered as that format, so they aren't converted, and a PNG won't work here. To replace a part
with a PNG, call `mod.Resources.Replace` yourself with the `png` format. It throws `ArgumentNullException` if `mod`,
`species` or `file` is null, and `KeyNotFoundException` if the catalog names no art for the species. Sizes are checked when the game starts, not here. Each replacement must decode to its
original's size, and one that doesn't is refused then with a warning, and the game's own part is kept (see
[`AssetReplacement`](AssetReplacement.md#assetreplacement)).

**Example:**

```csharp
// Mr. Mime's front and back pictures and palette from this mod, preconverted; everything else stays the game's.
GameAssets.Current?.ReplaceSpeciesArt(mod, "SPECIES_MR_MIME", part => part switch
{
    "front" => () => mod.ReadFile("art/mr-mime-front.4bpp"),
    "back" => () => mod.ReadFile("art/mr-mime-back.4bpp"),
    "palette" => () => mod.ReadFile("art/mr-mime.gbapal"),
    _ => null,
});
```

### `GameAssets.Slug(string)`

```csharp
public static string Slug(string name)
```

Turns a constant's name, without its prefix, into the form used in keys.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name, such as `MR_MIME`. |

**Returns:** the name in lower case, with underscores as hyphens: `mr-mime`.
