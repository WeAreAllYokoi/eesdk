# PictureEffect

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Presentation`.

How a mod changes the game's whole picture for a moment: shrinking it, closing a cover in around it and fading it to
a colour, as for a balloon flight's take-off. A mod gives one each frame through `IPictureEffectSource`.

## `PictureEffect`

```csharp
public readonly record struct PictureEffect
```

A per-frame presentation effect applied to the game's picture: shrinking it about its centre, sliding a cover inward around it, and fading the result to a colour.

### `PictureEffect(float, UiColor, PictureCover)`

```csharp
public PictureEffect(float ZoomOut, UiColor Fade, PictureCover Cover)
```

A per-frame presentation effect applied to the game's picture: shrinking it about its centre, sliding a cover inward around it, and fading the result to a colour.

| Parameter | Type | Meaning |
|---|---|---|
| `ZoomOut` | `float` | How far the picture is shrunk about its centre, from 0 (full size) up to 0.5 (half size); clamped to [0, 0.5] where used. |
| `Fade` | `UiColor` | Fade colour over the picture, the cover and mods' UI layers; [`A`](UiColor.md#uicolora) is the fade amount (0 none, 255 full). |
| `Cover` | `PictureCover` | The cover closing in from the four edges. |

### `PictureEffect.ZoomOut`

```csharp
public float ZoomOut { get; init; }
```

How far the picture is shrunk about its centre, from 0 (full size) up to 0.5 (half size); clamped to [0, 0.5] where used.

Set when the object is created (`init`), read-only after that.

### `PictureEffect.Fade`

```csharp
public UiColor Fade { get; init; }
```

Fade colour over the picture, the cover and mods' UI layers; [`A`](UiColor.md#uicolora) is the fade amount (0 none, 255 full).

Set when the object is created (`init`), read-only after that.

### `PictureEffect.Cover`

```csharp
public PictureCover Cover { get; init; }
```

The cover closing in from the four edges.

Set when the object is created (`init`), read-only after that.

### `PictureEffect.None`

```csharp
public static PictureEffect None { get; }
```

No effect: full size, no fade, and no cover.

Read-only.

### `PictureEffect.IsNone`

```csharp
public bool IsNone { get; }
```

Whether the effect leaves the picture unchanged.

Read-only.
