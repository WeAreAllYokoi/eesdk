# GameMaps.cs

Source: `src/EmeraldExpansion.Sdk/Maps/GameMaps.cs`. Namespace: `EmeraldExpansion.Sdk.Maps`.

The game's maps: every map, base and added, with its header and layout; teleporting through the game's own warp; and
maps as mod content. Get it from [`ExpansionGame.Maps`](../ExpansionGame.Maps.md#expansiongamemaps).
[Maps](https://github.com/WeAreAllYokoi/eesdk/wiki/Maps) walks through building and patching maps.

## `GameMaps`

```csharp
public sealed class GameMaps
```

The game's maps.

It does three jobs. It lists every map, base and added, with the facts of its header and layout. It teleports the
player through the game's own warp, after checking the arrival. And it takes maps as mod content, declared while mods
load: added maps (built in C# or imported from Porymap's files), patches to base maps, removed base maps, tilesets,
object-event graphics and palettes, region map sections and heal locations. The SDK builds the game's own structures
from all of that as the game starts.

**Warnings.** Maps as content need a registry-capable build with map content
([`ExpansionContent.HasMapContent`](../Content/ExpansionContent.md#expansioncontenthasmapcontentgameapidescriptor)).
On any other build, the authoring methods throw `NotSupportedException`.

Declare maps while your mod loads. Once the game has started, every authoring method throws
`InvalidOperationException`: the maps are composed, and a later declaration would never be read.

The authoring methods throw `ArgumentNullException` for a null argument, `FormatException` for a name that isn't a
valid content name, and `InvalidOperationException` for a name your mod has already used for the same kind of content.

A problem found while composing, such as a map over the game's size limit or a tileset with too many tiles, throws
`InvalidOperationException` naming the map and the reason; a base name the build lacks throws `KeyNotFoundException`.
Either way, the game doesn't start. Problems that don't stop composition are listed in
[`MapComposition.Warnings`](MapComposer.md#mapcompositionwarnings).

### `GameMaps.Composition`

```csharp
public MapComposition? Composition { get; }
```

What composing the mods' maps did: the IDs and addresses it gave, the base maps patched and removed, the warnings and
the conflicts. It's `null` until the game has started, and stays `null` if no mod declared any maps.

Read-only.

### `GameMaps.LastComposition`

```csharp
public static MapComposition? LastComposition { get; }
```

The same as [`Composition`](#gamemapscomposition), without a game of your own: for the host, which lists the mods'
clashes in the launcher. It's `null` until the game has started, and stays `null` if no mod declared any maps.

Read-only.

### `GameMaps.Add(string, Action<MapBuilder>)`

```csharp
public ContentKey Add(string name, Action<MapBuilder> build)
```

Adds a map, keyed `your-mod-id:name`, with a layout of its own unless it shares one.

`build` runs straight away, while your mod loads, to describe the map. The map's `MapId` is given as the game starts.
It's the same in every session of a save, and from then on the map is in [`All`](#gamemapsall).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The map's name within your mod. |
| `build` | `Action<MapBuilder>` | Describes the map. See [`MapBuilder`](MapBuilder.md#mapbuilder). |

**Returns:** the map's key, for warps, connections and encounters (`ContentRef.Added(key)`).

**Warnings.** Throws `ArgumentNullException` if `build` is null, plus the exceptions under [`GameMaps`](#gamemaps).

**Example:**

```csharp
var house = game.Maps.Add("house", map => map
    .Size(8, 6)
    .Tilesets("gTileset_Building", "gTileset_GenericBuilding")
    .Fill(1)
    .Type("MAP_TYPE_INDOOR")
    .Music("MUS_LITTLEROOT")
    .Warp(3, 5, "MAP_LITTLEROOT_TOWN", 0)
    .Npc(1, "OBJ_EVENT_GFX_WOMAN_1", 4, 2, "my-mod:greeting"));
```

### `GameMaps.Patch(ContentRef, Action<MapPatch>)`

```csharp
public void Patch(ContentRef baseMap, Action<MapPatch> patch)
```

Changes a base map's events, connections or map scripts.

If another mod changed the same part (the same warp, object, side or script), the change of the mod higher in the
[load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) is kept, and the conflict is recorded in
[`MapComposition.Conflicts`](MapComposer.md#mapcompositionconflicts).

| Parameter | Type | Meaning |
|---|---|---|
| `baseMap` | `ContentRef` | The base map, such as `"MAP_LITTLEROOT_TOWN"`. |
| `patch` | `Action<MapPatch>` | Describes the changes. See [`MapPatch`](MapBuilder.md#mappatch). |

**Warnings.** Throws `ArgumentNullException` if `patch` is null, plus the exceptions under [`GameMaps`](#gamemaps).

**Example:**

```csharp
// Littleroot Town's first door now leads into this mod's house.
game.Maps.Patch("MAP_LITTLEROOT_TOWN", patch => patch.ReplaceWarp(0, ContentRef.Added(house), 0));
```

### `GameMaps.Remove(ContentRef)`

```csharp
public void Remove(ContentRef baseMap)
```

Removes a base map from the game. A removed map leaves [`All`](#gamemapsall) and can't be teleported to.

| Parameter | Type | Meaning |
|---|---|---|
| `baseMap` | `ContentRef` | The base map. |

**Warnings.** Composition refuses the removal, naming each reference, while any warp, connection, heal location or Fly
destination still leads to the map. Patch those first. The base game's scripts aren't scanned: one that warps to the
map still reaches its unchanged data. A mod can't remove an added map; it simply doesn't add it.

### `GameMaps.AddTileset(string, bool, Action<TilesetBuilder>)`

```csharp
public ContentKey AddTileset(string name, bool secondary, Action<TilesetBuilder> build)
```

Adds a tileset, keyed `your-mod-id:name`. Maps of any mod can draw with it by that key.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The tileset's name within your mod. |
| `secondary` | `bool` | Whether it's a secondary tileset rather than a primary one. |
| `build` | `Action<TilesetBuilder>` | Describes the tileset. See [`TilesetBuilder`](GraphicsBuilders.md#tilesetbuilder). |

**Returns:** the tileset's key.

**Warnings.** Throws `InvalidOperationException` if the same key is added twice. The tileset itself is checked
against the build's limits when the game starts.

### `GameMaps.AddObjectGraphics(string, Action<ObjectGraphicsBuilder>)`

```csharp
public ContentKey AddObjectGraphics(string name, Action<ObjectGraphicsBuilder> build)
```

Adds object-event graphics, keyed `your-mod-id:name`. Map objects and scripts show them by that key.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The graphics' name within your mod. |
| `build` | `Action<ObjectGraphicsBuilder>` | Describes them. See [`ObjectGraphicsBuilder`](GraphicsBuilders.md#objectgraphicsbuilder). |

**Returns:** the graphics' key.

### `GameMaps.AddObjectPalette(string, ModKey)`

```csharp
public ContentKey AddObjectPalette(string name, ModKey palette)
```

Adds a 16-colour object-event palette from a resource: a `gba-palette`, or a PNG's palette. Its ID is its palette tag.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The palette's name within your mod. |
| `palette` | `ModKey` | The palette's resource key. |

**Returns:** the palette's key, for [`ObjectGraphicsBuilder.Palette`](GraphicsBuilders.md#objectgraphicsbuilderpalettecontentref).

**Warnings.** The resource is resolved when content is composed, and a problem then stops the game from starting. If
it doesn't come out at 16 colours, that throws `InvalidOperationException`. The resource store's own errors come
through as they are: `KeyNotFoundException` if nothing is registered for the key, `NotSupportedException` if nothing
converts its format to a palette, and the converter's error, such as `InvalidDataException` for a bad PNG.

### `GameMaps.AddObjectPalette(string, ushort[])`

```csharp
public ContentKey AddObjectPalette(string name, ushort[] colours)
```

Adds an object-event palette from 16 colours given directly, as 15-bit BGR values.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The palette's name within your mod. |
| `colours` | `ushort[]` | The 16 colours. |

**Returns:** the palette's key.

**Warnings.** Throws `ArgumentException` unless there are exactly 16 colours, and `ArgumentNullException` if
`colours` is null.

### `GameMaps.AddSection(string, MapSectionDefinition)`

```csharp
public ContentKey AddSection(string name, MapSectionDefinition section)
```

Adds a region map section: a location, with its name, the region and region map it's drawn on and where, its popup
theme, and its Fly data. Maps join it with [`MapBuilder.Section`](MapBuilder.md#mapbuildersectioncontentref).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The section's name within your mod. |
| `section` | `MapSectionDefinition` | What the section is. |

**Returns:** the section's key.

**Warnings.** The region, region map and visited flag are resolved by name when content is composed. A name the build
doesn't have throws `KeyNotFoundException` then, and the game doesn't start.

### `GameMaps.AddHealLocation(string, HealLocationDefinition)`

```csharp
public ContentKey AddHealLocation(string name, HealLocationDefinition heal)
```

Adds a heal location. It's where Fly lands, for a section whose
[`FlyHealLocation`](#mapsectiondefinitionflyheallocation) names it, and where `setrespawn` and blacking out return the
player. With a [`HealerLocalId`](#heallocationdefinitionhealerlocalid), blacking out puts the player before the healer,
at the respawn fields; without one, it puts them at (`Map`, `X`, `Y`).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The heal location's name within your mod. |
| `heal` | `HealLocationDefinition` | Where it is. |

**Returns:** the heal location's key.

### `GameMaps.Import(PorymapImport, Action<MapBuilder>?)`

```csharp
public ContentKey Import(PorymapImport import, Action<MapBuilder>? configure = null)
```

Adds a map from Porymap's files: the decomp's own `map.json`, plus its entry in `layouts.json` with the border and
block data files. The map is registered exactly as [`Add`](#gamemapsaddstring-actionmapbuilder) registers one. The
files are read straight away, while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `import` | `PorymapImport` | Which files, and how to read them. See [`PorymapImport`](PorymapImport.md#porymapimport). |
| `configure` | `Action<MapBuilder>?` | Runs after the files are applied, to change or add to the map. |

**Returns:** the map's key.

**Default:** `configure` is `null`.

**Warnings.** Throws `ArgumentNullException` if `import` is null, `JsonException` for a file that isn't valid JSON,
the exceptions [`PorymapImport`](PorymapImport.md#porymapimport) lists for JSON it doesn't take, and the file system's
own exceptions for a file it can't read.

### `GameMaps.All`

```csharp
public IReadOnlyList<MapInfo> All { get; }
```

Every map of the running game: the base maps in ID order, then the added maps in ID order. Removed base maps aren't
listed, and added maps appear once the game has started.

Read-only.

### `GameMaps[MapId]`

```csharp
public MapInfo this[MapId id] { get; }
```

A map by ID.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `MapId` | The map's ID. |

Read-only.

**Warnings.** Throws `KeyNotFoundException` if no map has this ID, or the map was removed.

### `GameMaps.TryGet(MapId, MapInfo?)`

```csharp
public bool TryGet(MapId id, out MapInfo? map)
```

A map by ID, if there is one.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `MapId` | The map's ID. |
| `map` | `MapInfo?` | The map, or `null`. |

**Returns:** `true` if there's a map by that ID that hasn't been removed. `MAP_UNDEFINED` isn't a map.

### `GameMaps.TryFind(string, MapInfo?)`

```csharp
public bool TryFind(string nameOrKey, out MapInfo? map)
```

A map by its `MAP_` name or its key, if there is one.

| Parameter | Type | Meaning |
|---|---|---|
| `nameOrKey` | `string` | A `MAP_` name, or an added map's key (`mod-id:name`). |
| `map` | `MapInfo?` | The map, or `null`. |

**Returns:** `true` if there's such a map. A key is found only once the game has started.

### `GameMaps.Current`

```csharp
public MapInfo Current { get; }
```

The map the player is on.

Read-only.

**Warnings.** Throws `KeyNotFoundException` if the player's location isn't a known map.

### `GameMaps.ReferencesTo(MapId)`

```csharp
public IReadOnlyList<MapReference> ReferencesTo(MapId map)
```

Every warp, connection, heal location and Fly destination that leads to a map.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. |

**Returns:** the references. See [`MapReference`](MapComposer.md#mapreference).

**Warnings.** Throws `InvalidOperationException` before the maps are composed, as the game starts, and also after
that if no mod declared any maps. Throws `NotSupportedException` on a build without map content.

### `GameMaps.Check(MapId, MapArrival?, bool?, GuestContext?)`

```csharp
public TeleportResult Check(MapId map, MapArrival? arrival = null, bool? surfing = null, GuestContext? context = null)
```

Works out where an arrival puts the player on a map, or why it can't, without teleporting.

The default arrival is the map's [`MapBuilder.DefaultArrival`](MapBuilder.md#mapbuilderdefaultarrivalint-int) if it
has one, otherwise its first warp, otherwise its middle. An arrival is refused if the map doesn't exist or was
removed, if it names a warp the map doesn't have, if it's outside the map, past the
coordinates the game's warp setter takes (`SetWarpDestination` takes signed bytes, so 0 to 127), on an impassable
block, or on water while the player isn't surfing.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. |
| `arrival` | `MapArrival?` | Where on it. |
| `surfing` | `bool?` | Whether to treat the player as surfing. |
| `context` | `GuestContext?` | The game thread's context, needed for the water check. |

**Returns:** the arrival, accepted or refused with the reason.

**Default:** `arrival` is the map's default arrival. `surfing` is whether the player is surfing now. Without a
`context`, water isn't checked, because the check calls the game's own `MetatileBehavior_IsSurfableWaterOrUnderwater`.

### `GameMaps.Teleport(GuestContext, MapId, MapArrival?)`

```csharp
public TeleportResult Teleport(GuestContext context, MapId map, MapArrival? arrival = null)
```

Warps the player to a map through the game's own warp, `SetWarpDestination` then `DoWarp`. Music, fades, weather and
the map's scripts behave as they do for any warp, whether or not the maps are next to each other. It also calls
`ResetInitialPlayerAvatarState`, so the player arrives on foot, unless the game switches them to surfing.

It works only at an idle field boundary: not while a script, menu, battle or warp is running. Call it from
[`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext), or use
[`TeleportAtFieldBoundary`](#gamemapsteleportatfieldboundarymapid-maparrival-actionteleportresult), which does that.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `map` | `MapId` | The map. |
| `arrival` | `MapArrival?` | Where on it. |

**Returns:** the checked arrival. If the field isn't idle, or the arrival isn't valid, nothing happens and the result
is refused, with the reason.

**Default:** `arrival` is the map's default arrival.

**Warnings.** Throws `ArgumentNullException` if `context` is null.

### `GameMaps.TeleportAtFieldBoundary(MapId, MapArrival?, Action<TeleportResult>?)`

```csharp
public void TeleportAtFieldBoundary(MapId map, MapArrival? arrival = null, Action<TeleportResult>? done = null)
```

[`Teleport`](#gamemapsteleportguestcontext-mapid-maparrival) at the next idle field boundary.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. |
| `arrival` | `MapArrival?` | Where on it. |
| `done` | `Action<TeleportResult>?` | Gets the result. |

**Default:** `arrival` is the map's default arrival, and `done` is `null`.

**Warnings.** Throws what [`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext)
throws.

**Example:**

```csharp
game.Maps.TeleportAtFieldBoundary(game.Ids.Maps["MAP_PETALBURG_CITY"], MapArrival.At(10, 8),
    result => mod.Log.Info(result.Accepted ? "warped" : $"refused: {result.Reason}"));
```

## `HealLocationDefinition`

```csharp
public sealed record HealLocationDefinition
```

A heal location a mod adds with [`GameMaps.AddHealLocation`](#gamemapsaddheallocationstring-heallocationdefinition).

### `HealLocationDefinition.Map`

```csharp
public required ContentRef Map { get; init; }
```

The map that Fly and blacking out arrive on.

Set when the object is created (`init`), read-only after that.

### `HealLocationDefinition.X`

```csharp
public required int X { get; init; }
```

The arrival x coordinate.

Set when the object is created (`init`), read-only after that.

### `HealLocationDefinition.Y`

```csharp
public required int Y { get; init; }
```

The arrival y coordinate.

Set when the object is created (`init`), read-only after that.

### `HealLocationDefinition.RespawnMap`

```csharp
public ContentRef? RespawnMap { get; init; }
```

Where blacking out returns the player, the healer's map, if that isn't [`Map`](#heallocationdefinitionmap). It's used
only when [`HealerLocalId`](#heallocationdefinitionhealerlocalid) isn't 0.

Set when the object is created (`init`), read-only after that.

**Default:** `null`, which is `Map`.

### `HealLocationDefinition.HealerLocalId`

```csharp
public int HealerLocalId { get; init; }
```

The healer's local ID on the respawn map.

Set when the object is created (`init`), read-only after that.

**Default:** 0 (`LOCALID_NONE`), for no healer. Blacking out then returns the player to (`Map`, `X`, `Y`), and the
respawn fields are ignored.

### `HealLocationDefinition.RespawnX`

```csharp
public int? RespawnX { get; init; }
```

Where the player stands after blacking out, if that isn't (`X`, `Y`). It's used only when `HealerLocalId` isn't 0.

Set when the object is created (`init`), read-only after that.

**Default:** `null`, which is `X`.

### `HealLocationDefinition.RespawnY`

```csharp
public int? RespawnY { get; init; }
```

Where the player stands after blacking out. It's used only when `HealerLocalId` isn't 0.

Set when the object is created (`init`), read-only after that.

**Default:** `null`, which is `Y`.

## `MapInfo`

```csharp
public sealed class MapInfo
```

One map of the running game, base or added, and the facts of its header and layout. Every property reads the game's
own data at the moment you ask: a base map's header in ROM, with any patches mods made, or an added map's in native
memory.

### `MapInfo.Id`

```csharp
public MapId Id { get; }
```

The map's 32-bit identity: `group << 8 | num` for a base map, `FIRST_ADDED_MAP` and up for an added one.

Read-only.

### `MapInfo.Name`

```csharp
public string? Name { get; }
```

A base map's `MAP_` name, or `null` for an added map.

Read-only.

### `MapInfo.Key`

```csharp
public ContentKey? Key { get; }
```

An added map's key, `mod-id:name`, or `null` for a base map.

Read-only.

### `MapInfo.IsAdded`

```csharp
public bool IsAdded { get; }
```

Whether a mod added the map.

Read-only.

### `MapInfo.Owner`

```csharp
public string? Owner { get; }
```

The ID of the mod that added the map, or `null` for a base map.

Read-only.

### `MapInfo.HeaderAddress`

```csharp
public uint HeaderAddress { get; }
```

Where the map's header, a `struct MapHeader`, is.

Read-only.

### `MapInfo.MapType`

```csharp
public int MapType { get; }
```

The kind of map, a `MAP_TYPE_` value.

Read-only.

### `MapInfo.MapTypeName`

```csharp
public string? MapTypeName { get; }
```

The name of [`MapType`](#mapinfomaptype), or `null` if the build has none for it.

Read-only.

### `MapInfo.Music`

```csharp
public int Music { get; }
```

The map's music, a `MUS_` value.

Read-only.

### `MapInfo.Weather`

```csharp
public int Weather { get; }
```

The map's weather, a `WEATHER_` value.

Read-only.

### `MapInfo.RegionMapSection`

```csharp
public uint RegionMapSection { get; }
```

The map's region map section: a `MAPSEC_` value, or `FIRST_ADDED_MAPSEC` and up for a section a mod added.

Read-only.

### `MapInfo.RegionMapSectionName`

```csharp
public string? RegionMapSectionName { get; }
```

The section's name as the game shows it, or `null` for a section without one. Without a text encoding for the build,
it's the name's bytes in hex.

Read-only.

### `MapInfo.LayoutId`

```csharp
public uint LayoutId { get; }
```

The map's layout ID: a `LAYOUT_` value, or `FIRST_ADDED_LAYOUT` and up.

Read-only.

### `MapInfo.LayoutAddress`

```csharp
public uint LayoutAddress { get; }
```

Where the map's layout, a `struct MapLayout`, is.

Read-only.

### `MapInfo.Width`

```csharp
public int Width { get; }
```

The map's width, in metatiles.

Read-only.

### `MapInfo.Height`

```csharp
public int Height { get; }
```

The map's height, in metatiles.

Read-only.

### `MapInfo.PrimaryTileset`

```csharp
public uint PrimaryTileset { get; }
```

Where the layout's primary tileset is.

Read-only.

### `MapInfo.SecondaryTileset`

```csharp
public uint SecondaryTileset { get; }
```

Where the layout's secondary tileset is.

Read-only.

### `MapInfo.IsFrlg`

```csharp
public bool IsFrlg { get; }
```

Whether the layout uses FRLG's split between primary and secondary tilesets.

Read-only.

### `MapInfo.AllowCycling`

```csharp
public bool AllowCycling { get; }
```

Whether the player may ride a bike here.

Read-only.

### `MapInfo.AllowEscaping`

```csharp
public bool AllowEscaping { get; }
```

Whether Escape Rope and Dig work here.

Read-only.

### `MapInfo.AllowRunning`

```csharp
public bool AllowRunning { get; }
```

Whether the player may run here.

Read-only.

### `MapInfo.ShowMapName`

```csharp
public bool ShowMapName { get; }
```

Whether the game shows the map's name on entering it.

Read-only.

### `MapInfo.WarpCount`

```csharp
public int WarpCount { get; }
```

How many warp events the map has.

Read-only.

### `MapInfo.ToString()`

```csharp
public override string ToString()
```

The map, for logs.

**Returns:** its key, name or ID, followed by its ID in hex.

## `MapSectionDefinition`

```csharp
public sealed record MapSectionDefinition
```

A region map section a mod adds with [`GameMaps.AddSection`](#gamemapsaddsectionstring-mapsectiondefinition).

**Example:**

```csharp
var grove = game.Maps.AddSection("grove", new MapSectionDefinition
{
    Name = "MOSSY GROVE",
    X = 4, Y = 9, Width = 1, Height = 1,
    VisitedFlag = "FLAG_UNUSED_0x020",
    FlyMap = ContentRef.Added(groveMap),
});
```

### `MapSectionDefinition.Name`

```csharp
public required string Name { get; init; }
```

The name that the map popup, the summary screen and the region map show.

Set when the object is created (`init`), read-only after that.

### `MapSectionDefinition.Region`

```csharp
public string Region { get; init; }
```

The region, a `REGION_` name.

Set when the object is created (`init`), read-only after that.

**Default:** `REGION_HOENN`.

### `MapSectionDefinition.RegionMap`

```csharp
public string RegionMap { get; init; }
```

The region map image the section is drawn on, a `REGION_MAP_` name.

Set when the object is created (`init`), read-only after that.

**Default:** `REGION_MAP_HOENN`.

### `MapSectionDefinition.X`

```csharp
public int X { get; init; }
```

The section's cell on the region map, x.

Set when the object is created (`init`), read-only after that.

### `MapSectionDefinition.Y`

```csharp
public int Y { get; init; }
```

The section's cell on the region map, y.

Set when the object is created (`init`), read-only after that.

### `MapSectionDefinition.Width`

```csharp
public int Width { get; init; }
```

How many cells wide the section is. 0 means it isn't on the region map, though it can still be a Fly destination for
scripts.

Set when the object is created (`init`), read-only after that.

**Default:** 0.

### `MapSectionDefinition.Height`

```csharp
public int Height { get; init; }
```

How many cells high the section is.

Set when the object is created (`init`), read-only after that.

### `MapSectionDefinition.PopupTheme`

```csharp
public int PopupTheme { get; init; }
```

The map name popup's theme, a `MAPPOPUP_THEME_` value.

Set when the object is created (`init`), read-only after that.

**Default:** 0, wood.

### `MapSectionDefinition.VisitedFlag`

```csharp
public string? VisitedFlag { get; init; }
```

A `FLAG_` name that makes the section a Fly destination once it's set, or `null` for none.

Set when the object is created (`init`), read-only after that.

### `MapSectionDefinition.FlyHealLocation`

```csharp
public ContentRef? FlyHealLocation { get; init; }
```

Where Fly lands: a heal location, base or added. When it's `null`, Fly lands in the middle of
[`FlyMap`](#mapsectiondefinitionflymap). The game's `SetFlyDestination` warps there with no warp and no coordinates,
so the map's default arrival isn't used.

Set when the object is created (`init`), read-only after that.

### `MapSectionDefinition.FlyMap`

```csharp
public ContentRef? FlyMap { get; init; }
```

The map Fly lands on, in its middle, when no heal location is given.

Set when the object is created (`init`), read-only after that.

## `TeleportResult`

```csharp
public sealed record TeleportResult
```

What [`GameMaps.Teleport`](#gamemapsteleportguestcontext-mapid-maparrival) or
[`Check`](#gamemapscheckmapid-maparrival-bool-guestcontext) found: whether the warp happened (or would), and where to,
or why not.

### `TeleportResult(bool, MapId, int, int, int, string?)`

```csharp
public TeleportResult(bool Accepted, MapId Map, int X, int Y, int WarpId, string? Reason)
```

Describes the result. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Accepted` | `bool` | Whether the warp started, or would. |
| `Map` | `MapId` | The map. |
| `X` | `int` | The arrival x coordinate. |
| `Y` | `int` | The arrival y coordinate. |
| `WarpId` | `int` | The warp arrived on, or −1. |
| `Reason` | `string?` | Why it was refused, or `null`. |

### `TeleportResult.Accepted`

```csharp
public bool Accepted { get; init; }
```

Whether the game's warp started (for `Teleport`) or would be valid (for `Check`).

Set when the object is created (`init`), read-only after that.

### `TeleportResult.Map`

```csharp
public MapId Map { get; init; }
```

The map.

Set when the object is created (`init`), read-only after that.

### `TeleportResult.X`

```csharp
public int X { get; init; }
```

The arrival x coordinate, or −1 when it couldn't be worked out.

Set when the object is created (`init`), read-only after that.

### `TeleportResult.Y`

```csharp
public int Y { get; init; }
```

The arrival y coordinate, or −1 when it couldn't be worked out.

Set when the object is created (`init`), read-only after that.

### `TeleportResult.WarpId`

```csharp
public int WarpId { get; init; }
```

The warp the player arrives on, or −1 for an arrival at coordinates. It's also −1 for an added map's default
arrival, even when that is its first warp, and for a refusal because the field isn't idle. A refused warp arrival
gives the warp ID asked for.

Set when the object is created (`init`), read-only after that.

### `TeleportResult.Reason`

```csharp
public string? Reason { get; init; }
```

Why the arrival was refused, or `null` when it was accepted.

Set when the object is created (`init`), read-only after that.
