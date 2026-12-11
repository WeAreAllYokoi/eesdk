# FieldMapReader

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

Reads the loaded map and its neighbours. Get it from [`FieldPresentation.Map`](FieldPresentation.md#fieldpresentationmap).

## `FieldMapReader`

```csharp
public sealed class FieldMapReader
```

Reads the loaded map's grid, tilesets and connections, and connected maps' layouts, from memory. The structs the build's
descriptor measures are read from it. `BackupMapLayout`, `Tileset`, `MapConnections` and `MapConnection`, and
`MapLayout` when the descriptor doesn't measure it, use offsets pinned to the engine's source, and are checked against
the running game on each read: the grid must be the layout plus its border band, inside `sBackupMapData`, and each
tileset's `isSecondary` must say which one it is.

The engines differ in `MapLayout`, where the Expansion's carries `isFrlg` and the border's size, FRLG's the border's size,
and Ruby's and Emerald's neither; in `Tileset`, where FRLG keeps `callback` and `metatileAttributes` elsewhere; and in the
grid's name, FRLG's `VMap`.

### `FieldMapReader.TryReadGrid(string?)`

```csharp
public FieldMapGrid? TryReadGrid(out string? reason)
```

The loaded map's grid.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string?` | Set to why it can't be read, or `null`. |

**Returns:** the grid, or `null` when the game hasn't loaded a map or a check fails.

### `FieldMapReader.TryReadConnections(string?)`

```csharp
public IReadOnlyList<FieldConnection>? TryReadConnections(out string? reason)
```

The loaded map's connections, from `gMapHeader.connections`.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string?` | Set to why they can't be read, or `null`. |

**Returns:** the connections, or `null` when they can't be read.

### `FieldMapReader.TryReadConnections(uint, string?)`

```csharp
public IReadOnlyList<FieldConnection>? TryReadConnections(uint header, out string? reason)
```

The connections of a map, by the address of its `struct MapHeader`.

| Parameter | Type | Meaning |
|---|---|---|
| `header` | `uint` | The map header's address. |
| `reason` | `string?` | Set to why they can't be read, or `null`. |

**Returns:** the connections, or `null` when they can't be read.

### `FieldMapReader.TryFindMapHeader(Gen3MapId, string?)`

```csharp
public uint? TryFindMapHeader(Gen3MapId map, out string? reason)
```

Where one of the build's own maps keeps its `struct MapHeader`, as `GetMapHeader` reads it from `gMapGroups`. Maps added
while the game runs are refused: their headers are in the content registry's rows, which this reader doesn't follow.
With the game's [map names](IGen3FieldGame.md#igen3fieldgamemapnames), a map they don't name is refused too.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `Gen3MapId` | The map. See [`Gen3MapId`](Gen3MapId.md). |
| `reason` | `string?` | Set to why it can't be found, or `null`. |

**Returns:** the header's address, or `null`.

### `FieldMapReader.TryReadChunk(Gen3MapId, string?)`

```csharp
public FieldMapChunk? TryReadChunk(Gen3MapId map, out string? reason)
```

A map's own layout, for a connected map.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `Gen3MapId` | The map. |
| `reason` | `string?` | Set to why it can't be read, or `null`. |

**Returns:** the layout, or `null`.

### `FieldMapReader.LayoutSources`

```csharp
public IReadOnlyDictionary<string, string> LayoutSources { get; }
```

Where each struct's offsets come from, the descriptor or the pinned source, by struct name.

Read-only.
