A mod changes the game's pictures through the resource store. Every Pokémon, item and trainer picture of build 46 has
a key, such as `game:pokemon/torchic/front`. Register a picture under that key and the game draws yours instead. A
species, item or trainer your mod adds is drawn from pictures you register under keys of your own.

You can ship pictures as PNG files. The runtime converts them to the GBA's formats.

## Replace one of the game's pictures

1. Find the key. Keys are `game:pokemon/<name>/<part>`, `game:item/<name>/<part>` and `game:trainer/<name>/<part>`,
   with the name from the build's constant: `SPECIES_MR_MIME` is `mr-mime`. The
   [key table](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/GameAssets.md#gameassets) lists every part.
2. Draw the replacement at the original's size. It must decode to exactly the same number of bytes, or the game keeps
   its own. For a Pokémon, that's usually:

   | Part | Size |
   |---|---|
   | `front` | 64×128: two 64×64 frames, one above the other |
   | `back` | 64×64 |
   | `icon` | 32×64: two 32×32 frames, one above the other |
   | `palette`, `shiny-palette` | 16 colours |
   | `footprint` | 16×16, already converted to `gba-1bpp` |

   For anything else, look the asset up and read its [`Size`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/GameAssets.md#gameassetsize): a
   picture at 4 bits per pixel takes 32 bytes per 8×8 tile.
3. Register it in `Load` with [`mod.Resources.Replace`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceStore.md#iresourcestorereplacemod-modkey-string-funcbyte):

   ```csharp
   mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/torchic/front"), GbaFormats.Png,
       () => mod.ReadFile("art/torchic-front.png"));
   mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/torchic/palette"), GbaFormats.Png,
       () => mod.ReadFile("art/torchic-front.png"));
   ```

4. Require the key in `mod.json`, so a build that doesn't have it refuses your mod instead of ignoring the
   replacement:

   ```json
   "requires": { "capabilities": ["resource/game:pokemon/torchic/front", "resource/game:pokemon/torchic/palette"] }
   ```

A picture is only pixels: each pixel is an index into the palette, and the palette is a separate part. So if you change
the colours, replace the palette too. Registering the same PNG for both, as above, keeps the picture's colours on the
indices it uses. The shiny palette uses the same indices, so check it still looks right, or replace it as well.

The game reads replacements once, as it starts. To see what it used, look in the game's log for a line
`Asset replacement: <key> from <your mod>` for each replacement, and a warning for each one it refused, with both
sizes. [`AssetReplacement.Applied`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/AssetReplacement.md#assetreplacementapplied) has the same list
in code.

## Draw the content you add

A species, item or trainer picture your mod adds gets its pictures from resources in your own namespace. Add them with
[`mod.Resources.Add`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceStore.md#iresourcestoreaddmod-modkey-string-funcbyte), then point
the row at them with the [`GraphicsRows`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/GraphicsRows.md#graphicsrows) helpers:

```csharp
ModKey Own(string name) => ModKey.Of(mod.Manifest.Id, name);
mod.Resources.Add(mod, Own("pixelpup/front"), GbaFormats.Png, () => mod.ReadFile("art/pixelpup-front.png"));
mod.Resources.Add(mod, Own("pixelpup/back"), GbaFormats.Png, () => mod.ReadFile("art/pixelpup-back.png"));

game.Content.Add(ExpansionContent.Species, "pixelpup", row => row
    .CopyFrom("SPECIES_EEVEE")
    .FrontPic(Own("pixelpup/front"))
    .BackPic(Own("pixelpup/back"))
    .Palette(Own("pixelpup/front")));
```

The helpers check each picture against the row when content is composed, just before the game starts, and stop the
start with a message naming the member if one doesn't fit. Copy the row from content that has pictures, as here, so the
sizes are known. [Content](Content) covers the rest of adding a species.

## Ship your pictures in the package

The template packages only `mod.json` and your mod's DLL. To ship files beside them, add them to `MyMod.csproj`:

```xml
<ItemGroup>
  <ModAsset Include="art/*.png" />
</ItemGroup>
```

and copy them in its `PackageMod` target, after the line that copies the DLL:

```xml
<Copy SourceFiles="@(ModAsset)" DestinationFiles="@(ModAsset->'$(ModStaging)%(Identity)')" />
```

Each file keeps its folder, so `mod.ReadFile("art/torchic-front.png")` finds it.

## Choose PNG or the game's own format

Register a PNG wherever you can: [`GbaFormats`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/GbaFormats.md#gbaformats) has what it's
converted to, and what's refused. Converted results are cached, so a picture is converted once, not every run.

- An indexed PNG keeps its palette and its indices exactly. A truecolour PNG is given indices in the order its colours
  appear ([`Png`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Png.md#png)). Use an indexed PNG when several pictures share one palette.
- At 4 bits per pixel, a picture can use at most 16 colours, and colour 0 is transparent.
- A footprint has no PNG converter. Register it as `gba-1bpp`, or provide a converter of your own
  ([`IResourceConverter`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceConverter.md#iresourceconverter) has one).
- Bytes already in a game format can be registered as that format: `gba-4bpp`, `gba-palette`
  ([`GbaFormats`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/GbaFormats.md#gbaformats)).

## Swap a species' whole art style

Build 46 draws Pokémon in the Gen 4 and 5 style, but its ROM also holds Emerald Expansion's GBA-style art, for the
species that have it. To switch the whole game to that style, select the option while your mod loads:

```csharp
game.Config.ConfigureNamed("P_GBA_STYLE_SPECIES_GFX", "TRUE");
```

That changes those species' pictures, palettes and where they're drawn, and the enemy shadows of far more species:
1,568 species rows in all. See
[configuration](Configuration).

For art the ROM doesn't have, [`GameAssets.ReplaceSpeciesArt`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/GameAssets.md#gameassetsreplacespeciesartmod-string-funcstring-funcbyte)
replaces one species' parts as a set. It takes bytes already in the game's formats, not PNGs.

## When two mods replace the same picture

The replacement of the mod higher in the [load order](Load-order) wins, and the game logs a warning naming both mods. [`mod.Resources.Claims`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceStore.md#iresourcestoreclaimsmodkey)
lists every mod that replaces a key.

## Graphics without a key

Some of the game's graphics, such as backgrounds and interface art, aren't in the catalog. A mod can still replace one
by its content: the key is a hash of its decoded tiles,
[`mod.Resources.ContentKey`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceStore.md#iresourcestorecontentkeyreadonlyspanbyte). The game
checks for these as it decompresses graphics, so a problem with one shows up the first time the game decompresses it,
not at the start. [`AssetReplacement`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/AssetReplacement.md#assetreplacement) has the details.
