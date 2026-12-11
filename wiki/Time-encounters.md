Emerald Expansion keeps a wild encounter table for each map, each time of day and each kind of encounter: grass, water,
rock smashing and fishing. So Route 101 can hold different Pokémon at night. A mod changes those tables, and reads what
the game would pick now, through [`game.TimeEncounters`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#gametimeencounters).

## Switch time-of-day encounters on

With `OW_TIME_OF_DAY_ENCOUNTERS` off, as it is in build 46, the game always uses the morning tables. Turn it on to use
the clock's time of day:

```csharp
game.Config.ConfigureNamed("OW_TIME_OF_DAY_ENCOUNTERS", "TRUE");
```

When a map has no table for the time and kind, the game falls back to another time's, unless
`OW_TIME_OF_DAY_DISABLE_FALLBACK` is on. The Battle Pike and Battle Pyramid always use the fallback time. See
[clock](Clock) for the time itself.

## Change a map's table

While your mod loads, give a map a table for a time and kind of encounter:

```csharp
var slots = Enumerable.Repeat(new EncounterSlot("SPECIES_HOOTHOOT", 3, 5), game.TimeEncounters.SlotCount(WildArea.Land));
game.TimeEncounters.Define("MAP_ROUTE101", EncounterPeriod.Night, WildArea.Land,
    new EncounterTableDefinition(20, [.. slots]));
```

An [`EncounterTableDefinition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#encountertabledefinition) is the encounter rate and one
slot per place in the table, each a species and a level range.
[`SlotCount`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#gametimeencountersslotcountwildarea) says how many places that kind of
table has. Pass `null` instead of a table to remove the map's table for that time and kind.

The SDK writes every mod's tables into a new copy of the game's encounter tables when content is composed. When two mods
change the same table, the mod higher in the [load order](Load-order) wins, and the clash is listed in
[`Conflicts`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#gametimeencountersconflicts).

A map with more than one encounter header, such as Altering Cave, gets your table in every header, so it applies
whichever of its encounter sets the game picks.

## Read what the game would pick

From a game callback:

- [`Current`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#gametimeencounterscurrentguestcontext-wildarea) is the table the game uses
  on the current map now.
- [`Effective`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#gametimeencounterseffectiveguestcontext-mapid-wildarea) is the same for any
  map.
- [`Generate`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TimeEncounters.md#gametimeencountersgenerateguestcontext-wildarea-encounterrod) draws an
  encounter as the game would, without starting a battle.

To read the build's own encounter data, see [game data](Game-data).
