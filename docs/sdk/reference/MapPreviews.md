# MapPreviews.cs

Source: `src/EmeraldExpansion.Sdk/MapPreviews.cs`. Namespace: `EmeraldExpansion.Sdk`.

Map previews: the full-screen picture of a place, with its name, that the game can show as the player arrives. Mods
can give a region map section a preview of its own, and show a preview on request. Get it from
[`ExpansionGame.MapPreviews`](#expansiongamemappreviews).

### `ExpansionGame.MapPreviews`

```csharp
public GameMapPreviews MapPreviews { get; }
```

Map preview registrations and requests. See [`GameMapPreviews`](#gamemappreviews).

Read-only.

**Warnings.** Getting it checks [`GameMapPreviews.Requirements`](#gamemappreviewsrequirements), until a check passes,
and throws `InvalidOperationException` naming whatever the build lacks.

## `GameMapPreviews`

```csharp
public sealed class GameMapPreviews
```

Map previews, through the game's own preview screen, windows, palettes and task cleanup.

When the game wants a section's preview, either as the player arrives or for a request, it first asks
`ADMG_GetRegisteredMapPreview`, which the SDK answers from the registrations of every mod, and only then looks in its
own table. So a registration also changes the preview the game shows by itself as the player enters that section.

**Example:**

```csharp
// While the mod loads: give Petalburg City one of the game's own previews, shown for 2 seconds
uint petalburg = (uint)game.Ids.Tables["mapSections"]["MAPSEC_PETALBURG_CITY"];
game.MapPreviews.Register(petalburg, new MapPreviewDefinition
{
    RetainedAsset = game.MapPreviews.RetainedAssets[0],
    DurationFrames = 120,
});
```

### `GameMapPreviews.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What map previews need from the build: `ADMG_GetRegisteredMapPreview`, `ADMG_GetRetainedMapPreview`,
`ADMG_RequestMapPreview` and `ADMG_IsMapPreviewActive`, `SetMainCallback2`, `CB2_ReturnToField` and
`UnlockPlayerFieldControls`, the members of `MapPreviewScreen` it writes, and the constants `MPS_TYPE_FADE_IN`,
`TIME_MORNING` to `TIME_NIGHT` and the `ADMG_MAP_PREVIEW_*` results. They're checked when you get
[`ExpansionGame.MapPreviews`](#expansiongamemappreviews).

Read-only.

### `GameMapPreviews.RetainedAssets`

```csharp
public IReadOnlyList<string> RetainedAssets { get; }
```

The names of the game's own preview screens, which [`MapPreviewDefinition.RetainedAsset`](#mappreviewdefinitionretainedasset)
can reuse. They come from the build's `mapPreviewAssets` name table, and the list is empty if the build has none.

Read-only.

### `GameMapPreviews.IsActive(GuestContext)`

```csharp
public bool IsActive(GuestContext context)
```

Whether a map preview is on screen right now, however it started: by the game itself, a script, or a mod.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` while a preview is showing.

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one.

### `GameMapPreviews.Register(uint, MapPreviewDefinition, MapPreviewTime)`

```csharp
public void Register(uint section, MapPreviewDefinition definition, MapPreviewTime time = Any)
```

Gives a region map section a preview, for one time of day or for any. Call it while your mod loads.

When the game looks the preview up, a registration for the exact time of day wins over one for `Any`, whatever the mods'
places in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order). Among registrations for the same section and time, from any
mod, the mod higher in the load order wins.

The SDK builds the game's preview record the first time the game asks for it: for a retained asset, a copy of the
game's own record, and for custom graphics, the tiles and tilemap LZ77-compressed and the palette as it is. Either way
the section, the fade-in type, the name setting, the duration and the visited flag come from the definition.

| Parameter | Type | Meaning |
|---|---|---|
| `section` | `uint` | The region map section, a `MAPSEC_*` value. |
| `definition` | `MapPreviewDefinition` | The preview. |
| `time` | `MapPreviewTime` | The time of day it's for. |

**Default:** `time` is `Any`.

**Warnings.** Throws:

- `ArgumentNullException` if `definition` is null, or its graphics have a null array;
- `InvalidOperationException` once the game has started;
- `ArgumentException` if the definition sets both or neither of `RetainedAsset` and `Graphics`, names a retained asset
  the build doesn't have, or gives a visited flag the build doesn't have, or if the graphics don't fit
  ([`MapPreviewGraphics`](#mappreviewgraphics));
- `ArgumentOutOfRangeException` for a `DurationFrames` above 32767, or a `time` that isn't a `MapPreviewTime`;
- `NotSupportedException` if the descriptor lacks a constant it needs.

A retained asset the game can't give back throws `InvalidOperationException` when the game first asks for the preview,
inside the hook, which stops the game and names your mod.

### `GameMapPreviews.Request(uint)`

```csharp
public MapPreviewRequest Request(uint section)
```

Shows a section's preview at the next idle field boundary, whether or not the game would show one by itself. The
preview is the registration that wins for the section, from any mod, or else the game's own.

When it finishes, the SDK gives the player control back and returns to the field. You can call it from any thread.

| Parameter | Type | Meaning |
|---|---|---|
| `section` | `uint` | The region map section. |

**Returns:** the request, `Queued`. See [`MapPreviewRequest`](#mappreviewrequest).

**Warnings.** An answer the SDK doesn't know marks the request `Faulted` inside the field boundary work, which is
blamed on your mod.

## `MapPreviewDefinition`

```csharp
public sealed record MapPreviewDefinition
```

A preview for [`GameMapPreviews.Register`](#gamemappreviewsregisteruint-mappreviewdefinition-mappreviewtime):
either one of the game's own screens, or graphics of your own, and how it's shown.

### `MapPreviewDefinition.RetainedAsset`

```csharp
public string? RetainedAsset { get; init; }
```

One of the game's own preview screens to reuse, by name; see
[`GameMapPreviews.RetainedAssets`](#gamemappreviewsretainedassets). Set either this or
[`Graphics`](#mappreviewdefinitiongraphics), not both.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `MapPreviewDefinition.Graphics`

```csharp
public MapPreviewGraphics? Graphics { get; init; }
```

Graphics of your own. Set either this or [`RetainedAsset`](#mappreviewdefinitionretainedasset), not both. The SDK
copies the arrays when you register.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `MapPreviewDefinition.ShowMapName`

```csharp
public bool ShowMapName { get; init; }
```

Whether the map's name is drawn over the preview. The name takes up some tile space, so custom graphics can use up to
450 tiles with it, or 512 without.

**Default:** `true`.

Set when the object is created (`init`), read-only after that.

### `MapPreviewDefinition.DurationFrames`

```csharp
public ushort DurationFrames { get; init; }
```

How many frames the preview stays up, 1 to 32767. With 0, the game's own durations apply: the build's
`MPS_DURATION_NO_FLAG` without a visited flag, `MPS_DURATION_LONG` the first time, and `MPS_DURATION_SHORT` after that.

**Default:** 40.

Set when the object is created (`init`), read-only after that.

### `MapPreviewDefinition.VisitedFlag`

```csharp
public ushort VisitedFlag { get; init; }
```

A flag of the build that marks the section visited: the game sets it the first time the preview shows. 0 means none,
and leaves every flag alone. This replaces a retained asset's own flag, so reusing a game screen with the default 0
drops its visited flag.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

## `MapPreviewGraphics`

```csharp
public sealed record MapPreviewGraphics
```

A preview's graphics, in the game's own formats.

### `MapPreviewGraphics(byte[], byte[], byte[], bool)`

```csharp
public MapPreviewGraphics(byte[] Tiles, byte[] Tilemap, byte[] Palette, bool UsesAllPalettes = false)
```

Describes the graphics.

| Parameter | Type | Meaning |
|---|---|---|
| `Tiles` | `byte[]` | 4bpp tiles. |
| `Tilemap` | `byte[]` | A 32×32 tilemap. |
| `Palette` | `byte[]` | The palettes, as 15-bit colours. |
| `UsesAllPalettes` | `bool` | Whether the preview uses all 16 palettes, or 3. |

**Default:** `UsesAllPalettes` is `false`.

### `MapPreviewGraphics.Tiles`

```csharp
public byte[] Tiles { get; init; }
```

The tiles, 4 bits per pixel, 32 bytes each: at least one, and up to 450 with the map name shown or 512 without.

Set when the object is created (`init`), read-only after that.

### `MapPreviewGraphics.Tilemap`

```csharp
public byte[] Tilemap { get; init; }
```

A 32×32 GBA tilemap, exactly 2,048 bytes. Every cell must name one of the tiles, and, with three palettes, a palette
bank from 13 to 15.

Set when the object is created (`init`), read-only after that.

### `MapPreviewGraphics.Palette`

```csharp
public byte[] Palette { get; init; }
```

The palettes, as 15-bit colours: 96 bytes for three palettes, or 512 for all sixteen.

Set when the object is created (`init`), read-only after that.

### `MapPreviewGraphics.UsesAllPalettes`

```csharp
public bool UsesAllPalettes { get; init; }
```

Whether the preview uses all sixteen palettes, banks 0 to 15. With `false`, it uses three, banks 13 to 15.

Set when the object is created (`init`), read-only after that.

## `MapPreviewRequest`

```csharp
public sealed class MapPreviewRequest
```

A request to show a map preview, as [`GameMapPreviews.Request`](#gamemappreviewsrequestuint) returns it.

### `MapPreviewRequest.State`

```csharp
public MapPreviewRequestState State { get; }
```

Where the request is now. See [`MapPreviewRequestState`](#mappreviewrequeststate-1). You can read it from any thread.

Read-only.

### `MapPreviewRequest.Rejection`

```csharp
public string? Rejection { get; }
```

Why the game rejected the request, or `null` if it didn't:

- `ADMG_MAP_PREVIEW_BUSY`: a preview is already showing.
- `ADMG_MAP_PREVIEW_FIELD_NOT_IDLE`: the game hasn't set up its save blocks yet, the overworld isn't the running
  screen, a battle or a script is running, or the player's controls are locked.
- `ADMG_MAP_PREVIEW_MISSING`: the section has no preview, neither a mod's registration nor one of the game's own.
- `ADMG_MAP_PREVIEW_TASK_CAPACITY`: the game had no free task to run the preview.

Read-only. The SDK sets it.

### `MapPreviewRequest.Failure`

```csharp
public Exception? Failure { get; }
```

What was thrown, for a `Faulted` request; otherwise `null`.

Read-only. The SDK sets it.

### `MapPreviewRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting.

**Returns:** `true` if it was `Queued` and is now `Cancelled`.

## `MapPreviewRequestState`

```csharp
public enum MapPreviewRequestState
```

Where a map preview request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for the next idle field boundary. Only now can it be cancelled. |
| `Active` | 1 | The request has gone to the game. If the game accepted it, the field fades out and the preview shows. |
| `Completed` | 2 | The preview finished: the player has control again, and the return to the field has started, which takes a few more frames. |
| `Cancelled` | 3 | Withdrawn while waiting, or the game reset, which also cancels a preview that's showing. |
| `Rejected` | 4 | The game wouldn't show it. See [`Rejection`](#mappreviewrequestrejection). |
| `Faulted` | 5 | Something threw while the preview started or returned. See [`Failure`](#mappreviewrequestfailure). |

## `MapPreviewTime`

```csharp
public enum MapPreviewTime
```

The time of day a registration is for. The time is whatever the game's `GetTimeOfDay` says when it looks the preview
up.

| Value | Number | Meaning |
|---|---|---|
| `Any` | 0 | Any time. Used when the section has no registration for the time it is now. |
| `Morning` | 1 | Morning (`TIME_MORNING`). |
| `Day` | 2 | Day (`TIME_DAY`). |
| `Evening` | 3 | Evening (`TIME_EVENING`). |
| `Night` | 4 | Night (`TIME_NIGHT`). |
