# OverworldArtwork.cs

Source: `src/EmeraldExpansion.Sdk/Maps/OverworldArtwork.cs`. Namespace: `EmeraldExpansion.Sdk.Maps`.

A species' map sprite: the overworld graphics that following Pokémon and visible wild encounters show for it.

## `OverworldArtwork`

```csharp
public static class OverworldArtwork
```

An extension method for species rows that sets the species' overworld graphics (`SpeciesInfo.overworldData` and its
palettes).

### `OverworldArtwork.SetOverworldArtwork(IRowWriter, ContentRef, ModKey, ModKey, ModKey?)`

```csharp
public static IRowWriter SetOverworldArtwork(this IRowWriter row, ContentRef likeSpecies, ModKey frames, ModKey palette, ModKey? shinyPalette = null)
```

Sets a species' overworld graphics, on a species row a mod adds or replaces.

The frames are shown with the size, sprite shape, animations and shadow of another species' overworld graphics. So the
sheet needs as many frames as that species' animations show, in its order. The palettes are loaded the way the game
loads a follower's own palette. The frames are placed uncompressed, whether or not the other species' are.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The species row being written. |
| `likeSpecies` | `ContentRef` | The species whose overworld graphics these are shaped like. |
| `frames` | `ModKey` | The frames: a `gba-4bpp` resource or PNG, frames stacked top to bottom. |
| `palette` | `ModKey` | The palette, 16 colours. |
| `shinyPalette` | `ModKey?` | The shiny palette, 16 colours. |

**Returns:** `row`, for chaining.

**Default:** `shinyPalette` is `null`, which uses the normal palette.

**When it fires:** like every row helper, while the registry composes content as the game starts.

**Warnings.** Throws `ArgumentNullException` if `row` is null. Throws `InvalidOperationException` if a resource can't
be resolved, a palette isn't 16 colours, `likeSpecies` has no overworld graphics, or the sheet isn't a whole number of
that species' frames. Throws `KeyNotFoundException` if `likeSpecies` names no species, or if the build's descriptor
lacks the `SpeciesInfo`, `ObjectEventGraphicsInfo` or `SpriteFrameImage` struct, a member of them, or the
`TAG_NONE` or `OBJ_EVENT_PAL_TAG_DYNAMIC` constant. Any exception here stops composition, so the game doesn't start (see
[`GraphicsRows`](../Assets/GraphicsRows.md#graphicsrows)).

**Example:**

```csharp
ModKey Own(string name) => ModKey.Of(mod.Manifest.Id, name);
mod.Resources.Add(mod, Own("pixelpup/overworld"), GbaFormats.Png, () => mod.ReadFile("assets/pixelpup-overworld.png"));
mod.Resources.Add(mod, Own("pixelpup/overworld-palette"), GbaFormats.Png, () => mod.ReadFile("assets/pixelpup-overworld.png"));

game.Content.Add(ExpansionContent.Species, "pixelpup", row => row
    .CopyFrom("SPECIES_EEVEE")
    .SetOverworldArtwork("SPECIES_EEVEE", Own("pixelpup/overworld"), Own("pixelpup/overworld-palette")));
```
