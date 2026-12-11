Berry trees grow from berries the player plants in soft soil, and are watered, weeded and picked. A mod can do all of
that from C#, through [`game.Berries`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberries), and change how berries grow.

## Plant, water and pick

Each action is the same transaction the tree's script and the bag use: the berry leaves the bag, the planting is
counted, the picked berries go into the bag, the tree is removed. So nothing happens twice, whether the player does it
or your mod does. Run them from field-boundary work:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var berries = game.Berries;
    var result = berries.Harvest(ctx, 2);
    if (result.Succeeded)
        mod.Log.Info($"Picked {result.Count} of item {result.BerryItem}");
    else if (result.Before.Stage == BerryStage.NoBerry)
        berries.Plant(ctx, 2, (uint)game.Ids.Items["ITEM_ORAN_BERRY"]);
});
```

| Action | What it does |
|---|---|
| [`Inspect`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriesinspectguestcontext-int) | Reads a tree: its berry, stage and yield |
| [`Plant`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriesplantguestcontext-int-uint) | Plants a berry from the bag in empty soil |
| [`Water`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberrieswaterguestcontext-int) | Waters it |
| [`ApplyMulch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriesapplymulchguestcontext-int-uint) | Puts down mulch from the bag |
| [`PullWeeds`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriespullweedsguestcontext-int) | Pulls its weeds |
| [`Harvest`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriesharvestguestcontext-int) | Picks it, if all the berries fit in the bag |

Each returns what happened and the tree before and after. Trees are numbered 0 to
[`TreeCount`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriestreecount) − 1, the game's berry tree IDs, which map objects carry.

## Change how berries grow

Growth runs on the game's own clock. How trees grow is set by the `OW_BERRY_*` options, all off in build 46: watering
that matters, soil that can always be watered, trees that never wither, mulch, weeds, pests and mutations. Turn them on
through [configuration](Configuration):

```csharp
game.Config.ConfigureNamed("OW_BERRY_MOISTURE", "TRUE");
game.Config.ConfigureNamed("OW_BERRY_WEEDS", "TRUE");
```

## Pests

With pests on, a tree can have Pokémon in it. [`PestSpecies`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriespestspeciesguestcontext-uint)
says which, and [`RequestPestInteraction`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriesrequestpestinteractionint) starts the
encounter, through the tree's own pest script and its wild battle. The tree must be the one the player is facing, or
the request is rejected. The result arrives once the field is idle again.

One encounter runs at a time. A second request that comes up while the first is still running is rejected with
`Busy`, so wait for the first result before asking again.

Put [`Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriesrequirements), and
[`PestRequirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Berries.md#gameberriespestrequirements) if you use pests, in your manifest's
`requires`.
