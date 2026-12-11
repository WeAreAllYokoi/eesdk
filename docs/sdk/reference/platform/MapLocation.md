# MapLocation

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

A position on a map, as the save keeps it.

## `MapLocation`

```csharp
public readonly record struct MapLocation
```

A position on a map. [`MapId`](#maplocationmapid) is the game's 32-bit map ID: the map's number and its group shifted up
8 bits, for the build's own maps. Maps added while the game runs are `0x10000` and up, and have no group or number.

### `MapLocation(uint, int, int, int)`

```csharp
public MapLocation(uint MapId, int WarpId, int X, int Y)
```

Describes a position.

| Parameter | Type | Meaning |
|---|---|---|
| `MapId` | `uint` | The map. |
| `WarpId` | `int` | The warp. |
| `X` | `int` | The x position. |
| `Y` | `int` | The y position. |

### `MapLocation.MapId`

```csharp
public uint MapId { get; init; }
```

The map's 32-bit ID.

Set when the object is created (`init`), read-only after that.

### `MapLocation.WarpId`

```csharp
public int WarpId { get; init; }
```

The map's warp, or -1 for a position given by [`X`](#maplocationx) and [`Y`](#maplocationy).

Set when the object is created (`init`), read-only after that.

### `MapLocation.X`

```csharp
public int X { get; init; }
```

The x position, in tiles.

Set when the object is created (`init`), read-only after that.

### `MapLocation.Y`

```csharp
public int Y { get; init; }
```

The y position, in tiles.

Set when the object is created (`init`), read-only after that.

### `MapLocation.MapGroup`

```csharp
public int MapGroup { get; }
```

The group of one of the build's own maps. It means nothing for an added map.

Read-only.

### `MapLocation.MapNum`

```csharp
public int MapNum { get; }
```

The map's number in its group, for one of the build's own maps. It means nothing for an added map.

Read-only.
