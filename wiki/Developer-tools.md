Emerald Expansion has developer screens: the field debug menu, the battle debug menu, the Pokémon sprite visualizer, and
quickstart, which begins a new game straight from the title screen with a party already set up. Build 46 switches
none of them on. A mod switches them on for a development session, through
[`game.DeveloperTools`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DeveloperTools.md#gamedevelopertools), and can run their actions from C#.

These are for making and testing mods. Don't switch them on in a mod for players.

## Switch the screens on

Begin a session while your mod loads, naming the screens:

```csharp
var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu | DeveloperTool.Quickstart, new QuickstartDefinition
{
    PlayerName = "DEV",
    Map = game.Ids.Maps["MAP_OLDALE_TOWN"],
    X = 10,
    Y = 10,
    Party = [new PokemonCreation { Species = (uint)game.Ids.Species["SPECIES_MUDKIP"], Level = 5 }],
});
```

| Screen | Opens with |
|---|---|
| `FieldMenu` | R+START in the field |
| `BattleMenu` | SELECT while choosing an action in battle |
| `SpriteVisualizer` | SELECT in the summary screen |
| `Quickstart` | SELECT on the title screen |

There's one session at a time, for every mod. Begin it early: the title screen reads it.

## Begin straight from the title screen

With `Quickstart` on, SELECT on the title screen starts a new game set up by your
[`QuickstartDefinition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DeveloperTools.md#quickstartdefinition): the player's name and gender, where they
start and their party. It's applied only to a quickstart game, after the game's own new-game setup, so it never
changes an existing save or an ordinary new game. Without a definition, quickstart sets up the game its own way.

## Run the screens' actions from C#

The session's [`Field`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DeveloperTools.md#developerfield) runs what the field debug menu runs, through the
game's own operations: warp, read and set flags and vars, give items, Pokémon and eggs, inspect a trainer, set the time
of day or the weekday, and run the day's events again.

```csharp
game.RunAtFieldBoundary(ctx => session.Field.GiveItem(ctx, game.Ids.Items["ITEM_RARE_CANDY"], 10));
```

The session's [`Battle`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DeveloperTools.md#battledebug) opens the battle debug menu, and while it's open,
changes a battler's values or ends the battle with a result you choose. When the menu closes, the changes are copied
back to the party, as the menu does after its own edits. Link and recorded battles are refused.

Each screen also needs its compile-time option, such as `DEBUG_OVERWORLD_MENU`, `DEBUG_BATTLE_MENU` or
`DEBUG_POKEMON_SPRITE_VISUALIZER`. All are on in build 46, which isn't built in release mode.

The [`Visualizer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DeveloperTools.md#spritevisualizer) opens the sprite visualizer on a species, to check
its pictures and animations.

## End the session

[`End`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DeveloperTools.md#developersessionend) switches everything off again.
