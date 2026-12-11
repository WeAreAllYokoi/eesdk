# Regions.cs

Source: `src/EmeraldExpansion.Sdk/Regions.cs`. Namespace: `EmeraldExpansion.Sdk`.

The regions of the running build: which region a map is in, and Kanto's content, which an Emerald build keeps next to
Hoenn's. Get it from [`ExpansionGame.Regions`](#expansiongameregions).

### `ExpansionGame.Regions`

```csharp
public GameRegions Regions { get; }
```

The regions. See [`GameRegions`](#gameregions).

Read-only.

**Warnings.** Getting it checks [`GameRegions.Requirements`](#gameregionsrequirements), until a check passes, and
throws `InvalidOperationException` naming whatever the build lacks. It also throws `InvalidOperationException` if the
build numbers its regions differently from [`Region`](#region).

## `GameRegions`

```csharp
public sealed class GameRegions
```

The regions of the running build.

An Emerald build keeps Kanto's maps, scripts, trainers and rematches next to Hoenn's. Kanto's story flags and vars are
banks of their own, saved with every save slot. On a map whose layout is FRLG content, the game uses the FRLG version
of the services the build has both of, such as the PC tiles, the TV and object scripts, and the surfing and cycling
music; everywhere else it's unchanged.

Not kept: Kanto's wild encounters, the FRLG title screen, Oak's introduction and the FRLG credits. A new game is always
Emerald's: the game runs one region's reset, never both. Kanto's content is set up on its own, with
[`Initialize`](#gameregionsinitializeguestcontext-region).

Every query calls the game, so it needs the current context on the game thread: a hook, an event, or field boundary
work. They throw `ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread or
with a context that isn't the current one.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    if (game.Regions.Current(ctx) == Region.Kanto && !game.Regions.IsInitialized(ctx, Region.Kanto))
        game.Regions.Initialize(ctx, Region.Kanto);
});
```

### `GameRegions.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the regions need from the build: `ADMG_GetMapRegion`, `ADMG_GetCurrentRegion`, `ADMG_IsFrlgContext`,
`ADMG_InitRegionalContent` and `ADMG_IsRegionInitialized`, and the constants `REGION_KANTO`, `REGION_HOENN` and the
`ADMG_REGION_*` results. They're checked when you get [`ExpansionGame.Regions`](#expansiongameregions).

Read-only.

### `GameRegions.RegionOf(GuestContext, MapId)`

```csharp
public Region RegionOf(GuestContext context, MapId map)
```

The region a map is in, from its region map section.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `map` | `MapId` | The map. See [`MapId`](Ids/GameIds.md#mapid). |

**Returns:** its region, or `None` for a map the build can't load.

### `GameRegions.Current(GuestContext)`

```csharp
public Region Current(GuestContext context)
```

The region of the loaded map.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the region.

### `GameRegions.IsFrlgContent(GuestContext)`

```csharp
public bool IsFrlgContent(GuestContext context)
```

Whether the loaded map's layout is FRLG content, so the game uses its FRLG services there.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` on FRLG content.

### `GameRegions.MapsIn(GuestContext, Region)`

```csharp
public IReadOnlyList<MapId> MapsIn(GuestContext context, Region region)
```

The build's named maps in a region, found by asking the game for each one's region.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `region` | `Region` | The region. |

**Returns:** the maps.

### `GameRegions.IsInitialized(GuestContext, Region)`

```csharp
public bool IsInitialized(GuestContext context, Region region)
```

Whether [`Initialize`](#gameregionsinitializeguestcontext-region) has run for a region in this save.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `region` | `Region` | The region. |

**Returns:** `true` if it has.

### `GameRegions.Initialize(GuestContext, Region)`

```csharp
public RegionInitResult Initialize(GuestContext context, Region region)
```

Sets up a region's kept content in the running save, once. For Kanto, it runs the FRLG new game's map flags and vars
(`EventScript_ResetAllMapFlagsFrlg`). They're all in Kanto's banks, so no Emerald flag or var changes. The result is
saved with the save slot.

Call it from field boundary work or a script function, not while the game sets up a new game.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `region` | `Region` | The region. Only Kanto has content to set up. |

**Returns:** what happened. See [`RegionInitResult`](#regioninitresult).

## `Region`

```csharp
public enum Region
```

A core-series region, as the build's `enum Region` numbers it.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | No region (`REGION_NONE`). |
| `Kanto` | 1 | Kanto (`REGION_KANTO`). |
| `Johto` | 2 | Johto (`REGION_JOHTO`). |
| `Hoenn` | 3 | Hoenn (`REGION_HOENN`). |

## `RegionInitResult`

```csharp
public enum RegionInitResult
```

What [`GameRegions.Initialize`](#gameregionsinitializeguestcontext-region) did.

| Value | Number | Meaning |
|---|---|---|
| `Initialized` | 0 | The region's setup ran now. |
| `AlreadyInitialized` | 1 | It ran before in this save; nothing changed. |
| `Refused` | 2 | Nothing ran: the region isn't Kanto, the build is an FRLG one, a new game is being set up, or the game has no save blocks yet. |
