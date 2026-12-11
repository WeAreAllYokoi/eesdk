Overworld weather is what the player sees on a map: rain, sun, snow, fog, sandstorm. A map's header gives its weather,
and scripts change it with `setweather`. A mod can read and change the weather, give maps weather of its own, and make
weathers that change by the day or draw from a pool, through [`game.Weather`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweather).

## Change the weather now

```csharp
var request = game.Weather.Request(FieldWeather.Rain, persist: true);
```

[`Request`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweatherrequestfieldweather-bool) changes the weather at the next idle moment, as
`setweather` and `doweather` do. With `persist: true` the save keeps it; with `false`, only what's on screen changes,
until the map loads again. [`Query`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweatherqueryguestcontext) reads the weather now, from a
game callback.

## Weathers that change

While your mod loads, define a weather that the game resolves each time a map loads or a script sets it:

- [`DefineCycle`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweatherdefinecyclestring-ireadonlylistfieldweather-weathercycleclock)
  steps through a list of weathers, one a day, as Route 119 and Route 123 do.
- [`DefinePool`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweatherdefinepoolstring-ireadonlylistweightedweather) draws from weathers
  with weights.

Each gives a [`WeatherAlias`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#weatheralias), a weather ID of its own. Give it to a map:

```csharp
var showers = game.Weather.DefineCycle("showers", [FieldWeather.Rain, FieldWeather.Sunny]);
game.Weather.AssignMap(game.Ids.Maps["MAP_ROUTE104"].Value, showers);
```

[`AssignMap`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweatherassignmapuint-weatheralias) changes the weather a map's header asks
for, to an alias or any weather ID. A script can use the alias's ID with `setweather` too. The save keeps what the alias
resolved to, not the alias.

[`SetDynamicPool`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Weather.md#gameweathersetdynamicpooluint-ireadonlylistweightedweather) changes what
the game's own `WEATHER_DYNAMIC` draws from on one region map section's maps.

When several mods assign a map or a pool, the mod higher in the [load order](Load-order) wins.

Define cycles, pools and assignments while your mod loads. Once mods have finished loading, defining one throws.

Battle weather is separate: to start a battle in rain, see [battle start](Battle-start).
