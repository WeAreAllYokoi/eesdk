A mass outbreak is one species appearing often in one map's grass for a few days, as the TV news announces in
Emerald. A mod can start an outbreak of its own, start one of the game's own, read the one running and end it, through
[`game.Outbreaks`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaks).

## Start an outbreak

From field-boundary work, describe the outbreak and start it:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var status = game.Outbreaks.Start(ctx, new OutbreakDefinition(
        (uint)game.Ids.Species["SPECIES_RALTS"],
        [(uint)game.Ids.Moves["MOVE_GROWL"], (uint)game.Ids.Moves["MOVE_CONFUSION"]],
        Level: 8, Probability: 50, Days: 3, Location: game.Ids.Maps["MAP_ROUTE102"].Value));
    if (status != OutbreakStartStatus.Started)
        mod.Log.Info($"No outbreak: {status}");
});
```

The [`OutbreakDefinition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#outbreakdefinition) is the species, its moves, its level, the
percent chance it appears in place of the map's usual land encounters, how many days it lasts, and the map.

Every value is checked before anything is written, so a bad outbreak changes nothing and
[`Start`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksstartguestcontext-outbreakdefinition-bool) says why. An outbreak
already running isn't replaced unless you pass `replace: true`.
[`Validate`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksvalidateguestcontext-outbreakdefinition) checks one without
starting it.

The game then runs the outbreak itself: it counts the days down at its daily update, and ends it when they run out.
The outbreak is saved with the game.

## The game's own outbreaks

The game has a table of outbreaks of its own, the ones `setstaticoutbreak` starts.
[`StaticCount`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksstaticcount) and
[`Static`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksstaticguestcontext-uint) read them, and
[`StartStatic`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksstartstaticguestcontext-uint-bool) starts one.

## Read or end the running outbreak

[`Query`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksqueryguestcontext) reads the outbreak running now, or `null` when there's
none, and [`End`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Outbreaks.md#gameoutbreaksendguestcontext) ends it.

Scripts can do the same with the script builder's outbreak commands, such as `SetDynamicOutbreak` and
`ClearActiveOutbreak`; see [event scripts](Event-scripts).
