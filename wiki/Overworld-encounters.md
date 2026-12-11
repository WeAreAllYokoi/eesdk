In Emerald Expansion, wild Pokémon can walk around the map where the player sees them, instead of jumping out of the
grass: walking into one starts the battle. They come in two kinds. **Generated** encounters are the ones the game spawns
by itself in grass and water. **Manual** encounters are objects a map declares, at places the map chooses. A mod
switches the generated ones on, places manual ones, and sets how they behave, through
[`game.OverworldEncounters`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ManualEncounterTemplates.md#gameoverworldencounters).

## Let the game spawn them

Generated encounters are off in build 46. Turn them on while your mod loads:

```csharp
game.Config.ConfigureNamed("WE_OW_ENCOUNTERS", "TRUE");
```

The game then spawns them from each map's own wild encounters, when it has free objects, sprites and palettes, and the
usual conditions allow: no DexNav search, no script running, and, under a Repel, only Pokémon the Repel allows. To switch them off for a while, bind
`WE_OWE_FLAG_DISABLED` and set its flag; see [feature bindings](Feature-bindings).

From a game callback, [`Count`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/OverworldEncounters.md#gameoverworldencounterscountguestcontext-overworldencounterkind)
says how many are out, and [`RemoveGenerated`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/OverworldEncounters.md#gameoverworldencountersremovegeneratedguestcontext)
clears the generated ones.

## Place an encounter on a map

Declare a manual encounter while your mod loads: its local ID, species, level and place.

```csharp
game.OverworldEncounters.DeclareManual(game.Ids.Maps["MAP_ROUTE102"],
    new ManualEncounterTemplate(30, (uint)game.Ids.Species["SPECIES_RALTS"], 12, new OverworldEncounterPosition(20, 9)));
```

The SDK adds it to the map's objects each time the game loads the map, after the map's own objects, and after those of mods
lower in the load order than yours.
The game then treats it as a wild encounter object: it can have a hiding flag and a script, like any map object. See
[`ManualEncounterTemplate`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ManualEncounterTemplates.md#manualencountertemplate) for what it carries.

Choose a local ID that neither the map nor another mod uses. A clash is found only when the game first loads the map,
and stops the game.

To bring one out now, rather than when the map loads, use
[`SpawnManual`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ManualOverworldEncounters.md#gameoverworldencountersspawnmanualguestcontext-manualencounterspawnrequest)
with its local ID, and [`RemoveManual`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ManualOverworldEncounters.md#gameoverworldencountersremovemanualguestcontext-manualoverworldencounter)
to take it away.

Manual declarations last until the game is closed: a soft reset keeps them, because mods aren't loaded again after a
reset.

## Set how they behave

An encounter on the map ignores, chases, flees from, watches or approaches the player, with a view distance and speeds.
[`SetSpeciesBehavior`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/OverworldEncounterBehaviors.md#gameoverworldencounterssetspeciesbehavioruint-overworldencounterbehavior)
gives one species its own behaviour, and
[`SetBehaviorRow`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/OverworldEncounterBehaviors.md#gameoverworldencounterssetbehaviorrowuint-overworldencounterbehavior)
changes one of the game's behaviour rows. [`Configure`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/OverworldEncounterBehaviors.md#gameoverworldencountersconfigureoverworldencounterrestriction-bool)
switches the game's limits on their movement.
