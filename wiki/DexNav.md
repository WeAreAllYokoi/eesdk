DexNav is Emerald Expansion's tool for finding Pokémon: from its screen, the player chooses a species seen in the
area, then creeps towards it in the grass until a battle starts. The more often a species is found this way, the higher
its search level, and the better what's found. A mod switches DexNav on, and reads and drives it from C#, through
[`game.DexNav`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNav.md#gamedexnav).

## Switch it on

DexNav is off in build 46, and it needs four bindings before it works. While your mod loads:

```csharp
game.Config.ConfigureNamed("DEXNAV_ENABLED", "TRUE");
foreach (var binding in new[] { "DN_FLAG_SEARCHING", "DN_FLAG_DETECTOR_MODE", "DN_VAR_SPECIES", "DN_VAR_STEP_COUNTER" })
    game.Config.ConfigureNamed(binding, "TRUE");

// Optional: encounters use each species' search level
game.Config.ConfigureNamed("USE_DEXNAV_SEARCH_LEVELS", "TRUE");
```

To put DexNav in the start menu, bind `DN_FLAG_DEXNAV_GET` too, and set its flag when the player gets DexNav. See
[feature bindings](Feature-bindings).

## Open the screen or start a search

- [`RequestGui`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNavGui.md#gamedexnavrequestgui) opens the game's DexNav screen at the next idle moment,
  and tells you how the player left it.
- [`RequestSearch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNavSearch.md#gamedexnavrequestsearchdexnavselection) starts a search for a species
  you choose, and follows it to its end: found and battled, or given up.
- [`RequestRegisteredSearch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNavSearch.md#gamedexnavrequestregisteredsearch) starts one for the species
  the player registered.

Each returns a request you can watch. You can call them from any thread; they wait until the field is free.

## Search levels and the registered species

From a game callback, read and change each species'
[search level](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNav.md#gamedexnavgetsearchlevelguestcontext-uint) and the
[species registered](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNav.md#gamedexnavgetselectionguestcontext) for the next search:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    uint ralts = (uint)game.Ids.Species["SPECIES_RALTS"];
    game.DexNav.SetSearchLevel(ctx, ralts, 20);
});
```

Search levels work whether or not DexNav is switched on. The registered species needs the `DN_VAR_SPECIES` binding.

Search levels are saved with the game, and so is the registered species: it's kept in the `DN_VAR_SPECIES` binding,
and the game saves every [binding](Feature-bindings). The same goes for the detector's flag and step count, and
`DN_FLAG_DEXNAV_GET`.

## The detector

With the detector on, [`SetDetectorEnabled`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNavSearch.md#gamedexnavsetdetectorenabledguestcontext-bool),
the game counts the player's steps and can find a hidden Pokémon by itself.
[`SearchSnapshot`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNavSearch.md#gamedexnavsearchsnapshotguestcontext) reads the search under way, from
either mode.
