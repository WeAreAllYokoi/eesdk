# NightMusic.cs

Source: `src/EmeraldExpansion.Sdk/NightMusic.cs`. Namespace: `EmeraldExpansion.Sdk`.

Night songs for maps, set from C#.

## `NightMusic`

```csharp
public sealed class NightMusic
```

Map music at night. The game already plays a map header's `nightMusic` at night: its `GetLocationMusic`, which both
`GetCurrLocationDefaultMusic` and `GetWarpDestinationMusic` ask, returns it while `GetTimeOfDay` is `TIME_NIGHT`. This
gives maps night songs from C#, without changing their headers.

**Example:**

```csharp
// While the mod loads: Route 101 plays the Petalburg Woods song at night
NightMusic.Use(game).Set(game.Ids.Maps["MAP_ROUTE101"], (int)game.Ids.Tables["songs"]["MUS_PETALBURG_WOODS"]);
```

### `NightMusic.Use(ExpansionGame, Func<GuestContext, bool>?)`

```csharp
public static NightMusic Use(ExpansionGame game, Func<GuestContext, bool>? isNight = null)
```

Starts choosing night songs, by wrapping `GetLocationMusic(warp)`. While `isNight` says it's night, a map given a song
with [`Set`](#nightmusicsetmapid-int) plays that song; otherwise the game decides as usual.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `isNight` | `Func<GuestContext, bool>?` | Says whether it's night, or `null` for the game's own `GetTimeOfDay` being `TIME_NIGHT`. |

**Returns:** the night songs, with none set yet.

**Default:** `isNight` is `null`.

**When it fires:** `isNight` runs on the game thread, each time the game looks up the music of a map that has a
night song set.

**Warnings.** Throws `ArgumentNullException` if `game` is null. Each call adds another wrap with its own songs. A night
song set here wins over the game's special cases, such as the music during the legendaries' weather or in the
infiltrated Space Center. If `isNight` throws, the game stops and names your mod, as for any hook.

### `NightMusic.Set(MapId, int)`

```csharp
public NightMusic Set(MapId map, int song)
```

Sets the song a map plays at night. You can call it at any time, from any thread; the next music lookup uses it.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. See [`MapId`](Ids/GameIds.md#mapid). |
| `song` | `int` | The song, a `MUS_*` ID, or 0 (`MUS_NONE`) to go back to the map's own music. |

**Returns:** this object, for chaining.

**Warnings.** Throws `ArgumentOutOfRangeException` for a song below 0 or above 65535.
