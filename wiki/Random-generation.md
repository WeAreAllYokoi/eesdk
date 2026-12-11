Emerald Expansion can pick a random species or item by rules: from the Hoenn Pokédex only, with no legendaries, from a
list of your own. Scripts do it with `getrandomspecies` and `getrandomitem`. A mod defines rulesets of its own and draws
from them in C# or in scripts, through [`game.RandomGeneration`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#gamerandomgeneration).

## Define a ruleset

While your mod loads, define what a draw picks from and what it leaves out:

```csharp
var starters = game.RandomGeneration.DefineSpecies("starters", new SpeciesRuleset
{
    Pool = [new((uint)game.Ids.Species["SPECIES_TREECKO"]), new((uint)game.Ids.Species["SPECIES_TORCHIC"]),
            new((uint)game.Ids.Species["SPECIES_MUDKIP"])],
});

var noLegends = game.RandomGeneration.DefineSpecies("no-legends", new SpeciesRuleset
{
    HoennDex = true,
    BanRestrictedLegendary = true,
    BanMythical = true,
});
```

A [`SpeciesRuleset`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#speciesruleset) draws from a pool of your own, with a weight for each
entry, or from the whole Pokédex or the Hoenn one, minus what you ban: species by ID, and legendaries, mythicals,
Ultra Beasts or Paradox Pokémon as groups. It can also pick forms at random. An
[`ItemRuleset`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#itemruleset) does the same for items, with
[`DefineItems`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#gamerandomgenerationdefineitemsstring-itemruleset).

## Draw from it

On the game thread, from a hook or field-boundary work:

```csharp
var result = game.RandomGeneration.GenerateSpecies(ctx, starters);
```

[`GenerateSpecies`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#gamerandomgenerationgeneratespeciesguestcontext-randomruleset-uint-uint)
and [`GenerateItem`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#gamerandomgenerationgenerateitemguestcontext-randomruleset-uint-uint)
call the game's own generator, which draws with the game's random numbers, so the same mods and the same seed give the
same draw everywhere. See [random numbers](Random-numbers).

## Draw from a script

Once mods have loaded, each ruleset has an option ID, after the game's own,
[`OptionId`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/RandomGeneration.md#randomrulesetoptionid). Pass it to `getrandomspecies` or `getrandomitem`.
The IDs come from the sorted keys of every mod's rulesets, so they're the same in every session with the same mods, but
they change when a mod with rulesets is added or removed. Read the ID each session; don't store it in the save.

Rulesets and their option IDs stay through a soft reset, because mods don't load again after a reset.
