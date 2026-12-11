# Weather.cs

Source: `src/EmeraldExpansion.Sdk/Weather.cs`. Namespace: `EmeraldExpansion.Sdk`.

Overworld weather from C#: what the weather is, changing it, weathers of your own that cycle or draw from a pool, and
the weather a map asks for. Get it from [`ExpansionGame.Weather`](#expansiongameweather).

### `ExpansionGame.Weather`

```csharp
public GameWeather Weather { get; }
```

Overworld weather. See [`GameWeather`](#gameweather).

Read-only.

**Warnings.** Getting it checks [`GameWeather.Requirements`](#gameweatherrequirements), until a check passes, and
throws `InvalidOperationException` naming whatever the build lacks. It throws `NotSupportedException` if the build
numbers its live weathers differently from [`FieldWeather`](#fieldweather).

## `FieldWeather`

```csharp
public enum FieldWeather : uint
```

The live weathers, the ones a map can show: the build's `WEATHER_NONE` to `WEATHER_UNDERWATER_BUBBLES`.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | No weather (`WEATHER_NONE`). It's also what shows when the saved weather is `WEATHER_FOG`, which has no live form of its own; the save keeps `WEATHER_FOG`. |
| `SunnyClouds` | 1 | Sunshine with clouds (`WEATHER_SUNNY_CLOUDS`). |
| `Sunny` | 2 | Clear sunshine (`WEATHER_SUNNY`). |
| `Rain` | 3 | Rain (`WEATHER_RAIN`). |
| `Snow` | 4 | Snow (`WEATHER_SNOW`). The game's own list marks it unused. |
| `RainThunderstorm` | 5 | Rain with thunder (`WEATHER_RAIN_THUNDERSTORM`). |
| `FogHorizontal` | 6 | Horizontal fog (`WEATHER_FOG_HORIZONTAL`). |
| `VolcanicAsh` | 7 | Falling volcanic ash (`WEATHER_VOLCANIC_ASH`). |
| `Sandstorm` | 8 | A sandstorm (`WEATHER_SANDSTORM`). |
| `FogDiagonal` | 9 | Diagonal fog (`WEATHER_FOG_DIAGONAL`). The game's own list marks it unused. |
| `Underwater` | 10 | `WEATHER_UNDERWATER`. It runs the same effect as `FogHorizontal`, though only Fog Horizontal gets the game's special palette handling. The game's own list marks it unused. |
| `Shade` | 11 | Overcast shade (`WEATHER_SHADE`). |
| `Drought` | 12 | Drought-strength sunlight (`WEATHER_DROUGHT`). |
| `Downpour` | 13 | Heavy rain (`WEATHER_DOWNPOUR`). It has its own setup, then runs on the thunderstorm's effect. |
| `UnderwaterBubbles` | 14 | Underwater bubbles (`WEATHER_UNDERWATER_BUBBLES`), the last live weather. |

## `GameWeather`

```csharp
public sealed class GameWeather
```

Overworld weather for mods.

The game keeps a saved weather and a live one. A map's header, or a script's `setweather`, gives a weather ID. The
game resolves it to a live weather and saves that, and then shows it. Some IDs aren't live weathers, but resolve to
one:

- the game's own: `WEATHER_ABNORMAL`, the Groudon and Kyogre alternation, which the save keeps as it is; the Route 119
  and Route 123 cycles; and `WEATHER_DYNAMIC`, a draw from a pool;
- a mod's [aliases](#weatheralias), made with [`DefineCycle`](#gameweatherdefinecyclestring-ireadonlylistfieldweather-weathercycleclock)
  and [`DefinePool`](#gameweatherdefinepoolstring-ireadonlylistweightedweather).

So an alias resolves when the map loads or the script runs, and the save keeps what it resolved to.

Make definitions while mods load. The game resolves them itself.

The methods that take a context need the current context on the game thread: a hook, an event, or field boundary
work. They throw `ArgumentNullException` if `context` is null, and the ones that call the game throw
`InvalidOperationException` off the game thread or with a context that isn't the current one.

A soft reset cancels open requests and keeps every definition, including the
[dynamic pools](#gameweathersetdynamicpooluint-ireadonlylistweightedweather) the game has used, because mods don't
load again after a reset.

**Example:**

```csharp
// While the mod loads: Route 104 rains on even days and is sunny on odd ones
var showers = game.Weather.DefineCycle("showers", [FieldWeather.Rain, FieldWeather.Sunny]);
game.Weather.AssignMap(game.Ids.Maps["MAP_ROUTE104"].Value, showers);
```

### `GameWeather.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What weather needs from the build: `ADMG_GetMapWeather`, `ADMG_GetRegisteredDynamicWeatherPool`,
`ADMG_TranslateRegisteredWeather`, `ADMG_TranslateWeather`, `ADMG_RequestFieldWeather`, `ADMG_IsFieldWeatherRunning`
and `IsWeatherChangeComplete`; the symbols `gWeatherPtr` and `gSaveBlock1Ptr`; the fields `Weather.currWeather`,
`Weather.nextWeather`, `Weather.weatherChangeComplete`, `SaveBlock1.weather`, `SaveBlock1.weatherCycleStage`,
`SaveBlock1.dailySeed` and `SaveBlock1.location`; and the weather constants the SDK names. They're checked when you get
[`ExpansionGame.Weather`](#expansiongameweather).

Read-only.

### `GameWeather.Query(GuestContext)`

```csharp
public WeatherState Query(GuestContext context)
```

The weather now, read from memory. It doesn't call the game.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the weather. See [`WeatherState`](#weatherstate).

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `ArgumentException` if the build has no
`gWeatherPtr`.

### `GameWeather.Translate(GuestContext, uint)`

```csharp
public uint Translate(GuestContext context, uint savedWeather)
```

The live weather a weather ID resolves to now, as the game would resolve it. It saves nothing. A `WEATHER_DYNAMIC` or
pool draw is the one the game would make today on the current map.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `savedWeather` | `uint` | The weather ID. |

**Returns:** the live weather; `WEATHER_ABNORMAL` and `WEATHER_FOG` come back as themselves, and an ID the game doesn't
know as `WEATHER_NONE`.

### `GameWeather.Request(uint, bool)`

```csharp
public WeatherRequest Request(uint weather, bool persist = true)
```

Changes the weather at the next idle field boundary. The field weather moves to it as the game's own changes do.

- A saved change works like `setweather` with `doweather`: the save keeps the resolved weather.
- An unsaved change only changes what's on screen, until the next map load.

You can ask for a live weather, one of the game's own IDs that resolve (Abnormal, the Route 119 and 123 cycles,
Dynamic), or a mod alias's [`Id`](#weatheraliasid). `WEATHER_FOG` has no live weather, and the game refuses it.

Your mod has one open request: a new one supersedes the one before. A request completes when the live weather reaches
its target, and the player going to another map cancels it.

| Parameter | Type | Meaning |
|---|---|---|
| `weather` | `uint` | The weather ID, as given; the SDK doesn't check it. |
| `persist` | `bool` | `true` to save the change, `false` to change only what's on screen. |

**Returns:** the request, `Queued`. See [`WeatherRequest`](#weatherrequest).

**Default:** `persist` is `true`.

You can make a request from any thread.

### `GameWeather.Request(FieldWeather, bool)`

```csharp
public WeatherRequest Request(FieldWeather weather, bool persist = true)
```

The same as [`Request(uint, bool)`](#gameweatherrequestuint-bool), for a live weather.

| Parameter | Type | Meaning |
|---|---|---|
| `weather` | `FieldWeather` | The weather to show. |
| `persist` | `bool` | `true` to save the change, `false` to change only what's on screen. |

**Returns:** the request, `Queued`.

**Default:** `persist` is `true`.

### `GameWeather.DefineCycle(string, IReadOnlyList<FieldWeather>, WeatherCycleClock)`

```csharp
public WeatherAlias DefineCycle(string name, IReadOnlyList<FieldWeather> sequence, WeatherCycleClock clock = Day)
```

Defines a weather alias of your mod that follows a list of live weathers, keyed `your-mod-id:name`. Which entry the
alias resolves to depends on the clock. See [`WeatherCycleClock`](#weathercycleclock).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The alias's name. |
| `sequence` | `IReadOnlyList<FieldWeather>` | The weathers, in order. |
| `clock` | `WeatherCycleClock` | Which day it follows. |

**Returns:** the alias. See [`WeatherAlias`](#weatheralias).

**Default:** `clock` is `Day`.

**Warnings.**

- Throws `ArgumentNullException` if `sequence` is null, and `ArgumentException` for fewer than 1 or more than 255
  entries, a `Stage` cycle without exactly `ADMG_WEATHER_CYCLE_LENGTH` (4) entries, or a `name` that's null, empty or
  white space.
- Throws `ArgumentOutOfRangeException` for a weather that isn't live.
- Throws `InvalidOperationException` once mods have finished loading, if your mod already has an alias with this name,
  or if no alias IDs are left: the save keeps weather in a byte, so every mod's aliases together get the IDs from
  `WEATHER_COUNT + 1` to 255.

### `GameWeather.DefinePool(string, IReadOnlyList<WeightedWeather>)`

```csharp
public WeatherAlias DefinePool(string name, IReadOnlyList<WeightedWeather> pool)
```

Defines a weather alias of your mod that draws from a weighted pool, keyed `your-mod-id:name`. It uses the draw
`WEATHER_DYNAMIC` uses, so the result stays the same for a map until the save's daily seed changes.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The alias's name. |
| `pool` | `IReadOnlyList<WeightedWeather>` | The weathers and their weights. See [`WeightedWeather`](#weightedweather). |

**Returns:** the alias.

**Warnings.**

- Throws `ArgumentNullException` if `pool` is null.
- Throws `ArgumentOutOfRangeException` for a weather that isn't live or a weight under 1, and `ArgumentException` if
  the weights add up to 0 or over 255 entries.
- The same as [`DefineCycle`](#gameweatherdefinecyclestring-ireadonlylistfieldweather-weathercycleclock) for the name
  and IDs.

### `GameWeather.SetDynamicPool(uint, IReadOnlyList<WeightedWeather>)`

```csharp
public void SetDynamicPool(uint mapSection, IReadOnlyList<WeightedWeather> pool)
```

The pool `WEATHER_DYNAMIC` draws from on the maps of a region map section, in place of the game's default seven
weathers. The pool is placed in memory the first time the game asks for it. When more than one mod sets a pool for the
same section, the mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins.

| Parameter | Type | Meaning |
|---|---|---|
| `mapSection` | `uint` | The region map section. |
| `pool` | `IReadOnlyList<WeightedWeather>` | The weathers and their weights. |

**Warnings.** Throws `InvalidOperationException` once mods have finished loading. The same as
[`DefinePool`](#gameweatherdefinepoolstring-ireadonlylistweightedweather) for the pool.

### `GameWeather.AssignMap(uint, uint)`

```csharp
public void AssignMap(uint mapId, uint savedWeather)
```

The weather ID a map asks for when it loads, in place of its header's. The game then resolves it as any saved weather.
When more than one mod assigns the same map, by ID or by alias, the mod higher in the
[load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins.

| Parameter | Type | Meaning |
|---|---|---|
| `mapId` | `uint` | The map's full ID, the value the save keeps in `location.mapId`. |
| `savedWeather` | `uint` | A live weather, `WEATHER_ABNORMAL`, a route cycle or `WEATHER_DYNAMIC`. |

**Warnings.** Throws `InvalidOperationException` once mods have finished loading, and `ArgumentOutOfRangeException`
for any other ID, `WEATHER_FOG` included. For a mod alias, use
[`AssignMap(uint, WeatherAlias)`](#gameweatherassignmapuint-weatheralias): its ID isn't known while mods load.

### `GameWeather.AssignMap(uint, WeatherAlias)`

```csharp
public void AssignMap(uint mapId, WeatherAlias alias)
```

Makes a map ask for a mod alias when it loads, in place of its header's weather. The game then resolves the alias as
any saved weather.

| Parameter | Type | Meaning |
|---|---|---|
| `mapId` | `uint` | The map's full ID, the value the save keeps in `location.mapId`. |
| `alias` | `WeatherAlias` | The alias. |

**Warnings.** Throws `ArgumentNullException` if `alias` is null, and `InvalidOperationException` once mods have
finished loading.

## `WeatherAlias`

```csharp
public sealed class WeatherAlias
```

A weather ID of a mod's that resolves to a live weather: a cycle or a pool. It works wherever the game takes a weather
ID: `setweather`, a map's assignment, or [`Request`](#gameweatherrequestuint-bool).

### `WeatherAlias.Key`

```csharp
public string Key { get; }
```

The alias's key, `mod-id:name`. Every loaded mod's aliases are numbered together, in the ordinal order of their keys.

Read-only.

### `WeatherAlias.Id`

```csharp
public uint Id { get; }
```

The alias's weather ID, above `WEATHER_COUNT`, given out as the game starts.

Read-only.

**Warnings.** Throws `InvalidOperationException` before the game has started.

## `WeatherCycleClock`

```csharp
public enum WeatherCycleClock
```

Which day a cycle follows.

| Value | Number | Meaning |
|---|---|---|
| `Day` | 0 | The game's day count, `VAR_DAYS`: one entry a day, starting over after the last. A cycle of this kind has 1 to 255 entries. |
| `Stage` | 1 | The save's four-step stage, `weatherCycleStage`, which the Route 119 and Route 123 cycles use. A cycle of this kind has exactly four entries, `ADMG_WEATHER_CYCLE_LENGTH`. |

## `WeatherRequest`

```csharp
public sealed class WeatherRequest
```

A weather change a mod asked for, as [`GameWeather.Request`](#gameweatherrequestuint-bool) returns it. It starts at the
next idle field boundary, and the SDK follows it at the ones after.

### `WeatherRequest.Weather`

```csharp
public uint Weather { get; }
```

The weather ID asked for, as given.

Read-only.

### `WeatherRequest.Persist`

```csharp
public bool Persist { get; }
```

Whether the change is saved. An unsaved change can only alter what's on screen, so a weather that has nothing to show by
itself, such as `WEATHER_ABNORMAL`, has to be saved.

Read-only.

### `WeatherRequest.Target`

```csharp
public uint Target { get; }
```

The live weather the change goes to, once it has started; 0 before.

Read-only.

### `WeatherRequest.Rejection`

```csharp
public string? Rejection { get; }
```

For a `Refused` request, why; otherwise `null`.

| Value | Meaning |
|---|---|
| `ADMG_WEATHER_REQUEST_INVALID` | The weather can't be asked for: `WEATHER_FOG`, an ID the game doesn't know, an alias nobody defined, or an unsaved request for a weather that has nothing to show by itself. |
| `ADMG_WEATHER_REQUEST_FIELD_NOT_IDLE` | The game has no save blocks yet, the overworld isn't the running screen, or the field weather isn't running. |
| `result N` | Any other value the game returned. |

Read-only.

### `WeatherRequest.State`

```csharp
public WeatherRequestState State { get; }
```

Where the request is. See [`WeatherRequestState`](#weatherrequeststate-1). You can read it from any thread.

Read-only.

### `WeatherRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting.

**Returns:** `true` if it was `Queued` and is now `Cancelled`.

## `WeatherRequestState`

```csharp
public enum WeatherRequestState
```

Where a [`WeatherRequest`](#weatherrequest) is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary. Only a queued request can be cancelled. |
| `Transitioning` | 1 | The game accepted the change, and the weather is moving towards [`Target`](#weatherrequesttarget). |
| `Completed` | 2 | The weather on screen reached the target, and the game says the change is finished. |
| `Refused` | 3 | The game wouldn't start the change. See [`Rejection`](#weatherrequestrejection). |
| `Superseded` | 4 | Your mod asked for another change before this one finished, or the game started heading for a different weather. |
| `Cancelled` | 5 | Withdrawn while waiting, the player went to another map during the change, or the game reset. |

## `WeatherState`

```csharp
public readonly record struct WeatherState
```

The weather now, as [`GameWeather.Query`](#gameweatherqueryguestcontext) returns it.

### `WeatherState(uint, uint, uint, bool, uint, uint)`

```csharp
public WeatherState(uint Saved, uint Current, uint Next, bool ChangeComplete, uint CycleStage, uint DailySeed)
```

Describes the weather. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Saved` | `uint` | The saved weather. |
| `Current` | `uint` | The live weather showing. |
| `Next` | `uint` | The live weather it's changing to. |
| `ChangeComplete` | `bool` | Whether the change is finished. |
| `CycleStage` | `uint` | The route cycles' stage. |
| `DailySeed` | `uint` | The save's daily seed. |

### `WeatherState.Saved`

```csharp
public uint Saved { get; init; }
```

The saved weather, `SaveBlock1.weather`: what the map or a script asked for, already resolved.

Set when the object is created (`init`), read-only after that.

### `WeatherState.Current`

```csharp
public uint Current { get; init; }
```

The live weather showing, `currWeather`.

Set when the object is created (`init`), read-only after that.

### `WeatherState.Next`

```csharp
public uint Next { get; init; }
```

The live weather it's changing to, `nextWeather`. It's the same as [`Current`](#weatherstatecurrent) once a change has
finished.

Set when the object is created (`init`), read-only after that.

### `WeatherState.ChangeComplete`

```csharp
public bool ChangeComplete { get; init; }
```

Whether the game says the change is finished, `weatherChangeComplete`.

Set when the object is created (`init`), read-only after that.

### `WeatherState.CycleStage`

```csharp
public uint CycleStage { get; init; }
```

The Route 119 and Route 123 cycles' stage, 0 to 3, `SaveBlock1.weatherCycleStage`.

Set when the object is created (`init`), read-only after that.

### `WeatherState.DailySeed`

```csharp
public uint DailySeed { get; init; }
```

The save's daily seed, which `WEATHER_DYNAMIC` and pool aliases draw with.

Set when the object is created (`init`), read-only after that.

## `WeightedWeather`

```csharp
public readonly record struct WeightedWeather
```

A live weather and its weight in a pool.

### `WeightedWeather(FieldWeather, int)`

```csharp
public WeightedWeather(FieldWeather Weather, int Weight = 1)
```

Describes a weighted weather.

| Parameter | Type | Meaning |
|---|---|---|
| `Weather` | `FieldWeather` | The weather. |
| `Weight` | `int` | Its weight. |

**Default:** `Weight` is 1.

### `WeightedWeather.Weather`

```csharp
public FieldWeather Weather { get; init; }
```

The weather, which must be live.

Set when the object is created (`init`), read-only after that.

### `WeightedWeather.Weight`

```csharp
public int Weight { get; init; }
```

How many times the weather goes in the pool, at least 1. Every entry in the pool is as likely as any other.

Set when the object is created (`init`), read-only after that.
