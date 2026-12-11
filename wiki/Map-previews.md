A map preview is the full-screen picture of a place, with its name, that Emerald Expansion can show as the player
arrives somewhere, as it does for some caves and forests. A mod can give a place a preview of its own, or show one on
request, through [`game.MapPreviews`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MapPreviews.md#gamemappreviews).

Previews belong to region map sections, the named places such as `MAPSEC_PETALBURG_CITY`. A section you add has its
own ID too; see [maps](Maps#add-what-maps-are-made-of).

## Give a place a preview

Register a preview for a section while your mod loads. Reuse one of the game's own pictures, or give your own:

```csharp
uint petalburg = (uint)game.Ids.Tables["mapSections"]["MAPSEC_PETALBURG_CITY"];
game.MapPreviews.Register(petalburg, new MapPreviewDefinition
{
    RetainedAsset = game.MapPreviews.RetainedAssets[0],
    DurationFrames = 120,
});
```

- [`RetainedAssets`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MapPreviews.md#gamemappreviewsretainedassets) names the game's own preview screens.
- For a picture of your own, set [`Graphics`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MapPreviews.md#mappreviewgraphics) instead: 4bpp tiles, a
  32×32 tilemap and its palettes.
- `ShowMapName`, `DurationFrames` and `VisitedFlag` set whether the name shows, for how long, and which flag records that
  the player has seen it.

A preview can be for one time of day, or for any
([`MapPreviewTime`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MapPreviews.md#mappreviewtime)). A registration for the exact time wins over one for
any time. Among registrations for the same section and time, from any mod, the mod higher in the [load order](Load-order) wins.

Registering also changes what the game shows by itself: the game asks for a registered preview before looking in its
own table, so your preview shows as the player enters that section.

## Show a preview now

[`Request`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MapPreviews.md#gamemappreviewsrequestuint) shows a section's preview at the next idle moment,
whether or not the game would show one, and then returns the player to the field:

```csharp
var request = game.MapPreviews.Request(petalburg);
```

It shows the winning registration for the section, from any mod, or else the game's own. You can call it from any
thread, and follow the request to its end.

A soft reset cancels open requests. Registered previews stay as they are, because mods don't load again after a reset.
