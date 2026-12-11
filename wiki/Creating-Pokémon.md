A mod makes Pokémon with the game's own creation code, so they come out exactly as the game's gifts and wild Pokémon
do: personality, IVs, gender, nature, shininess and checksum all worked out by the game. It can give them to the player
or keep them to place somewhere itself. All of this is [`game.PokemonFactory`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactory).

## Give the player a Pokémon

From field-boundary work, describe it and give it:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    uint mudkip = (uint)game.Ids.Species["SPECIES_MUDKIP"];
    var result = game.PokemonFactory.Give(ctx, new PokemonCreation { Species = mudkip, Level = 5 });
    mod.Log.Info(result.Given ? $"Gave it to the {result.Destination}." : $"Not given: {result.Destination}");
});
```

[`Give`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactorygiveguestcontext-pokemoncreation-bool) gives it as the `givemon`
script command does: into the first empty party slot, or the PC when the party is full, and the Pokédex marks it seen
and caught. Pass `allowStorage: false` to give it only if there's room in the party. Give Pokémon in the field or from a
script, not during a battle.

## Describe the Pokémon

A [`PokemonCreation`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#pokemoncreation) needs only a species and a level. Anything else you
leave out, the game decides as it would for a gift:

- held item, Poké Ball, gender, nature, shininess and ability slot;
- IVs and EVs, and the moves, which default to its level-up moves;
- the Gigantamax factor, Tera type and Dynamax level;
- the original trainer, which defaults to the player
  ([`OriginalTrainer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#originaltrainer)), and where it came from, which decides whether
  Synchronize and Cute Charm apply ([`PokemonOrigin`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#pokemonorigin));
- a trade origin, for a Pokémon that should look as if it came from someone else in a trade.

Each value is checked against the build, so an impossible one, such as a level above the cap, throws.

## Eggs

[`GiveEgg`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactorygiveeggguestcontext-uint-bool-bool) gives the player an egg
of a species, made by the daycare's own egg code, and
[`CreateEgg`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactorycreateeggguestcontext-uint-bool) makes one without giving
it.

## Make one without giving it

[`Create`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactorycreateguestcontext-pokemoncreation) makes a Pokémon and hands
it back as a decoded record, a [`CreatedPokemon`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#createdpokemon), for your mod to place
itself, such as into a PC box through [storage](Storage). `CreateBase` and `CreateBoxBase` make one from just a
species, level and personality, as the game's lowest-level creation does.

The record is a copy. Making it changes nothing in the game.

Put [`CreateRequirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactorycreaterequirements), and
[`GiveRequirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PokemonFactory.md#gamepokemonfactorygiverequirements) if you give Pokémon, in your
manifest's `requires`.
