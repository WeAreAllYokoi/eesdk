A mod can evolve the player's Pokémon from C#, through the game's own evolution code and scene, and add new ways for
species to evolve. Evolving goes through [`game.Evolution`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Evolution.md#gameevolution); new methods are
[behaviours](Behaviours#add-a-way-to-evolve).

## Ask what a Pokémon would evolve into

[`Check`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Evolution.md#gameevolutioncheckguestcontext-int-evolutiontrigger-uint) asks the game's own
evolution check, and changes nothing:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    uint moonStone = (uint)game.Ids.Items["ITEM_MOON_STONE"];
    var check = game.Evolution.Check(ctx, 0, EvolutionTrigger.Item, moonStone);
    if (check.Target != 0)
        mod.Log.Info($"The lead would evolve into species {check.Target}.");
});
```

The [trigger](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Evolution.md#evolutiontrigger) is how the evolution would happen: by level-up, by an item
used from the bag, by a script's `tryspecialevo`, or by something done in the overworld, such as spinning. The check
counts evolution methods that mods add too.

## Evolve a Pokémon

[`Request`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Evolution.md#gameevolutionrequestint-evolutiontrigger-uint-bool) evolves a party Pokémon the way
the game's own paths do:

```csharp
var request = game.Evolution.Request(0, EvolutionTrigger.Item, moonStone);
```

At the next idle moment, the game checks again and runs its evolution scene. The row's conditions use up what they
consume, an evolution item is used up unless it's a key item, and the player may press B to stop it where the game
allows that. Pass `allowCancel: false` to stop them stopping it.

The request tells you how it ended: `Completed` if the Pokémon is now the target species, `Cancelled` if it isn't,
`Refused`, `Busy` or `Faulted` if it couldn't start (`Busy` means your mod's last evolution was still running). You can
call `Request` from any thread.

## Add evolution rows

To change how a species evolves, patch its `evolutions` list as [content](Content). To evolve by a rule the game
doesn't have, such as holding a charm at night, add an evolution method of your own; see
[behaviours](Behaviours#add-a-way-to-evolve). Build 46 doesn't carry the names of its own evolution methods, such as
`EVO_ITEM`, so an evolution row has to give the game's method by number.
