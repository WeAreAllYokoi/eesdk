Build 46 keeps Kanto beside Hoenn: Kanto's maps, scripts, trainers and rematches from FireRed and LeafGreen, with its
own story flags and vars, saved with every save. A mod finds out which region a map is in, and sets up Kanto's content
when the player first goes there, through [`game.Regions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregions).

## What Kanto has, and doesn't

On a Kanto map, the game uses the FireRed and LeafGreen version of the services it has both of, such as the PC tiles,
the TV, and the surfing and cycling music. Everywhere else is Emerald, unchanged.

Not kept: Kanto's wild encounters, the FireRed and LeafGreen title screen, Oak's introduction and their credits. A new
game is always Emerald's, so nothing sets Kanto up unless a mod does.

## Set Kanto up for the player

A mod that brings the player to Kanto, by a script or a [teleport](Maps#move-the-player), also sets up Kanto's content
the first time:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    if (game.Regions.Current(ctx) == Region.Kanto && !game.Regions.IsInitialized(ctx, Region.Kanto))
        game.Regions.Initialize(ctx, Region.Kanto);
});
```

[`Initialize`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregionsinitializeguestcontext-region) sets Kanto's map flags and vars as a new
FireRed or LeafGreen game does. They're all in Kanto's own banks, so no Emerald flag or var changes, and the result is
saved. Don't call it while the game is setting up a new game.
[`IsInitialized`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregionsisinitializedguestcontext-region) says whether that has happened in
this save.

## Ask about regions

From a game callback:

- [`Current`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregionscurrentguestcontext) is the region the player is in.
- [`RegionOf`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregionsregionofguestcontext-mapid) is a map's region.
- [`MapsIn`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregionsmapsinguestcontext-region) lists a region's maps.
- [`IsFrlgContent`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Regions.md#gameregionsisfrlgcontentguestcontext) says whether the game is using the
  FireRed and LeafGreen services now.

Kanto's trainers rematch through their own VS Seeker path, which the SDK doesn't reach yet; see
[rematches](Rematches).
