# Arrivals.cs

Source: `src/EmeraldExpansion.Sdk/World/Arrivals.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

Tells a mod, once per save, when the player arrives in a map section (a town, city, route or area) for the first
time, at a gameplay-safe frame when the mod can start a script. Get it from
[`ExpansionGame.Arrivals`](../ExpansionGame.World.md). Nothing is hooked or stored until a handler subscribes to
[`FirstArrival`](#gamearrivalsfirstarrival).

## `FirstArrivalContext`

```csharp
public sealed record FirstArrivalContext
```

What a [`GameArrivals.FirstArrival`](#gamearrivalsfirstarrival) handler gets, at the first idle overworld frame in the
map section with no arrival scene left to run.

### `FirstArrivalContext(GuestContext, int, string, MapId)`

```csharp
public FirstArrivalContext(GuestContext Context, int MapSection, string MapSectionName, MapId Map)
```

| Parameter | Type | Meaning |
|---|---|---|
| `Context` | `GuestContext` | The game-thread context of that frame boundary, valid while the handler runs. |
| `MapSection` | `int` | The map section id (`MAPSEC_`). |
| `MapSectionName` | `string` | The `MAPSEC_` constant's name if the layout has one, else the id as text. |
| `Map` | `MapId` | The map id the player is on. |

### `FirstArrivalContext.Context`

```csharp
public GuestContext Context { get; init; }
```

The game-thread context of the field-boundary frame, valid only while the handler runs. Pass it to
[`GameScripts.Run`](../Scripts/GameScripts.md) or other game calls.

Set when the object is created (`init`), read-only after that.

### `FirstArrivalContext.MapSection`

```csharp
public int MapSection { get; init; }
```

The map section id (`MAPSEC_`) the player arrived in.

Set when the object is created (`init`), read-only after that.

### `FirstArrivalContext.MapSectionName`

```csharp
public string MapSectionName { get; init; }
```

The `MAPSEC_` constant's name from the build's layout if one exists for [`MapSection`](#firstarrivalcontextmapsection),
otherwise the number as text.

Set when the object is created (`init`), read-only after that.

### `FirstArrivalContext.Map`

```csharp
public MapId Map { get; init; }
```

The map id the player is on when the arrival fires.

Set when the object is created (`init`), read-only after that.

## `GameArrivals`

```csharp
public sealed class GameArrivals
```

Tracks, once per save for your mod, the first time the player arrives in each map section. It listens to
[`GameEvents.MapEntered`](../Events/GameEvents.md) and [`GameEvents.ContinueGame`](../Events/GameEvents.md) and waits
with [`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md) until the field is idle and
`MapHeaderCheckScriptTable(MAP_SCRIPT_ON_FRAME_TABLE)` reports no arrival scene left to run, so it never preempts a
town's own intro scene.

The arrived set is stored as a bitset in your mod's [`SaveData`](../ExpansionGame.SaveData.md) under the key
`"first-arrivals"`, so it commits with the game's save and a reloaded save forgets arrivals that were never saved.

### `GameArrivals.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What first-arrival tracking needs from the build: the functions `MapHeaderCheckScriptTable`, `ScriptContext_IsEnabled`,
`ArePlayerFieldControlsLocked`, `RunOnTransitionMapScript`, `Overworld_SendKeysToLinkIsRunning` and
`CB2_ContinueSavedGame`; the symbols `gMapHeader`, `gSaveBlock1Ptr`, `gMain` and `CB2_Overworld`; and the fields
`MapHeader.regionMapSectionId`, `SaveBlock1.location`, `Main.callback2` and `Main.inBattle`.

Read-only.

### `GameArrivals.FirstArrival`

```csharp
public event Action<FirstArrivalContext>? FirstArrival
```

**When it fires:** once per save for each map section the player arrives in for the first time, at the first idle
overworld frame in that section whose map has no `MAP_SCRIPT_ON_FRAME_TABLE` scene left to run. A mod that subscribes
mid-save starts counting from the player's next map entry (the section they're already in isn't raised until they
enter it again).

**Warnings.** Subscribing checks [`Requirements`](#gamearrivalsrequirements), `Capabilities.EventsMap`,
`Capabilities.FieldBoundary` and [`SaveData`](../ExpansionGame.SaveData.md): it throws `InvalidOperationException` if
the build lacks a required symbol, field, function or capability, and `NotSupportedException` if the build has no API
descriptor or no native save (a cartridge-flash build).

Never raised or recorded for `MAPSEC_DYNAMIC` (36 maps share it, including link rooms, contest halls, SS Tidal and
Battle Pyramid floors). Not raised while a script runs or in a battle (because the field must be idle). A section
passed through without the field ever going idle there, such as a scripted warp straight through, isn't counted until
the player is there with the field idle. Each mod keeps its own set, so two mods never decide each other's first time.

The arrival is recorded before handlers run, so a handler that throws doesn't make it fire again. Every handler sees
the arrival even if an earlier one throws; after all handlers run, a single exception is rethrown with its original
stack, or an `AggregateException` if several throw. Only one handler should start a script for an arrival, because a
second `Scripts.Run` in the same frame throws since a script is already running.

**Example:** greet the player on their first arrival in Oldale Town by running a mod script.

```csharp
public sealed class OldaleGreeterMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        game.Scripts.Define("oldale-greet", s =>
        {
            s.LockAll();
            s.MsgBox("Welcome to Oldale Town for the first time!");
            s.ReleaseAll();
            s.End();
        });

        int oldale = game.Arrivals.MapSection("MAPSEC_OLDALE_TOWN");
        game.Arrivals.FirstArrival += e =>
        {
            if (e.MapSection == oldale)
            {
                game.Scripts.Run(e.Context, "oldale-greet");
            }
        };
    }
}
```

### `GameArrivals.HasArrived(int)`

```csharp
public bool HasArrived(int mapSection)
```

Whether this save has already recorded an arrival in `mapSection` for your mod, reading the same `"first-arrivals"`
bitset in [`SaveData`](../ExpansionGame.SaveData.md).

| Parameter | Type | Meaning |
|---|---|---|
| `mapSection` | `int` | The map section id (`MAPSEC_`). |

**Returns:** `true` if this mod has recorded an arrival in `mapSection` in this save, otherwise `false`.

**Warnings.** Throws `NotSupportedException` if the build has no native save.

### `GameArrivals.MapSection(string)`

```csharp
public int MapSection(string name)
```

Resolves a `MAPSEC_` constant name to its numeric id in the running build's layout.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The `MAPSEC_` constant name, such as `"MAPSEC_OLDALE_TOWN"`. |

**Returns:** the numeric map section id.

**Warnings.** Throws `ArgumentException` if `name` is null or empty, `KeyNotFoundException` if the build has no such map
section, or `NotSupportedException` if the build has no API descriptor.
