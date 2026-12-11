Emerald Expansion's fishing chain rewards fishing up Pokémon one after another: each catch in a row makes the next
fished Pokémon more likely to be shiny. A mod switches it on, and reads and follows the streak, through
[`FishingChain`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/FishingChain.md#fishingchain).

## Switch the chain on

The chain is off in build 46. Turn it on while your mod loads:

```csharp
game.Config.ConfigureNamed("I_FISHING_CHAIN", "TRUE");
```

Then each fishing encounter adds one to the streak, up to 255. A fished Pokémon gets two extra shiny rolls for each
point of the streak, up to 20 points, so 40 at most.

The streak goes back to 0 when nothing bites, when the Pokémon gets away, when a battle with a shiny fished Pokémon
ends, and when the player enters another map. It isn't saved.

## Follow the streak

Read it at any moment with [`Streak`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/FishingChain.md#fishingchainstreakexpansiongame), or be told each time
it goes up with [`OnAdvanced`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/FishingChain.md#fishingchainonadvancedexpansiongame-actionguestcontext-int):

```csharp
FishingChain.OnAdvanced(game, (ctx, streak) =>
{
    if (streak == 10)
        mod.Log.Info("Ten in a row!");
});
```

`OnAdvanced` runs as each fishing encounter is made, even with the chain off or the streak already at 255, so check the
value it's given. It isn't told when the streak goes back to 0: read `Streak` when you need to know.

What bites on each rod comes from the map's wild encounters; see [game data](Game-data) to read them and
[time encounters](Time-encounters) for ones that depend on the time.
