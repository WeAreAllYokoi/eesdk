# Location.cs

Source: `src/EmeraldExpansion.Sdk/World/Location.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

Two quick reads of where the game is: the player's map and position
([`ExpansionGame.Location`](../ExpansionGame.World.md#expansiongamelocation)), and the game's main state, `gMain`
([`ExpansionGame.Main`](../ExpansionGame.World.md#expansiongamemain)).

## `GameMain`

```csharp
public sealed class GameMain
```

The game's main state, `gMain`: which callbacks run each frame, and whether a battle is on. Every property reads the
game when you get it. The few members that mods use most are properties here; [`View`](#gamemainview) has every member
of the C struct.

**Example:**

```csharp
if (game.Main.Callback2Name == "CB2_Overworld" && !game.Main.InBattle)
    mod.Log.Info("in the field");
```

### `GameMain.Address`

```csharp
public uint Address { get; }
```

Where `gMain` is. It doesn't move.

Read-only.

### `GameMain.View`

```csharp
public MainView View { get; }
```

Every member of `struct Main`, read from the game when you get each one.

Read-only.

### `GameMain.Callback1`

```csharp
public uint Callback1 { get; }
```

`gMain.callback1`, which the game runs first each frame: a guest code address with the Thumb bit set, or 0 for none.

Read-only.

### `GameMain.Callback2`

```csharp
public uint Callback2 { get; }
```

`gMain.callback2`, the frame's main callback: a guest code address with the Thumb bit set, or 0 for none. In the field
it's `CB2_Overworld`.

Read-only.

### `GameMain.Callback1Name`

```csharp
public string? Callback1Name { get; }
```

The name of the function [`Callback1`](#gamemaincallback1) points at. It's `null` when there's no callback, or the
build doesn't name the function.

Read-only.

### `GameMain.Callback2Name`

```csharp
public string? Callback2Name { get; }
```

The name of the function [`Callback2`](#gamemaincallback2) points at. It's `null` when there's no callback, or the
build doesn't name the function.

Read-only.

### `GameMain.InBattle`

```csharp
public bool InBattle { get; }
```

`gMain.inBattle`. `CB2_InitBattleInternal` sets it as it sets up a battle, and the game clears it when the battle ends
or a save is reloaded.

Read-only.

### `GameMain.ToString()`

```csharp
public override string ToString()
```

The main state, for logs.

**Returns:** `gMain: callback2 <name>`, with the address in hex when the build doesn't name the callback, then
`, in battle` during a battle.

## `PlayerLocation`

```csharp
public sealed record PlayerLocation
```

Where the player is: the map the game has loaded (`gSaveBlock1Ptr->location`) and the player's position on it
(`gSaveBlock1Ptr->pos`), which the camera follows.

The coordinates are map coordinates, from (0, 0) at the map's top left. Object events keep theirs with `MAP_OFFSET`
added, so the player's object is at (`X` + `MAP_OFFSET`, `Y` + `MAP_OFFSET`).

[`ExpansionGame.Location`](../ExpansionGame.World.md#expansiongamelocation) reads a new one each time you get it. It
throws `InvalidOperationException` before the game has set up its save blocks.

**Example:**

```csharp
var here = game.Location;
mod.Log.Info($"The player is at {here}");  // MAP_LITTLEROOT_TOWN (10, 8)
```

### `PlayerLocation(MapId, string?, int, int)`

```csharp
public PlayerLocation(MapId Map, string? MapName, int X, int Y)
```

Describes a location. The SDK makes these; one a mod makes reads nothing from the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Map` | `MapId` | The map. |
| `MapName` | `string?` | The build's name for the map, such as `MAP_ROUTE101`, or `null`. |
| `X` | `int` | The x coordinate on the map. |
| `Y` | `int` | The y coordinate on the map. |

### `PlayerLocation.Map`

```csharp
public MapId Map { get; init; }
```

The map, as the build's 32-bit map ID. See [`MapId`](../Ids/GameIds.md#mapid). A map added at run time has no group
or number.

Set when the object is created (`init`), read-only after that.

### `PlayerLocation.MapName`

```csharp
public string? MapName { get; init; }
```

The build's name for the map, such as `MAP_ROUTE101`. It's `null` for a map the build's source doesn't name, such as
one a mod added.

Set when the object is created (`init`), read-only after that.

### `PlayerLocation.X`

```csharp
public int X { get; init; }
```

The x coordinate on the map.

Set when the object is created (`init`), read-only after that.

### `PlayerLocation.Y`

```csharp
public int Y { get; init; }
```

The y coordinate on the map.

Set when the object is created (`init`), read-only after that.

### `PlayerLocation.ToString()`

```csharp
public override string ToString()
```

The location, for logs.

**Returns:** `<map> (<x>, <y>)`, with the map's name, or its `MapId` when it has none.
