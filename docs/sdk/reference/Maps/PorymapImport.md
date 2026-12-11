# PorymapImport.cs

Source: `src/EmeraldExpansion.Sdk/Maps/PorymapImport.cs`. Namespace: `EmeraldExpansion.Sdk.Maps`.

Adding a map from Porymap's files. Pass one to [`GameMaps.Import`](GameMaps.md#gamemapsimportporymapimport-actionmapbuilder).

## `PorymapImport`

```csharp
public sealed record PorymapImport
```

A map in Porymap's files, which are the decomp's own formats.

**What's read.** From the `map.json`: `id`, `name` (the map's name within your mod, unless
[`Name`](#porymapimportname) gives one), `layout`, `music`, `region_map_section`, `weather`, `map_type`, the flags
(`allow_cycling`, `allow_escaping`, `allow_running`, `show_map_name`, and `requires_flash`, which makes the map a
cave), `battle_scene`, `floor_number`, `connections`, `object_events`, `warp_events`, `coord_events` and `bg_events`.
From the layout's entry in `layouts.json`: `width`, `height`, the tilesets, `border_width` and `border_height` (2×2 if
missing), `layout_version` (`firered` means the FRLG split), and the border and block data files, whose paths are
relative to [`ProjectRoot`](#porymapimportprojectroot).

Objects' `local_id` isn't read: objects get local IDs 1, 2, 3 and so on, in the order the file lists them. An object
with no script imports with no script.

**How references resolve.** `MAP_`, `LAYOUT_`, `MAPSEC_` and the other names resolve to the build's values. The `MAP_`
IDs of other maps the same mod imports resolve to their keys ([`SiblingMaps`](#porymapimportsiblingmaps)). Script
labels resolve to the mod's scripts of that name, or to the game's own scripts.

**What's refused.** These throw `InvalidDataException` naming the `map.json`:

- an object whose `type` is given and isn't `object` (a clone, say);
- a coordinate event that isn't a trigger, or a background event that isn't a sign;
- a trigger or sign with no script;
- a missing text field, such as `music` or a connection's `map`;
- a connection direction other than `up`, `down`, `left`, `right`, `dive` and `emerge`;
- a layout that isn't in `layouts.json`;
- a border or block data file of the wrong size.

Other fields are lenient. A missing number is 0, and a missing flag takes the game's usual value. A value that isn't a
number throws `InvalidDataException` without the file's name. A `layouts.json` with no `layouts` array, or a
connection with no `offset`, throws `KeyNotFoundException`.

**Warnings.** All the paths are file system paths, read with the ordinary file APIs, not the mod's own resources.

**Example:**

```csharp
string root = Path.Combine(modFolder, "porymap");
game.Maps.Import(new PorymapImport
{
    ProjectRoot = root,
    MapJson = Path.Combine(root, "data", "maps", "MossyGrove", "map.json"),
});
```

`modFolder` stands for wherever the mod keeps its files on disk.

### `PorymapImport.ProjectRoot`

```csharp
public required string ProjectRoot { get; init; }
```

The project folder that the layout's file paths are relative to: the folder that holds `data/`.

Set when the object is created (`init`), read-only after that.

### `PorymapImport.MapJson`

```csharp
public required string MapJson { get; init; }
```

The path of the map's `map.json`.

Set when the object is created (`init`), read-only after that.

### `PorymapImport.LayoutsJson`

```csharp
public string? LayoutsJson { get; init; }
```

The path of the `layouts.json` with the map's layout.

Set when the object is created (`init`), read-only after that.

**Default:** `null`, which is `data/layouts/layouts.json` under `ProjectRoot`.

### `PorymapImport.Name`

```csharp
public string? Name { get; init; }
```

The name the added map is keyed by.

Set when the object is created (`init`), read-only after that.

**Default:** `null`, which takes the `map.json`'s `name` in lower case with hyphens: `MossyGrove` becomes `mossy-grove`.

### `PorymapImport.ShareBaseLayouts`

```csharp
public bool ShareBaseLayouts { get; init; }
```

Whether a layout the build already has (a `LAYOUT_` name it knows) is shared rather than read from the files. With
`false`, the files are read even for a base layout's name, so an edited copy of a base map imports with its own layout.

Set when the object is created (`init`), read-only after that.

**Default:** `false`.

### `PorymapImport.SiblingMaps`

```csharp
public IReadOnlyDictionary<string, string> SiblingMaps { get; init; }
```

The `MAP_` IDs of other maps this mod imports, by the key name each was imported as. A warp or connection that names
one of those IDs then leads to the added map, not to a base map.

Set when the object is created (`init`), read-only after that.

**Default:** empty.
