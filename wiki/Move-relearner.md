The move relearner teaches a Pokémon moves it could have learned: level-up moves it skipped or forgot, and, with the
right options, egg, TM and tutor moves. A mod can change which moves each of its lists offers, and read those lists,
through [`game.MoveRelearner`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#gamemoverelearner).

## Choose which lists it offers

The relearner has four [lists](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#relearnerlist): level-up, egg, TM and tutor moves. Which
are offered is set by the game's options, such as `P_TM_MOVES_RELEARNER` through
[configuration](Configuration), and by two flags: bind `P_FLAG_EGG_MOVES` and `P_FLAG_TUTOR_MOVES`
and set them to offer egg and tutor moves ([feature bindings](Feature-bindings)).
[`IsActive`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#gamemoverelearnerisactiveguestcontext-relearnerlist) says whether a list is
offered now.

## Add or remove moves

A rule changes a list's moves for every Pokémon it's built for. Implement
[`IRelearnerEligibility`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#irelearnereligibility) and add it to a list while your mod
loads:

```csharp
uint protect = (uint)game.Ids.Moves["MOVE_PROTECT"];
game.MoveRelearner.AddEligibility(RelearnerList.LevelUp, new AlwaysOffer(protect));

sealed class AlwaysOffer(uint move) : IRelearnerEligibility
{
    public void Adjust(RelearnerQuery query, IList<uint> moves) => moves.Add(move);
}
```

Your rule gets the Pokémon, its species and level, and the moves the game found, and changes the list: add moves,
remove them, reorder them. The SDK then drops empty entries, repeats and moves the Pokémon already knows.

The game builds every relearner list through the same function: the relearner's menu, the summary screen's "has moves
to relearn" prompt and the party menu's. So a rule changes all three at once. The list has a fixed size,
`MAX_RELEARNER_MOVES`; moves past it aren't shown.

## Read a Pokémon's list

[`Moves`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#gamemoverelearnermovesguestcontext-pokemonlocation-relearnerlist-bool) gives the
moves a list offers one Pokémon now, rules included, from a game callback:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var moves = game.MoveRelearner.Moves(ctx, PokemonLocation.Party(0), RelearnerList.LevelUp);
    mod.Log.Info($"The lead can relearn {moves.Count} moves.");
});
```

Name the Pokémon with [`PokemonLocation.Party`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#pokemonlocationpartyint) or
[`PokemonLocation.Stored`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MoveRelearner.md#pokemonlocationstoredint-int). A `default` location is party
slot 0.
