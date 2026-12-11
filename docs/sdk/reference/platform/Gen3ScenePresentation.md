# Gen3ScenePresentation

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

The scene source for a Gen III build: what the game shows, as samples a host renderer draws. The Emerald Expansion SDK
provides one through [`EmeraldScenePresentation`](../Presentation/EmeraldScenePresentation.md).

## `Gen3ScenePresentation`

```csharp
public class Gen3ScenePresentation : IScenePresentationSource, IPresentationImageSource
```

The adapter from a running Gen III build to scene samples, built on the [`FieldPresentation`](FieldPresentation.md)
readers. It only says what the game holds: whether the world stays on screen is the host's decision.

- **World:** `CB2_Overworld`, with message boxes, script menus and the start menu over the field.
- **Native:** battles and their start, and every main callback that isn't the field's: the bag, party, summary,
  Pokédex, title, intro and credits.
- **Pending:** map loads, returns to the field, and warps out of a map, with the game's fade, so the host holds the last
  world and fades it as the game does.

Scene cells are the current map's cells. Chunk 0 is the loaded map with its border band, at origin (-7, -7), so scene
cell (0, 0) is map cell (0, 0); each connected map is a chunk of its own layout at its offset. The world description is
used again while the grid, the layout, the tilesets, the connections and the background palettes stay the same. Cell
heights are ground heights, and the loaded layout's chunks are textured from its metatile atlas. See
[`TryGetImage`](#gen3scenepresentationtrygetimagemodkey).

### `Gen3ScenePresentation.PlayerKey`

```csharp
public static readonly ModKey PlayerKey
```

The player's actor ID, `game:player`.

Read-only.

### `Gen3ScenePresentation.Overworld`

```csharp
public static readonly ModKey Overworld
```

The content kind of a sample of the field, `game:scene/overworld`.

Read-only.

### `Gen3ScenePresentation.Battle`

```csharp
public static readonly ModKey Battle
```

The content kind of a sample of a battle, `game:scene/battle`.

Read-only.

### `Gen3ScenePresentation.Screen`

```csharp
public static readonly ModKey Screen
```

The content kind of a sample of another screen, such as the bag, `game:scene/screen`.

Read-only.

### `Gen3ScenePresentation.Loading`

```csharp
public static readonly ModKey Loading
```

The content kind of a sample while a map loads, `game:scene/loading`.

Read-only.

### `Gen3ScenePresentation.CellPixels`

```csharp
public const int CellPixels = 16
```

A GBA overworld metatile's size: 16 pixels.

Read-only.

### `Gen3ScenePresentation(IGen3FieldGame, FieldPresentation?)`

```csharp
public Gen3ScenePresentation(IGen3FieldGame game, FieldPresentation? field = null)
```

A scene source for a Gen III build, over the game's readers if it has them, else over new ones. It keeps the world
description it last built, so sample it every frame through one instance.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `IGen3FieldGame` | The running build. See [`IGen3FieldGame`](IGen3FieldGame.md). |
| `field` | `FieldPresentation?` | The game's readers, or `null` to make new ones. |

**Default:** `field` is `null`.

### `Gen3ScenePresentation.Sample(long)`

```csharp
public SceneSample Sample(long frame)
```

What the game shows at a frame. A reader's failure doesn't throw: the sample reports it instead.

| Parameter | Type | Meaning |
|---|---|---|
| `frame` | `long` | The frame. |

**Returns:** the sample. See [`SceneSample`](SceneSample.md).

### `Gen3ScenePresentation.TryGetImage(ModKey)`

```csharp
public PresentationImage? TryGetImage(ModKey key)
```

A metatile atlas: 512×512 RGBA, in 16-pixel tiles, 32 to a row, with metatile `m` at column `m % 32` and row `m / 32`.
It's made on the caller's thread the first time it's asked for, from the snapshot the game thread took when it built the
world.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The atlas's key, from the world description. |

**Returns:** the atlas, or `null` for a key that isn't the current or the previous world's. See
[`PresentationImage`](PresentationImage.md).

### `Gen3ScenePresentation.Game`

```csharp
public ModKey Game { get; }
```

The game's key, from [`IGen3FieldGame.Game`](IGen3FieldGame.md#igen3fieldgamegame).

Read-only.

### `Gen3ScenePresentation.WorldBuilds`

```csharp
public int WorldBuilds { get; }
```

How many times the world description was built. A description used again doesn't count.

Read-only.
