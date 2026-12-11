# ExpansionContent.cs

Source: `src/EmeraldExpansion.Sdk/Content/ExpansionContent.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

The kinds of content a mod can add to, replace in or patch in Emerald Expansion, and the checks for whether a build
has them. A mod declares content through [`ExpansionGame.Content`](../ExpansionGame.Content.md#expansiongamecontent);
[Content](https://github.com/WeAreAllYokoi/eesdk/wiki/Content) shows how.

## `ExpansionContent`

```csharp
public static class ExpansionContent
```

The content kinds of a registry-capable build, one for each registry in the build's `include/admg_registry.h`. Every
number, such as where a kind's added IDs start, is taken from the build's descriptor, never written into the SDK.

Pass one of the kind names below wherever a content kind is asked for, such as
`game.Content.Add(ExpansionContent.Species, "pixelpup", row => ...)`.

### `ExpansionContent.Species`

```csharp
public const string Species = "species"
```

Species, rows of `gSpeciesInfo`.

Read-only.

### `ExpansionContent.Moves`

```csharp
public const string Moves = "moves"
```

Moves, rows of `gMovesInfo`.

Read-only.

### `ExpansionContent.Items`

```csharp
public const string Items = "items"
```

Items, rows of `gItemsInfo`.

Read-only.

### `ExpansionContent.Abilities`

```csharp
public const string Abilities = "abilities"
```

Abilities, rows of `gAbilitiesInfo`.

Read-only.

### `ExpansionContent.Types`

```csharp
public const string Types = "types"
```

Types, rows of `gTypesInfo`, with the type chart `gTypeEffectivenessTable` as a square table. Pairs of base types keep
the game's values unless a mod sets them. A pair that involves an added type, and that no mod sets, is
[`NormalEffectiveness`](#expansioncontentnormaleffectiveness).

Read-only.

### `ExpansionContent.Natures`

```csharp
public const string Natures = "natures"
```

Natures, rows of `gNaturesInfo`.

Read-only.

### `ExpansionContent.TrainerClasses`

```csharp
public const string TrainerClasses = "trainerClasses"
```

Trainer classes, rows of `gTrainerClasses`.

Read-only.

### `ExpansionContent.TrainerPics`

```csharp
public const string TrainerPics = "trainerPics"
```

Trainer pictures, rows of `gTrainerPicInfo`.

Read-only.

### `ExpansionContent.Trainers`

```csharp
public const string Trainers = "trainers"
```

Trainers. The base game's trainers are rows of `gTrainers`. Added trainers are rows of `gADMG_AddedTrainers`, with
one row for each difficulty. A difficulty whose row has no party uses the Normal row, as the game's own
`GetTrainerDifficultyLevel` does.

Read-only.

### `ExpansionContent.NationalDex`

```csharp
public const string NationalDex = "nationalDex"
```

National Pokédex numbers. This kind has no table, only numbers: an added species gives its `natDexNum` one of them.

Read-only.

### `ExpansionContent.MoveEffects`

```csharp
public const string MoveEffects = "moveEffects"
```

Move effects, rows of `gBattleMoveEffects`: what a move does, chosen by the move's `effect`. An added effect is a row
with its own battle script, and a move whose `effect` is that row's ID uses it. An added row starts as a copy of
`EFFECT_PLACEHOLDER`, whose battle script is the game's own "not done yet".

Read-only.

**Warnings.** A row that sets `semiInvulnerableEffect` without `twoTurnEffect` is refused when content is composed,
because the semi-invulnerable phase is the charging turn of a two-turn effect. Use
[`MoveRows.SetTwoTurn`](MoveRows.md#moverowssettwoturnirowwriter-bool), which sets both correctly.

### `ExpansionContent.Maps`

```csharp
public const string Maps = "maps"
```

Maps added as content, from `FIRST_ADDED_MAP` up. The registry gives them IDs and keeps those IDs in the save, as it
does for every kind, and [`GameMaps`](../Maps/GameMaps.md#gamemaps) builds their headers. Base maps keep their `MAP_`
values. Only on a build where [`HasMapContent`](#expansioncontenthasmapcontentgameapidescriptor) is true.

Read-only.

### `ExpansionContent.Layouts`

```csharp
public const string Layouts = "layouts"
```

Layouts added with maps, from `FIRST_ADDED_LAYOUT` up. Base layouts are the `LAYOUT_` values. Only on a build with
map content.

Read-only.

### `ExpansionContent.MapSections`

```csharp
public const string MapSections = "mapSections"
```

Region map sections, rows of `gADMG_AddedMapSections` from `FIRST_ADDED_MAPSEC` up: a location's name, its place on a
region map, and its Fly data. Only on a build with map content.

Read-only.

### `ExpansionContent.HealLocations`

```csharp
public const string HealLocations = "healLocations"
```

Heal locations, rows of `gADMG_AddedHealLocations` from `FIRST_ADDED_HEAL_LOCATION` up: where Fly lands and where the
player returns after blacking out. Only on a build with map content.

Read-only.

### `ExpansionContent.ObjectEventGraphics`

```csharp
public const string ObjectEventGraphics = "objectEventGraphics"
```

Graphics for object events (the people and things on a map), from `FIRST_ADDED_OBJ_EVENT_GFX` up. Base ones are the
`OBJ_EVENT_GFX_` values. Only on a build with map content.

Read-only.

### `ExpansionContent.ObjectEventPalettes`

```csharp
public const string ObjectEventPalettes = "objectEventPalettes"
```

Palettes for object events, rows of `gADMG_AddedObjectEventPalettes`. Their IDs are their palette tags, from
`FIRST_ADDED_OBJ_EVENT_PAL_TAG` up. Only on a build with map content.

Read-only.

### `ExpansionContent.HasMapContent(GameApiDescriptor)`

```csharp
public static bool HasMapContent(GameApiDescriptor descriptor)
```

Whether a build has maps, layouts, region map sections, heal locations and object-event graphics and palettes as
content kinds.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor. |

**Returns:** `true` when the descriptor has the constants `FIRST_ADDED_MAP` and `FIRST_ADDED_OBJ_EVENT_GFX` and the
structs `ADMG_AddedMapSection` and `Tileset`.

### `ExpansionContent.NormalEffectiveness`

```csharp
public const uint NormalEffectiveness = 4096
```

The type chart's value for a normally effective pair, ×1, which is `UQ_4_12(1.0)`. On the same scale, 8192 is ×2,
2048 is ×½ and 0 is no effect.

Read-only.

### `ExpansionContent.IsRegistryCapable(GameApiDescriptor)`

```csharp
public static bool IsRegistryCapable(GameApiDescriptor descriptor)
```

Whether a build has content registries, so mods can add content to it.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor. |

**Returns:** `true` when the descriptor has the counts struct `ADMG_RegistryCounts` and the constants
`FIRST_ADDED_SPECIES` and `FIRST_ADDED_MOVE_EFFECT`. A build that has every registry except move effects doesn't count.

### `ExpansionContent.Kinds(GameApiDescriptor)`

```csharp
public static IReadOnlyList<ContentKind> Kinds(GameApiDescriptor descriptor)
```

The build's content kinds, with their tables, counts and first added IDs from the descriptor. The map kinds are
included only when [`HasMapContent`](#expansioncontenthasmapcontentgameapidescriptor) is true.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor. |

**Returns:** one `ContentKind` per kind, in the order the constants above are listed.

**Warnings.** Throws `NotSupportedException` for a build without content registries. Throws `KeyNotFoundException`
if the descriptor lacks a constant it reads: a kind's `FIRST_ADDED_*`, `DIFFICULTY_COUNT` or `TRAINERS_COUNT`. Throws
`OverflowException` if one of those doesn't fit its type, such as a negative one. [`Install`](#expansioncontentinstallgameapidescriptor-isavestore-funcstring-byte)
reads the kinds, so it can throw these too.

### `ExpansionContent.Install(GameApiDescriptor, ISaveStore?, Func<string, byte[]>)`

```csharp
public static IContentRegistry? Install(GameApiDescriptor descriptor, ISaveStore? store, Func<string, byte[]> encodeText)
```

Installs the content registry of a registry-capable build. The SDK's plugin calls it before mods load; a mod doesn't. Mods
then declare content through `ExpansionGame.Content`, and the registry composes all of it as the game starts.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor. |
| `store` | `ISaveStore?` | The native save, which keeps the IDs given to added content. |
| `encodeText` | `Func<string, byte[]>` | Encodes text in the game's character set, with its terminator. |

**Returns:** the registry, or `null` for a build without content registries.
