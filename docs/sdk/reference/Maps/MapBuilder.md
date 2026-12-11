# MapBuilder.cs

Source: `src/EmeraldExpansion.Sdk/Maps/MapBuilder.cs`. Namespace: `EmeraldExpansion.Sdk.Maps`.

How a mod describes a map it adds or a base map it changes, and the parts maps are made of: objects, warps, triggers,
signs, connections and map scripts. Passed to [`GameMaps.Add`](GameMaps.md#gamemapsaddstring-actionmapbuilder) and
[`GameMaps.Patch`](GameMaps.md#gamemapspatchcontentref-actionmappatch).

## `ConnectionDirection`

```csharp
public enum ConnectionDirection
```

Which side of a map a connection is on (`CONNECTION_`), or the map below or above it, for Dive.

The numbers are the C# values. The SDK writes the game's constant of the same name, whose number differs:
`CONNECTION_SOUTH` is 1.

| Value | Number | Meaning |
|---|---|---|
| `South` | 0 | `CONNECTION_SOUTH`: the map below this one on the screen. |
| `North` | 1 | `CONNECTION_NORTH`. |
| `West` | 2 | `CONNECTION_WEST`. |
| `East` | 3 | `CONNECTION_EAST`. |
| `Dive` | 4 | `CONNECTION_DIVE`: the underwater map that Dive goes down to. |
| `Emerge` | 5 | `CONNECTION_EMERGE`: the map that Dive comes back up to. |

## `MapArrival`

```csharp
public abstract record MapArrival
```

Where [`GameMaps.Teleport`](GameMaps.md#gamemapsteleportguestcontext-mapid-maparrival) puts the player. Make one with
[`At`](#maparrivalatint-int), [`OnWarp`](#maparrivalonwarpint) or [`Default`](#maparrivaldefault).

### `MapArrival.At(int, int)`

```csharp
public static MapArrival At(int x, int y)
```

An arrival at coordinates.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |

**Returns:** the arrival.

### `MapArrival.OnWarp(int)`

```csharp
public static MapArrival OnWarp(int warpId)
```

An arrival on one of the map's warps, as a door leading there arrives.

| Parameter | Type | Meaning |
|---|---|---|
| `warpId` | `int` | The warp's index in the map's warp list. |

**Returns:** the arrival.

### `MapArrival.Default`

```csharp
public static MapArrival Default { get; }
```

The map's default arrival. That's the map's [`MapBuilder.DefaultArrival`](#mapbuilderdefaultarrivalint-int) if it has
one, otherwise its first warp, otherwise its middle.

Read-only.

## `MapArrival.Coordinates`

```csharp
public sealed record MapArrival.Coordinates : MapArrival
```

An arrival at coordinates. [`MapArrival.At`](#maparrivalatint-int) makes one.

### `MapArrival.Coordinates(int, int)`

```csharp
public Coordinates(int X, int Y)
```

An arrival at coordinates.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `int` | The x coordinate. |
| `Y` | `int` | The y coordinate. |

### `MapArrival.Coordinates.X`

```csharp
public int X { get; init; }
```

The x coordinate.

Set when the object is created (`init`), read-only after that.

### `MapArrival.Coordinates.Y`

```csharp
public int Y { get; init; }
```

The y coordinate.

Set when the object is created (`init`), read-only after that.

## `MapArrival.DefaultArrival`

```csharp
public sealed record MapArrival.DefaultArrival : MapArrival
```

The map's default arrival. Use [`MapArrival.Default`](#maparrivaldefault) rather than making one.

## `MapArrival.WarpEvent`

```csharp
public sealed record MapArrival.WarpEvent : MapArrival
```

An arrival on one of the map's warps. [`MapArrival.OnWarp`](#maparrivalonwarpint) makes one.

### `MapArrival.WarpEvent(int)`

```csharp
public WarpEvent(int WarpId)
```

An arrival on a warp.

| Parameter | Type | Meaning |
|---|---|---|
| `WarpId` | `int` | The warp's index in the map's warp list. |

### `MapArrival.WarpEvent.WarpId`

```csharp
public int WarpId { get; init; }
```

The warp's index in the map's warp list.

Set when the object is created (`init`), read-only after that.

## `MapBuilder`

```csharp
public sealed class MapBuilder
```

One map a mod adds: its header, its layout (size, metatiles, border and tilesets), its events, its connections and its
map scripts. You get one inside [`GameMaps.Add`](GameMaps.md#gamemapsaddstring-actionmapbuilder). Every method returns
the builder, for chaining.

The SDK builds the game's own structures from it as the game starts. A map that breaks one of the loader's or
renderer's limits is refused then, with the map and the reason, and the game doesn't start. Refused are:

- a map that, with its border margin, is more than `MAX_MAP_DATA_SIZE` cells;
- a metatile past `NUM_METATILES_TOTAL`, or, on a tileset a mod added, past that tileset's own metatiles (a base
  tileset's own count isn't checked);
- a map with no size or tilesets that shares no layout, or a tileset name the build lacks;
- objects, warps, triggers or signs outside the map;
- more than `OBJECT_EVENT_TEMPLATES_COUNT` (64) objects, or more than 255 of any kind of event;
- duplicate local IDs, or local IDs out of range;
- a warp whose destination warp is outside 0 to 254, or past the destination map's warps;
- two connections on one side;
- a script name that doesn't resolve.

**Defaults.** The border is 2×2, every block of it a copy of block (0, 0). Music is `MUS_NONE`, weather
`WEATHER_SUNNY`, the map type `MAP_TYPE_TOWN`, the section `MAPSEC_NONE`, the floor 0 and the battle scene
`MAP_BATTLE_SCENE_NORMAL`. Cycling and running are allowed, escaping isn't, the name is shown on entry, and the map
isn't a cave.

### `MapBuilder.Key`

```csharp
public ContentKey Key { get; }
```

The map's key, `mod-id:name`.

Read-only.

### `MapBuilder.Size(int, int)`

```csharp
public MapBuilder Size(int width, int height)
```

Sets the map's size in metatiles. Every block starts as metatile 0, passable, at elevation 3. Call it before giving any
blocks.

| Parameter | Type | Meaning |
|---|---|---|
| `width` | `int` | The width, at least 1. |
| `height` | `int` | The height, at least 1. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` if either is below 1, and `OverflowException` if width × height
doesn't fit an `int`. Calling it again resets every block.

### `MapBuilder.Tilesets(string, string, bool)`

```csharp
public MapBuilder Tilesets(string primary, string secondary, bool frlg = false)
```

Sets the tilesets the layout draws with. Each is the symbol of a base tileset, such as `gTileset_General`, or the key
of a tileset a mod adds ([`GameMaps.AddTileset`](GameMaps.md#gamemapsaddtilesetstring-bool-actiontilesetbuilder)).

| Parameter | Type | Meaning |
|---|---|---|
| `primary` | `string` | The primary tileset. |
| `secondary` | `string` | The secondary tileset. |
| `frlg` | `bool` | Whether the layout uses the FRLG split (640 primary tiles and metatiles, 7 palettes) that FRLG's own tilesets use. |

**Returns:** the builder.

**Default:** `frlg` is `false`.

**Warnings.** Throws `ArgumentException` if either name is null or blank. A secondary tileset given as the primary,
or the other way round, is refused when the game starts.

### `MapBuilder.SharedLayout(ContentRef)`

```csharp
public MapBuilder SharedLayout(ContentRef layout)
```

Uses another layout instead of one of its own: a base layout (`LAYOUT_LITTLEROOT_TOWN`), or the layout of a map a mod
adds, by that map's key. Its size, blocks, border and tilesets come with it.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `ContentRef` | The layout to share. |

**Returns:** the builder.

### `MapBuilder.Blocks(IReadOnlyList<ushort>)`

```csharp
public MapBuilder Blocks(IReadOnlyList<ushort> blocks)
```

Sets every block, row by row, as the game's map grid values: the metatile ID in bits 0 to 9, collision in bits 10 and
11, and elevation in bits 12 to 15. [`Block`](#mapbuilderblockint-int-int) makes one.

| Parameter | Type | Meaning |
|---|---|---|
| `blocks` | `IReadOnlyList<ushort>` | Width × height block values. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `blocks` is null, `InvalidOperationException` before
[`Size`](#mapbuildersizeint-int), and `ArgumentException` if there aren't exactly width × height blocks.

### `MapBuilder.Fill(int, int, int)`

```csharp
public MapBuilder Fill(int metatile, int collision = 0, int elevation = 3)
```

Sets every block to one metatile.

| Parameter | Type | Meaning |
|---|---|---|
| `metatile` | `int` | The metatile ID, 0 to 1023. |
| `collision` | `int` | 0 is passable, 1 impassable. Up to 3. |
| `elevation` | `int` | The elevation, 0 to 15. |

**Returns:** the builder.

**Default:** `collision` is 0 and `elevation` is 3.

**Warnings.** Throws `InvalidOperationException` before `Size`, and `ArgumentOutOfRangeException` for a value out of
range.

### `MapBuilder.SetBlock(int, int, int, int, int)`

```csharp
public MapBuilder SetBlock(int x, int y, int metatile, int collision = 0, int elevation = 3)
```

Sets one block.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The block's x coordinate. |
| `y` | `int` | The block's y coordinate. |
| `metatile` | `int` | The metatile ID, 0 to 1023. |
| `collision` | `int` | 0 is passable, 1 impassable. Up to 3. |
| `elevation` | `int` | The elevation, 0 to 15. |

**Returns:** the builder.

**Default:** `collision` is 0 and `elevation` is 3.

**Warnings.** Throws `InvalidOperationException` before `Size`, and `ArgumentOutOfRangeException` for a block outside
the map or a value out of range.

### `MapBuilder.Border(int, int, ushort[])`

```csharp
public MapBuilder Border(int width, int height, params ushort[] blocks)
```

Sets the border drawn beyond the map's edges where there's no connection, row by row. Hoenn maps use 2×2.

| Parameter | Type | Meaning |
|---|---|---|
| `width` | `int` | The border's width, 1 to 255. |
| `height` | `int` | The border's height, 1 to 255. |
| `blocks` | `ushort[]` | Width × height block values. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `blocks` is null, `ArgumentOutOfRangeException` for a size out of
range, and `ArgumentException` if there aren't exactly width × height blocks.

### `MapBuilder.Block(int, int, int)`

```csharp
public static ushort Block(int metatile, int collision = 0, int elevation = 3)
```

Makes a block value in the game's map grid layout.

| Parameter | Type | Meaning |
|---|---|---|
| `metatile` | `int` | The metatile ID, 0 to 1023. |
| `collision` | `int` | 0 to 3: 0 is passable, 1 impassable. |
| `elevation` | `int` | The elevation, 0 to 15. |

**Returns:** `metatile | collision << 10 | elevation << 12`.

**Default:** `collision` is 0 and `elevation` is 3.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value out of range.

### `MapBuilder.Music(string, string?)`

```csharp
public MapBuilder Music(string song, string? nightSong = null)
```

Sets the map's music, and optionally its night-time music.

| Parameter | Type | Meaning |
|---|---|---|
| `song` | `string` | A `MUS_` name. |
| `nightSong` | `string?` | A `MUS_` name for night, or `null` to play `song` at night too. |

**Returns:** the builder.

**Default:** `nightSong` is `null`: the map's night music is `song`.

### `MapBuilder.Weather(string)`

```csharp
public MapBuilder Weather(string weather)
```

Sets the map's weather.

| Parameter | Type | Meaning |
|---|---|---|
| `weather` | `string` | A `WEATHER_` name. |

**Returns:** the builder.

### `MapBuilder.Type(string)`

```csharp
public MapBuilder Type(string mapType)
```

Sets the kind of map: town, city, route, indoor, underground and so on.

| Parameter | Type | Meaning |
|---|---|---|
| `mapType` | `string` | A `MAP_TYPE_` name. |

**Returns:** the builder.

### `MapBuilder.BattleScene(string)`

```csharp
public MapBuilder BattleScene(string scene)
```

Sets the battle scene of battles on the map.

| Parameter | Type | Meaning |
|---|---|---|
| `scene` | `string` | A `MAP_BATTLE_SCENE_` name. |

**Returns:** the builder.

### `MapBuilder.Section(ContentRef)`

```csharp
public MapBuilder Section(ContentRef section)
```

Sets the region map section the map belongs to. That gives its name in the popup and on the summary screen, and where
it is on the region map.

| Parameter | Type | Meaning |
|---|---|---|
| `section` | `ContentRef` | A `MAPSEC_` name, or the key of a section a mod adds. |

**Returns:** the builder.

### `MapBuilder.Floor(int)`

```csharp
public MapBuilder Floor(int floor)
```

Sets the floor number the map-name popup shows after the name. Only the popup reads it.

| Parameter | Type | Meaning |
|---|---|---|
| `floor` | `int` | The floor number. |

**Returns:** the builder.

**Default:** 0, which shows no floor.

### `MapBuilder.Flags(bool, bool, bool, bool, bool)`

```csharp
public MapBuilder Flags(bool cycling = true, bool escaping = false, bool running = true, bool showName = true, bool cave = false)
```

Sets what the player may do on the map, and how the map behaves.

| Parameter | Type | Meaning |
|---|---|---|
| `cycling` | `bool` | Whether the player may ride a bike. |
| `escaping` | `bool` | Whether Escape Rope and Dig work. |
| `running` | `bool` | Whether the player may run. |
| `showName` | `bool` | Whether the map's name pops up on entry. |
| `cave` | `bool` | Whether it's a cave, which Flash lights. |

**Returns:** the builder.

**Default:** cycling, running and the name are on; escaping and cave are off.

### `MapBuilder.Object(MapObject)`

```csharp
public MapBuilder Object(MapObject obj)
```

Adds a person or thing to the map.

| Parameter | Type | Meaning |
|---|---|---|
| `obj` | `MapObject` | The object. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `obj` is null.

### `MapBuilder.Npc(int, ContentRef, int, int, MapScript?, string, int)`

```csharp
public MapBuilder Npc(int localId, ContentRef graphics, int x, int y, MapScript? script = null, string movementType = "MOVEMENT_TYPE_FACE_DOWN", int elevation = 3)
```

Adds a person who runs a script when the player talks to them. It's a shorter way to call
[`Object`](#mapbuilderobjectmapobject).

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The local ID, 1 to 239, unique on the map. |
| `graphics` | `ContentRef` | An `OBJ_EVENT_GFX_` name, or the key of graphics a mod adds. |
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `script` | `MapScript?` | What runs when the player talks to them. |
| `movementType` | `string` | A `MOVEMENT_TYPE_` name. |
| `elevation` | `int` | The elevation. |

**Returns:** the builder.

**Default:** no script, `MOVEMENT_TYPE_FACE_DOWN`, elevation 3.

### `MapBuilder.Warp(int, int, ContentRef, int, int)`

```csharp
public MapBuilder Warp(int x, int y, ContentRef destination, int destinationWarp, int elevation = 0)
```

Adds a warp event, such as a door or stairs. Stepping onto it leads to a warp of the destination map.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `destination` | `ContentRef` | A `MAP_` name, or the key of a map a mod adds. |
| `destinationWarp` | `int` | The index of the warp the player arrives on, in the destination's warp list. |
| `elevation` | `int` | The elevation. 0 is any. |

**Returns:** the builder.

**Default:** `elevation` is 0.

### `MapBuilder.Trigger(int, int, string, int, MapScript, int)`

```csharp
public MapBuilder Trigger(int x, int y, string var, int value, MapScript script, int elevation = 0)
```

Adds a coordinate event: stepping onto it while a var holds a value runs a script.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `var` | `string` | A `VAR_` name. |
| `value` | `int` | The value the var must hold. |
| `script` | `MapScript` | What runs. |
| `elevation` | `int` | The elevation. 0 is any. |

**Returns:** the builder.

**Default:** `elevation` is 0.

### `MapBuilder.Sign(int, int, MapScript, int, string)`

```csharp
public MapBuilder Sign(int x, int y, MapScript script, int elevation = 0, string facing = "BG_EVENT_PLAYER_FACING_ANY")
```

Adds a sign the player reads by facing it and pressing A.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `script` | `MapScript` | What runs when the player reads it. |
| `elevation` | `int` | The elevation. 0 is any. |
| `facing` | `string` | Which way the player must face, a `BG_EVENT_PLAYER_FACING_` name. |

**Returns:** the builder.

**Default:** elevation 0, `BG_EVENT_PLAYER_FACING_ANY`.

### `MapBuilder.Connect(ConnectionDirection, int, ContentRef)`

```csharp
public MapBuilder Connect(ConnectionDirection direction, int offset, ContentRef map)
```

Connects another map on one side, `offset` tiles along it. The game's own code walks and draws the connection.

| Parameter | Type | Meaning |
|---|---|---|
| `direction` | `ConnectionDirection` | Which side. |
| `offset` | `int` | How far along the side the other map starts, in tiles. |
| `map` | `ContentRef` | The other map. |

**Returns:** the builder.

**Warnings.** The other map must have the mirrored connection: the opposite side, with the opposite offset. For
`Dive` and `Emerge`, only the opposite side is checked, not the offset. A base map gets it through
[`GameMaps.Patch`](GameMaps.md#gamemapspatchcontentref-actionmappatch) and
[`MapPatch.Connect`](#mappatchconnectconnectiondirection-int-contentref). Two connections on the same side (`South`
to `East`) are refused when the game starts.

### `MapBuilder.Script(MapScriptType, MapScript)`

```csharp
public MapBuilder Script(MapScriptType type, MapScript script)
```

Sets one kind of map script, such as `OnLoad` or `OnTransition`.

| Parameter | Type | Meaning |
|---|---|---|
| `type` | `MapScriptType` | When it runs. |
| `script` | `MapScript` | What runs. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentException` for `OnFrame` and `OnWarpInto`, which are tables: use
[`TableScript`](#mapbuildertablescriptmapscripttype-string-int-mapscript).

### `MapBuilder.TableScript(MapScriptType, string, int, MapScript)`

```csharp
public MapBuilder TableScript(MapScriptType type, string var, int value, MapScript script)
```

Adds an entry to the map's `OnFrame` or `OnWarpInto` table. The game runs the first entry whose var holds its value.

The game's `MapHeaderCheckScriptTable` reads `value` the way it reads a var ID: below `VARS_START` (0x4000) it's a
literal, and from 0x4000 it's another var, whose value is compared. So a literal value is 0 to 0x3FFF.

| Parameter | Type | Meaning |
|---|---|---|
| `type` | `MapScriptType` | `OnFrame` or `OnWarpInto`. |
| `var` | `string` | A `VAR_` name. |
| `value` | `int` | The value the var must hold, 0 to 0x3FFF; from 0x4000, a var to compare with. |
| `script` | `MapScript` | What runs. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentException` for any other kind of map script: use [`Script`](#mapbuilderscriptmapscripttype-mapscript).
A value outside 0 to 65535 is refused when the game starts. If either var can't be read, the game skips the whole
table.

### `MapBuilder.DefaultArrival(int, int)`

```csharp
public MapBuilder DefaultArrival(int x, int y)
```

Sets where [`GameMaps.Teleport`](GameMaps.md#gamemapsteleportguestcontext-mapid-maparrival) lands with the default
arrival, in place of the map's first warp. Fly doesn't use it: a section with no heal location lands Fly in the
middle of its map ([`MapSectionDefinition.FlyHealLocation`](GameMaps.md#mapsectiondefinitionflyheallocation)).

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |

**Returns:** the builder.

## `MapConnection`

```csharp
public sealed record MapConnection
```

A connection: the map next to this one on a side, offset some tiles along it.

### `MapConnection(ConnectionDirection, int, ContentRef)`

```csharp
public MapConnection(ConnectionDirection Direction, int Offset, ContentRef Map)
```

Describes a connection. [`MapBuilder.Connect`](#mapbuilderconnectconnectiondirection-int-contentref) makes these.

| Parameter | Type | Meaning |
|---|---|---|
| `Direction` | `ConnectionDirection` | Which side. |
| `Offset` | `int` | How far along it, in tiles. |
| `Map` | `ContentRef` | The other map. |

### `MapConnection.Direction`

```csharp
public ConnectionDirection Direction { get; init; }
```

Which side the connection is on.

Set when the object is created (`init`), read-only after that.

### `MapConnection.Offset`

```csharp
public int Offset { get; init; }
```

How far along the side the other map starts, in tiles.

Set when the object is created (`init`), read-only after that.

### `MapConnection.Map`

```csharp
public ContentRef Map { get; init; }
```

The other map.

Set when the object is created (`init`), read-only after that.

## `MapObject`

```csharp
public sealed record MapObject
```

A person or thing on a map, a `struct ObjectEventTemplate`: its local ID, its graphics, where it is, how it moves, and
the script that runs when the player talks to it.

**Example:**

```csharp
map.Object(new MapObject
{
    LocalId = 2,
    Graphics = "OBJ_EVENT_GFX_HIKER",
    X = 6, Y = 4,
    MovementType = "MOVEMENT_TYPE_WANDER_AROUND",
    RangeX = 2, RangeY = 2,
    Script = "my-mod:hiker",
    HideFlag = "FLAG_UNUSED_0x021",
});
```

### `MapObject.LocalId`

```csharp
public required int LocalId { get; init; }
```

The object's local ID, 1 to 239, unique on the map. Scripts refer to the object by it.

Set when the object is created (`init`), read-only after that.

### `MapObject.Graphics`

```csharp
public required ContentRef Graphics { get; init; }
```

The object's graphics: an `OBJ_EVENT_GFX_` name, or the key of graphics a mod adds.

Set when the object is created (`init`), read-only after that.

### `MapObject.X`

```csharp
public required int X { get; init; }
```

The x coordinate on the map.

Set when the object is created (`init`), read-only after that.

### `MapObject.Y`

```csharp
public required int Y { get; init; }
```

The y coordinate on the map.

Set when the object is created (`init`), read-only after that.

### `MapObject.Elevation`

```csharp
public int Elevation { get; init; }
```

The elevation. 3 is ground level on most maps.

Set when the object is created (`init`), read-only after that.

**Default:** 3.

### `MapObject.MovementType`

```csharp
public string MovementType { get; init; }
```

How the object moves, a `MOVEMENT_TYPE_` name.

Set when the object is created (`init`), read-only after that.

**Default:** `MOVEMENT_TYPE_FACE_DOWN`.

### `MapObject.RangeX`

```csharp
public int RangeX { get; init; }
```

How far the object wanders from its place sideways, in tiles, 0 to 15.

Set when the object is created (`init`), read-only after that.

### `MapObject.RangeY`

```csharp
public int RangeY { get; init; }
```

How far the object wanders from its place up and down, in tiles, 0 to 15.

Set when the object is created (`init`), read-only after that.

### `MapObject.TrainerType`

```csharp
public string TrainerType { get; init; }
```

Whether the object is a trainer that spots the player, a `TRAINER_TYPE_` name.

Set when the object is created (`init`), read-only after that.

**Default:** `TRAINER_TYPE_NONE`.

### `MapObject.SightOrBerryTree`

```csharp
public int SightOrBerryTree { get; init; }
```

How far a trainer sees, or a berry tree's ID.

Set when the object is created (`init`), read-only after that.

### `MapObject.Script`

```csharp
public MapScript? Script { get; init; }
```

What runs when the player talks to the object, or `null`.

Set when the object is created (`init`), read-only after that.

### `MapObject.HideFlag`

```csharp
public string? HideFlag { get; init; }
```

A `FLAG_` name that hides the object while it's set, or `null` to always show it.

Set when the object is created (`init`), read-only after that.

## `MapPatch`

```csharp
public sealed class MapPatch
```

Changes to a base map's events, connections and map scripts. You get one inside
[`GameMaps.Patch`](GameMaps.md#gamemapspatchcontentref-actionmappatch). Every method returns the
patch, for chaining.

Some changes are claimed by the mod that makes them: an added or removed object (by its local ID), a replaced warp, a
connection side and a map script. Where two mods change the same claimed part, the mod higher in the [load
order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) keeps its change. The other change is dropped, and the conflict is logged and
recorded in [`MapComposition.Conflicts`](MapComposer.md#mapcompositionconflicts). Added warps, triggers and signs aren't
claimed: every mod's are added.

When the game starts, the patch is refused, and the game doesn't start, if it patches an added map, or if what it adds
is outside the map.

### `MapPatch.Map`

```csharp
public ContentRef Map { get; }
```

The base map being patched.

Read-only.

### `MapPatch.AddObject(MapObject)`

```csharp
public MapPatch AddObject(MapObject obj)
```

Adds a person or thing. Its local ID must be free on the map.

| Parameter | Type | Meaning |
|---|---|---|
| `obj` | `MapObject` | The object. |

**Returns:** the patch.

**Warnings.** Throws `ArgumentNullException` if `obj` is null.

### `MapPatch.RemoveObject(int)`

```csharp
public MapPatch RemoveObject(int localId)
```

Removes the person or thing with a local ID.

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The object's local ID. |

**Returns:** the patch.

**Warnings.** A local ID the map doesn't have is refused when the game starts.

### `MapPatch.AddWarp(int, int, ContentRef, int, int)`

```csharp
public MapPatch AddWarp(int x, int y, ContentRef destination, int destinationWarp, int elevation = 0)
```

Adds a warp event after the map's own, so its index is the next one.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `destination` | `ContentRef` | The map it leads to. |
| `destinationWarp` | `int` | The warp arrived on there. |
| `elevation` | `int` | The elevation. 0 is any. |

**Returns:** the patch.

**Default:** `elevation` is 0.

### `MapPatch.ReplaceWarp(int, ContentRef, int)`

```csharp
public MapPatch ReplaceWarp(int index, ContentRef destination, int destinationWarp)
```

Points one of the map's warps somewhere else: a door of a base town leading into an added house, for example. The
warp keeps its place.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The warp's index in the map's warp list. |
| `destination` | `ContentRef` | The map it now leads to. |
| `destinationWarp` | `int` | The warp arrived on there. |

**Returns:** the patch.

**Warnings.** An index past the map's warps is refused when the game starts.

### `MapPatch.AddTrigger(int, int, string, int, MapScript, int)`

```csharp
public MapPatch AddTrigger(int x, int y, string var, int value, MapScript script, int elevation = 0)
```

Adds a coordinate event, as [`MapBuilder.Trigger`](#mapbuildertriggerint-int-string-int-mapscript-int) does.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `var` | `string` | A `VAR_` name. |
| `value` | `int` | The value the var must hold. |
| `script` | `MapScript` | What runs. |
| `elevation` | `int` | The elevation. 0 is any. |

**Returns:** the patch.

**Default:** `elevation` is 0.

### `MapPatch.AddSign(int, int, MapScript, int, string)`

```csharp
public MapPatch AddSign(int x, int y, MapScript script, int elevation = 0, string facing = "BG_EVENT_PLAYER_FACING_ANY")
```

Adds a sign, as [`MapBuilder.Sign`](#mapbuildersignint-int-mapscript-int-string) does.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | The x coordinate. |
| `y` | `int` | The y coordinate. |
| `script` | `MapScript` | What runs. |
| `elevation` | `int` | The elevation. 0 is any. |
| `facing` | `string` | A `BG_EVENT_PLAYER_FACING_` name. |

**Returns:** the patch.

**Default:** elevation 0, `BG_EVENT_PLAYER_FACING_ANY`.

### `MapPatch.Connect(ConnectionDirection, int, ContentRef)`

```csharp
public MapPatch Connect(ConnectionDirection direction, int offset, ContentRef map)
```

Connects a map on a side, replacing the map's own connection on that side if it has one.

| Parameter | Type | Meaning |
|---|---|---|
| `direction` | `ConnectionDirection` | Which side. |
| `offset` | `int` | How far along it, in tiles. |
| `map` | `ContentRef` | The other map. |

**Returns:** the patch.

**Warnings.** As for [`MapBuilder.Connect`](#mapbuilderconnectconnectiondirection-int-contentref), the other map must
have the mirrored connection, or the game doesn't start.

### `MapPatch.Disconnect(ConnectionDirection)`

```csharp
public MapPatch Disconnect(ConnectionDirection direction)
```

Removes the map's connection on a side.

| Parameter | Type | Meaning |
|---|---|---|
| `direction` | `ConnectionDirection` | Which side. |

**Returns:** the patch.

### `MapPatch.Script(MapScriptType, MapScript)`

```csharp
public MapPatch Script(MapScriptType type, MapScript script)
```

Sets one kind of map script, replacing the map's own. An `OnTransition` script that still needs the map's own work can
`call` the original by its label.

| Parameter | Type | Meaning |
|---|---|---|
| `type` | `MapScriptType` | When it runs. |
| `script` | `MapScript` | What runs. |

**Returns:** the patch.

**Warnings.** Throws `ArgumentException` for `OnFrame` and `OnWarpInto`: a base map's tables aren't patched.

## `MapScript`

```csharp
public readonly record struct MapScript
```

A script a map refers to. It's either the key of a script a mod defines (`mod-id:name`), or the label of one of the
game's own scripts, such as `Common_EventScript_PlayerHandedOverTheItem`. A string converts to one implicitly.

### `MapScript(string)`

```csharp
public MapScript(string Name)
```

A script by key or label.

| Parameter | Type | Meaning |
|---|---|---|
| `Name` | `string` | The key or label. |

### `MapScript.Name`

```csharp
public string Name { get; init; }
```

The script's key or label. A name with a colon is a mod's script; any other is a label of the game's.

Set when the object is created (`init`), read-only after that.

### `MapScript.implicit operator MapScript(string)`

```csharp
public static implicit operator MapScript(string name)
```

A script from a key or label, implicitly.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The key or label. |

**Returns:** the script.

### `MapScript.ToString()`

```csharp
public override string ToString()
```

The script's name.

**Returns:** [`Name`](#mapscriptname).

## `MapScriptEntry`

```csharp
public sealed record MapScriptEntry
```

An entry of an `OnFrame` or `OnWarpInto` table. [`MapBuilder.TableScript`](#mapbuildertablescriptmapscripttype-string-int-mapscript)
makes these.

### `MapScriptEntry(string, int, MapScript)`

```csharp
public MapScriptEntry(string Var, int Value, MapScript Script)
```

Describes an entry.

| Parameter | Type | Meaning |
|---|---|---|
| `Var` | `string` | A `VAR_` name. |
| `Value` | `int` | The value the var must hold, 0 to 0x3FFF; from 0x4000, a var to compare with. |
| `Script` | `MapScript` | What runs. |

### `MapScriptEntry.Var`

```csharp
public string Var { get; init; }
```

The var, a `VAR_` name.

Set when the object is created (`init`), read-only after that.

### `MapScriptEntry.Value`

```csharp
public int Value { get; init; }
```

The value the var must hold for the entry to run. Below `VARS_START` (0x4000) the game reads it as a literal; from
0x4000 it reads it as another var, and compares the two vars' values.

Set when the object is created (`init`), read-only after that.

### `MapScriptEntry.Script`

```csharp
public MapScript Script { get; init; }
```

What runs.

Set when the object is created (`init`), read-only after that.

## `MapScriptType`

```csharp
public enum MapScriptType
```

When a map script runs, the game's `MAP_SCRIPT_` kinds.

The numbers are the C# values. The SDK writes the game's constant of the same name, whose number differs:
`MAP_SCRIPT_ON_LOAD` is 1.

| Value | Number | Meaning |
|---|---|---|
| `OnLoad` | 0 | `MAP_SCRIPT_ON_LOAD`: as the map's layout is loaded, before it's drawn. For changing metatiles. |
| `OnTransition` | 1 | `MAP_SCRIPT_ON_TRANSITION`: on entering the map, before the screen fades in. For flags, vars and weather. |
| `OnResume` | 2 | `MAP_SCRIPT_ON_RESUME`: whenever the field resumes on the map: after a menu, a battle or a warp, and on walking in through a connection. |
| `OnDiveWarp` | 3 | `MAP_SCRIPT_ON_DIVE_WARP`: when Dive arrives on the map. |
| `OnReturnToField` | 4 | `MAP_SCRIPT_ON_RETURN_TO_FIELD`: on returning to the field from a menu or a battle. |
| `OnFrame` | 5 | `MAP_SCRIPT_ON_FRAME_TABLE`: each frame, the first entry whose var holds its value. For cutscenes on entry. |
| `OnWarpInto` | 6 | `MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE`: after a warp into the map, the first entry whose var holds its value. For placing objects. |

## `MapSign`

```csharp
public sealed record MapSign
```

A background event the player reads by facing it and pressing A: a sign. [`MapBuilder.Sign`](#mapbuildersignint-int-mapscript-int-string)
makes these.

### `MapSign(int, int, MapScript, int, string)`

```csharp
public MapSign(int X, int Y, MapScript Script, int Elevation = 0, string Facing = "BG_EVENT_PLAYER_FACING_ANY")
```

Describes a sign.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `int` | The x coordinate. |
| `Y` | `int` | The y coordinate. |
| `Script` | `MapScript` | What runs when the player reads it. |
| `Elevation` | `int` | The elevation. 0 is any. |
| `Facing` | `string` | Which way the player must face. |

### `MapSign.X`

```csharp
public int X { get; init; }
```

The x coordinate.

Set when the object is created (`init`), read-only after that.

### `MapSign.Y`

```csharp
public int Y { get; init; }
```

The y coordinate.

Set when the object is created (`init`), read-only after that.

### `MapSign.Script`

```csharp
public MapScript Script { get; init; }
```

What runs when the player reads the sign.

Set when the object is created (`init`), read-only after that.

### `MapSign.Elevation`

```csharp
public int Elevation { get; init; }
```

The elevation. 0 is any.

Set when the object is created (`init`), read-only after that.

**Default:** 0.

### `MapSign.Facing`

```csharp
public string Facing { get; init; }
```

Which way the player must face, a `BG_EVENT_PLAYER_FACING_` name.

Set when the object is created (`init`), read-only after that.

**Default:** `BG_EVENT_PLAYER_FACING_ANY`.

## `MapTrigger`

```csharp
public sealed record MapTrigger
```

A coordinate event: stepping onto it while a var holds a value runs a script.
[`MapBuilder.Trigger`](#mapbuildertriggerint-int-string-int-mapscript-int) makes these.

### `MapTrigger(int, int, string, int, MapScript, int)`

```csharp
public MapTrigger(int X, int Y, string Var, int Value, MapScript Script, int Elevation = 0)
```

Describes a trigger.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `int` | The x coordinate. |
| `Y` | `int` | The y coordinate. |
| `Var` | `string` | A `VAR_` name. |
| `Value` | `int` | The value the var must hold. |
| `Script` | `MapScript` | What runs. |
| `Elevation` | `int` | The elevation. 0 is any. |

### `MapTrigger.X`

```csharp
public int X { get; init; }
```

The x coordinate.

Set when the object is created (`init`), read-only after that.

### `MapTrigger.Y`

```csharp
public int Y { get; init; }
```

The y coordinate.

Set when the object is created (`init`), read-only after that.

### `MapTrigger.Var`

```csharp
public string Var { get; init; }
```

The var, a `VAR_` name.

Set when the object is created (`init`), read-only after that.

### `MapTrigger.Value`

```csharp
public int Value { get; init; }
```

The value the var must hold for the trigger to run.

Set when the object is created (`init`), read-only after that.

### `MapTrigger.Script`

```csharp
public MapScript Script { get; init; }
```

What runs.

Set when the object is created (`init`), read-only after that.

### `MapTrigger.Elevation`

```csharp
public int Elevation { get; init; }
```

The elevation. 0 is any.

Set when the object is created (`init`), read-only after that.

**Default:** 0.

## `MapWarp`

```csharp
public sealed record MapWarp
```

A warp event: stepping onto it, at a door, stairs or a cave mouth, warps the player to a warp of another map.
[`MapBuilder.Warp`](#mapbuilderwarpint-int-contentref-int-int) makes these.

### `MapWarp(int, int, ContentRef, int, int)`

```csharp
public MapWarp(int X, int Y, ContentRef Destination, int DestinationWarp, int Elevation = 0)
```

Describes a warp.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `int` | The x coordinate. |
| `Y` | `int` | The y coordinate. |
| `Destination` | `ContentRef` | The map it leads to. |
| `DestinationWarp` | `int` | The warp arrived on there. |
| `Elevation` | `int` | The elevation. 0 is any. |

### `MapWarp.X`

```csharp
public int X { get; init; }
```

The x coordinate.

Set when the object is created (`init`), read-only after that.

### `MapWarp.Y`

```csharp
public int Y { get; init; }
```

The y coordinate.

Set when the object is created (`init`), read-only after that.

### `MapWarp.Destination`

```csharp
public ContentRef Destination { get; init; }
```

The map the warp leads to: a `MAP_` name, or the key of a map a mod adds.

Set when the object is created (`init`), read-only after that.

### `MapWarp.DestinationWarp`

```csharp
public int DestinationWarp { get; init; }
```

The warp the player arrives on, as its index in the destination's warp list.

Set when the object is created (`init`), read-only after that.

### `MapWarp.Elevation`

```csharp
public int Elevation { get; init; }
```

The elevation. 0 is any.

Set when the object is created (`init`), read-only after that.

**Default:** 0.
