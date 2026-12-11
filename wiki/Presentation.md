Presentation is how something other than the game's own picture shows the game: a renderer that draws the overworld in
3D, a minimap, an overlay that marks where things are. The SDK reads what the field holds, the map, the camera, the
objects on it and the transitions on screen, so your code can draw it its own way. It only reads; the game runs as it
always does.

There are two levels, and most mods want the first.

## Read the field

[`game.Presentation`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Presentation.md#expansiongamepresentation) is a
[`FieldPresentation`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/FieldPresentation.md#fieldpresentation), with four readers:

| Reader | What it reads |
|---|---|
| [`Map`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/FieldMapReader.md) | The loaded map's grid and tilesets, and the maps connected to it |
| [`Camera`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/FieldCameraReader.md) | Where the camera is |
| [`Actors`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/FieldActorReader.md) | The player and the other objects on the field: where they stand, which way they face, whether they're moving |
| [`Transitions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/FieldTransitionReader.md) | Fades, warps and menus over the field |

```csharp
mod.FrameFinished += () =>
{
    if (game.Presentation.Actors.TryReadPlayer(out string? reason) is { } player)
        mod.Log.Info($"Player at {player}");
};
```

The readers read the game's memory without calling the game, so they cost it nothing. Read them on the game thread at
a frame boundary, such as in [`FrameFinished`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modframefinished), so every value comes
from the same moment.

The map, camera and actor readers each have `Try…` forms (`TryReadGrid`, `TryRead`, `TryReadPlayer` and others) that return `null` with a reason when they can't read, such
as when the field isn't loaded, or the build lacks a struct it needs. Use those whenever the game may not be on the
field. The transition reader always returns a state, and lists what it couldn't read in its `Issues`.

The readers say only what the game holds. During a fade, a menu or a battle, deciding whether to keep showing your view
is up to your code.

## Draw the whole scene

A renderer that replaces the overworld's picture needs more than readers: one description of the world for each frame,
and the images to texture it. [`game.CreateScenePresentation`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Presentation.md#expansiongamecreatescenepresentation)
gives you Emerald Expansion's scene source, [`EmeraldScenePresentation`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Presentation/EmeraldScenePresentation.md#emeraldscenepresentation):

- [`Sample`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IScenePresentationSource.md#iscenepresentationsourcesamplelong), once a frame, gives a
  [`SceneSample`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/SceneSample.md#scenesample): whether the frame shows the world, a native screen
  such as a battle, or a transition, with the world, camera and actors.
- [`TryGetImage`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IPresentationImageSource.md#ipresentationimagesourcetrygetimagemodkey) gives the
  tile sheets and sprite sheets the world description names.

Make one source and sample every frame through it: a source reuses the world description it built until the map, its
layout, its tilesets or its connections change, or its blocks or palettes do, which is what keeps sampling cheap.

The host's own 3D view, which the player turns on with F9, draws from the scene source the SDK's built-in mod
provides. To change what that view draws, rather than writing a renderer, provide a scene source of your own with
[`mod.Provide`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modprovidett). The SDK's built-in mod is below every player mod in the
[load order](Load-order), so yours is used; of two mods' sources, the one higher in the load order is.
