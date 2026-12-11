# MapComposer.cs

Source: `src/EmeraldExpansion.Sdk/Maps/MapComposer.cs`. Namespace: `EmeraldExpansion.Sdk.Maps`.

What the SDK reports after building the game's structures from mods' maps as the game starts. Read it from
[`GameMaps.Composition`](GameMaps.md#gamemapscomposition) and
[`GameMaps.ReferencesTo`](GameMaps.md#gamemapsreferencestomapid).

## `MapComposition`

```csharp
public sealed class MapComposition
```

What composing the mods' maps did.

### `MapComposition.Maps`

```csharp
public required IReadOnlyDictionary<ContentKey, MapId> Maps { get; init; }
```

Every added map's ID, by key.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Headers`

```csharp
public required IReadOnlyDictionary<uint, uint> Headers { get; init; }
```

The address of every added map's header in native memory, by map ID.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Layouts`

```csharp
public required IReadOnlyDictionary<uint, uint> Layouts { get; init; }
```

Every added layout's address, by layout ID.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Tilesets`

```csharp
public required IReadOnlyDictionary<ContentKey, uint> Tilesets { get; init; }
```

Every added tileset's address, by key.

Set when the object is created (`init`), read-only after that.

### `MapComposition.ObjectGraphics`

```csharp
public required IReadOnlyDictionary<ContentKey, uint> ObjectGraphics { get; init; }
```

Every added object-event graphics' ID, by key.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Patched`

```csharp
public required IReadOnlySet<uint> Patched { get; init; }
```

The IDs of the base maps that mods patched.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Removed`

```csharp
public required IReadOnlySet<uint> Removed { get; init; }
```

The IDs of the base maps that mods removed.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Arrivals`

```csharp
public required IReadOnlyDictionary<uint, (int X, int Y)> Arrivals { get; init; }
```

Where each added map's default arrival is, by map ID. Every added map has one: its
[`MapBuilder.DefaultArrival`](MapBuilder.md#mapbuilderdefaultarrivalint-int) if it set one, otherwise its first warp,
otherwise the middle of its layout.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Warnings`

```csharp
public required IReadOnlyList<MapWarning> Warnings { get; init; }
```

Problems that didn't stop composition.

Set when the object is created (`init`), read-only after that.

### `MapComposition.Conflicts`

```csharp
public required IReadOnlyList<MapConflict> Conflicts { get; init; }
```

Changes to base maps that were refused because a mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order)
changed the same part.

Set when the object is created (`init`), read-only after that.

## `MapConflict`

```csharp
public sealed record MapConflict
```

A part of a base map that two mods changed. The change of the mod higher in the load order is kept.

### `MapConflict(string, string, string, string)`

```csharp
public MapConflict(string Map, string Part, string Kept, string Refused)
```

Describes a conflict. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Map` | `string` | The map. |
| `Part` | `string` | The part both mods changed. |
| `Kept` | `string` | The mod whose change was kept. |
| `Refused` | `string` | The mod whose change was refused. |

### `MapConflict.Map`

```csharp
public string Map { get; init; }
```

The map both mods changed.

Set when the object is created (`init`), read-only after that.

### `MapConflict.Part`

```csharp
public string Part { get; init; }
```

The part of the map both mods changed: a warp, an object, a side or a script.

Set when the object is created (`init`), read-only after that.

### `MapConflict.Kept`

```csharp
public string Kept { get; init; }
```

The mod whose change was kept.

Set when the object is created (`init`), read-only after that.

### `MapConflict.Refused`

```csharp
public string Refused { get; init; }
```

The mod whose change was refused.

Set when the object is created (`init`), read-only after that.

## `MapReference`

```csharp
public sealed record MapReference
```

A place that leads to a map: a warp, a connection, a heal location or a Fly destination.

### `MapReference(string, string, string)`

```csharp
public MapReference(string From, string Kind, string Detail)
```

Describes a reference. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `From` | `string` | The map, section or heal location the reference is in. |
| `Kind` | `string` | What sort of reference it is. |
| `Detail` | `string` | Which one, as under [`Detail`](#mapreferencedetail). |

### `MapReference.From`

```csharp
public string From { get; init; }
```

The map, section or heal location the reference is in.

Set when the object is created (`init`), read-only after that.

### `MapReference.Kind`

```csharp
public string Kind { get; init; }
```

What sort of reference it is: `warp`, `connection`, `heal location` or `fly destination`.

Set when the object is created (`init`), read-only after that.

### `MapReference.Detail`

```csharp
public string Detail { get; init; }
```

Which one. For a warp, its index; for a connection, its side; for a base heal location, its ID. For a heal location or
section a mod added, it's the field that leads to the map: `location.mapId` or `respawnMap` for a heal location,
`flyMap` for a section.

Set when the object is created (`init`), read-only after that.

### `MapReference.ToString()`

```csharp
public override string ToString()
```

The reference, for messages.

**Returns:** `<kind> <detail> of <from>`.

## `MapWarning`

```csharp
public sealed record MapWarning
```

A map composition problem that isn't fatal, such as a seam between two connected maps with different primary
tilesets.

### `MapWarning(string, string)`

```csharp
public MapWarning(string Map, string Message)
```

Describes a warning. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Map` | `string` | The map, by key or name. |
| `Message` | `string` | What's wrong. |

### `MapWarning.Map`

```csharp
public string Map { get; init; }
```

The map, by key or name.

Set when the object is created (`init`), read-only after that.

### `MapWarning.Message`

```csharp
public string Message { get; init; }
```

What's wrong.

Set when the object is created (`init`), read-only after that.
