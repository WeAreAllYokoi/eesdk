The SDK reads the game's own data tables for you: species, moves, items, abilities, natures, types, trainers and wild
encounters. It reads them where the game keeps them, as the game has them now, by the build's names. To change the
data, declare [content](Content) instead; these tables are for reading.

Require `sdk.data` in your manifest to use them.

## Read a table

Each table is on `game`. Most are indexed by ID or by the build's name; wild encounters are found by map, and move
effects by ID only:

```csharp
var pikachu = game.Species["SPECIES_PIKACHU"];
var tackle = game.Moves["MOVE_TACKLE"];
mod.Log.Info($"{pikachu.Name}: {pikachu.BaseHP} HP; {tackle.Name} has {tackle.Power} power.");
```

| Table | Entries |
|---|---|
| [`game.Species`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamespecies) | [Species](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/Species.md), with their learnsets and evolutions |
| [`game.Moves`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamemoves) | [Moves](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/Moves.md) |
| [`game.Items`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongameitems), [`game.Abilities`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongameabilities), [`game.Natures`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamenatures) | [Items, abilities and natures](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/Items.md) |
| [`game.Types`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongametypes) | [Types](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/TypeChart.md) |
| [`game.Trainers`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongametrainers) | [Hoenn trainers](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/Trainers.md) and their parties |
| [`game.WildEncounters`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamewildencounters) | [Wild Pokémon](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/WildEncounters.md) by map, area and time of day |
| [`game.BattleMoveEffects`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamebattlemoveeffects) | [Battle move effects](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/Moves.md#battlemoveeffectinfo) |

Reading a value reads the game's memory at that moment and costs the game nothing. An entry holds no copy, so read the
value again when you need it, rather than keeping it.

The type chart is read with
[`game.TypeEffectiveness`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongametypeeffectivenessstring-string):

```csharp
double fireOnGrass = game.TypeEffectiveness("TYPE_FIRE", "TYPE_GRASS");   // 2
```

## Names and IDs

[`game.Ids`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Ids/GameIds.md#gameids) has the build's names for its numbers: `SPECIES_`, `MOVE_`, `ITEM_`,
`FLAG_`, `MAP_` and the rest. Use names in your code, not numbers. If a later build renumbers something, the name still
finds it.

```csharp
int pikachu = game.Ids.Species["SPECIES_PIKACHU"];
string? name = game.Ids.Moves.NameOf(33);
```

## Content that mods add

Added rows have no build names, and a table counts only the build's own rows. Once the game has started:

- Find an added row's ID with [`game.ContentId`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Content.md#expansiongamecontentidstring-contentref).
- Read past the build's own rows with [`WithComposedContent`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/Tables.md#datatabletwithcomposedcontent):

```csharp
uint id = game.ContentId(ExpansionContent.Species, ContentRef.Added(pixelpup));
var row = game.Species.WithComposedContent()[(int)id];
```

## Any struct the game has

Every table entry has a `View`, the whole C struct in game memory, with a member for each of the struct's fields:
[`SpeciesInfoView`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Data/SpeciesInfoView.md#speciesinfoview) for a species, for one. The same views exist
for the game's other structs, such as the save blocks, and read any address you give them. The offsets come from the
running build, so they're right on this build without being written into your mod.

For the player's party, bag, flags and the other state the game keeps while it runs, see
[world state](World-state) and [flags and vars](Flags-and-vars).
