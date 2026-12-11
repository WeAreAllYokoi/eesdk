# FieldPresentation

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

Readers of what the overworld shows, for a renderer that draws it itself.

## `FieldPresentation`

```csharp
public sealed class FieldPresentation
```

Readers of what the field shows, for a renderer that draws the overworld itself: the map grid and its tilesets,
connected maps, the camera, the actors, and the transitions and menus on screen. They read the game's memory without
calling the game, so they cost it no cycles. Read them on the game thread at a frame boundary, for values from one
moment.

They only say what the game holds. Whether a renderer keeps showing its own view during a fade or a menu is the
renderer's decision. A struct, member or symbol the build lacks makes a reader not ready, with the reason.

### `FieldPresentation(IGen3FieldGame)`

```csharp
public FieldPresentation(IGen3FieldGame game)
```

The readers of a Gen III build.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `IGen3FieldGame` | The running build. See [`IGen3FieldGame`](IGen3FieldGame.md). |

### `FieldPresentation.Map`

```csharp
public FieldMapReader Map { get; }
```

The reader of the loaded map's grid, tilesets and connections, and of connected maps' layouts. See
[`FieldMapReader`](FieldMapReader.md).

Read-only.

### `FieldPresentation.Camera`

```csharp
public FieldCameraReader Camera { get; }
```

The reader of the field camera. See [`FieldCameraReader`](FieldCameraReader.md).

Read-only.

### `FieldPresentation.Actors`

```csharp
public FieldActorReader Actors { get; }
```

The reader of the object events and their sprites. See [`FieldActorReader`](FieldActorReader.md).

Read-only.

### `FieldPresentation.Transitions`

```csharp
public FieldTransitionReader Transitions { get; }
```

The reader of the field's transitions and the menus on screen. See [`FieldTransitionReader`](FieldTransitionReader.md).

Read-only.

### `FieldPresentation.LayoutSources`

```csharp
public IReadOnlyDictionary<string, string> LayoutSources { get; }
```

Where each struct's offsets come from, pinned or measured, by struct name.

Read-only.
