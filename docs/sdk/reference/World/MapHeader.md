# MapHeader.cs

Source: `src/EmeraldExpansion.Sdk/World/MapHeader.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

The header of the map the player is on. Get it from
[`ExpansionGame.MapHeader`](../ExpansionGame.World.md#expansiongamemapheader).

## `MapHeaderInfo`

```csharp
public sealed class MapHeaderInfo
```

The loaded map's header, `gMapHeader`. The game copies the current map's header there when it loads the map's data
(`LoadCurrentMapData`, and `LoadSaveblockMapHeader` when it continues a save), so it describes the map the player is
on, base or added.

Every property reads the game when you get it. The members that mods use most are properties here;
[`View`](#mapheaderinfoview) has every member of the C struct. To read another map's header, use
[`GameMaps`](../Maps/GameMaps.md#mapinfo) instead.

**Example:**

```csharp
var header = game.MapHeader;
if (header.MapTypeName == "MAP_TYPE_INDOOR" && !header.AllowCycling)
    mod.Log.Info("no bikes in here");
```

### `MapHeaderInfo.Address`

```csharp
public uint Address { get; }
```

Where `gMapHeader` is. It doesn't move.

Read-only.

### `MapHeaderInfo.View`

```csharp
public MapHeaderView View { get; }
```

Every member of `struct MapHeader`, read from the game when you get each one.

Read-only.

### `MapHeaderInfo.MapType`

```csharp
public int MapType { get; }
```

The kind of map, a `MAP_TYPE_` value: town, city, route, indoor, underground and so on.

Read-only.

### `MapHeaderInfo.MapTypeName`

```csharp
public string? MapTypeName { get; }
```

The build's name for [`MapType`](#mapheaderinfomaptype), such as `MAP_TYPE_INDOOR`, or `null` if the build's source
doesn't name the value.

Read-only.

### `MapHeaderInfo.MapLayoutId`

```csharp
public uint MapLayoutId { get; }
```

The map's layout, a `LAYOUT_` value. In build 46 it's 32 bits wide, and layouts that mods add start at
`FIRST_ADDED_LAYOUT` (0x10000).

Read-only.

### `MapHeaderInfo.Music`

```csharp
public int Music { get; }
```

The map's music, a `MUS_` value. The map's night music is `View.NightMusic`.

Read-only.

### `MapHeaderInfo.RegionMapSectionId`

```csharp
public int RegionMapSectionId { get; }
```

The region map section the map belongs to, a `MAPSEC_` value. It names the map in the popup, and places it on the
region map.

Read-only.

**Warnings.** Throws `OverflowException` for a value that doesn't fit an `int`.

### `MapHeaderInfo.Weather`

```csharp
public int Weather { get; }
```

The map's weather, a `WEATHER_` value.

Read-only.

### `MapHeaderInfo.FloorNumber`

```csharp
public int FloorNumber { get; }
```

The map's floor number (`floorNumber`), which the map-name popup shows after the name. 0 shows none.

Read-only.

### `MapHeaderInfo.BattleType`

```csharp
public int BattleType { get; }
```

The battle scene of battles on the map, a `MAP_BATTLE_SCENE_` value.

Read-only.

### `MapHeaderInfo.AllowCycling`

```csharp
public bool AllowCycling { get; }
```

Whether the player may ride a bike here (`Overworld_IsBikingAllowed`).

Read-only.

### `MapHeaderInfo.AllowEscaping`

```csharp
public bool AllowEscaping { get; }
```

Whether Escape Rope and Dig work here. The game also refuses them while the player has a follower NPC that can't leave
the route.

Read-only.

### `MapHeaderInfo.AllowRunning`

```csharp
public bool AllowRunning { get; }
```

Whether the map allows running. The game enforces it only when `OW_RUNNING_INDOORS` is `GEN_3`; build 46's default,
`GEN_LATEST`, lets the player run everywhere.

Read-only.

### `MapHeaderInfo.ShowMapName`

```csharp
public bool ShowMapName { get; }
```

Whether the game shows the map-name popup on entering the map.

Read-only.

### `MapHeaderInfo.IsCave`

```csharp
public bool IsCave { get; }
```

The header's `cave` bit: the map is dark until the player uses Flash, and the Dusk Ball works as well as at night.

Read-only.

### `MapHeaderInfo.ToString()`

```csharp
public override string ToString()
```

The header, for logs.

**Returns:** `gMapHeader: <map type>, layout <id>`, with the map type's name, or its number when the build doesn't
name it.
