A mod can add maps, change the game's own, and move the player between them. Maps are content: you declare them while
your mod loads, through [`game.Maps`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemaps), and the SDK builds the game's map
structures from every mod's maps as the game starts.

## Add a map

Describe the map with a [`MapBuilder`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/MapBuilder.md#mapbuilder): its size, tilesets and blocks, its
music and type, and what's on it.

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

- **Layout:** `Size`, `Tilesets`, then the blocks, with `Fill`, `SetBlock` or `Blocks`, and a `Border`. A map can share
  another map's layout with `SharedLayout`.
- **Header:** `Music`, `Weather`, `Type`, `BattleScene`, `Section` for its region map section, and `Flags` for cycling,
  escaping, running and showing its name.
- **Events:** `Npc` and `Object` for objects, `Warp`, `Trigger` for a tile that runs a script when stepped on, `Sign`, and
  `Connect` for a map joined at an edge.
- **Map scripts:** `Script` for a single script, such as the one that runs as the map loads or when the player enters
  it, and `TableScript` for the tables the game checks each frame or on a warp in. See
  [event scripts](Event-scripts).

`Add` returns the map's key. Use it to point warps, connections and encounters at your map, with `ContentRef.Added`.
The map gets its `MapId` as the game starts, and keeps it in every session of the save.

## Import a map from Porymap

If you build maps in Porymap, import its files instead of describing the map in code:

```csharp
string root = Path.Combine(mod.CacheFolder, "porymap");
var grove = game.Maps.Import(new PorymapImport
{
    ProjectRoot = root,
    MapJson = Path.Combine(root, "data", "maps", "MossyGrove", "map.json"),
});
```

The import reads the decomp's own `map.json`, its layout's entry in `layouts.json`, and the border and block files.
Names in the files resolve like this:

- the map's own `MAP_` ID, and those of the other maps you list in `SiblingMaps`, to the maps your mod imports;
- a script label written `mod-id:name` to that mod's script;
- everything else, `MAPSEC_` names included, to the build's own values. To give an imported map a section your mod
  added, set it in the second argument, with `Section`.

[`PorymapImport`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/PorymapImport.md#porymapimport) has what's read and what's refused.

The import reads files from disk, not from your mod's package. A mod installed as a zip has no folder of its own, so
write the files somewhere first, such as your [`mod.CacheFolder`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modcachefolder), from
[`mod.ReadFile`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modreadfilestring), before importing. The optional second argument
changes or adds to the map after the files are read.

## Change one of the game's maps

[`Patch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapspatchcontentref-actionmappatch) changes a base map's
objects, warps, triggers, signs and connections, and its single map scripts, such as the load, transition and resume
scripts, and leaves the rest. It can't change the map's header, its blocks, or its each-frame and warp-into script
tables:

```csharp
// Littleroot Town's first door now leads into this mod's house
game.Maps.Patch("MAP_LITTLEROOT_TOWN", patch => patch.ReplaceWarp(0, ContentRef.Added(house), 0));
```

[`Remove`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsremovecontentref) takes a base map out. When two mods change the same
part of a map, the change of the mod higher in the [load order](Load-order) is kept and the composition logs a conflict, as for
other [content](Content#when-two-mods-change-the-same-row).

## Add what maps are made of

- **Tilesets:** [`AddTileset`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsaddtilesetstring-bool-actiontilesetbuilder).
- **Object graphics and palettes**, for NPCs that look like nothing in the game:
  [`AddObjectGraphics`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsaddobjectgraphicsstring-actionobjectgraphicsbuilder) and
  [`AddObjectPalette`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsaddobjectpalettestring-modkey).
- **Region map sections:** [`AddSection`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsaddsectionstring-mapsectiondefinition),
  with the name the map shows and where it sits on the region map. See also [regions](Regions).
- **Heal locations**, where the player goes after whiting out:
  [`AddHealLocation`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsaddheallocationstring-heallocationdefinition).

## Find out what was built

As the game starts, the SDK composes every mod's maps, and stops the start if one can't be built, such as a map over the
game's size limit, naming the map and the reason. Once the game is running:

- [`Composition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapscomposition) has the IDs each map got, the base maps patched
  and removed, the conflicts, and the warnings that didn't stop the start.
- [`ReferencesTo`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsreferencestomapid) lists every warp, connection, heal location and
  Fly destination that leads to a map.
- [`All`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsall), [`TryFind`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapstryfindstring-mapinfo)
  and [`Current`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapscurrent) describe the maps, base and added, and the one the
  player is on.

## Move the player

[`TeleportAtFieldBoundary`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapsteleportatfieldboundarymapid-maparrival-actionteleportresult)
warps the player through the game's own warp, the next time the field is idle, after checking the arrival is somewhere
the player can stand:

```csharp
game.Maps.TeleportAtFieldBoundary(game.Ids.Maps["MAP_PETALBURG_CITY"], MapArrival.At(10, 8),
    result => mod.Log.Info(result.Accepted ? "Warped." : $"Refused: {result.Reason}"));
```

[`Check`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapscheckmapid-maparrival-bool-guestcontext) answers the same question
without moving anyone.

Declare maps in `Load`. After the game has started, every declaration throws.
