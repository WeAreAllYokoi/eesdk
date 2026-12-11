# PictureCover

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Presentation`.

The cover of a [`PictureEffect`](PictureEffect.md): a fill colour with an image strip along its inner edge, closing in
from the four sides of the picture.

## `PictureCover`

```csharp
public readonly record struct PictureCover
```

A cover that slides inward from all four edges of the game's picture, combining a solid fill colour with a tiled edge strip.

### `PictureCover(ModKey, UiColor, float)`

```csharp
public PictureCover(ModKey Edge, UiColor Fill, float In)
```

A cover that slides inward from all four edges of the game's picture, combining a solid fill colour with a tiled edge strip.

| Parameter | Type | Meaning |
|---|---|---|
| `Edge` | `ModKey` | Image resource key (same lookup as [`Image`](UiCanvas.md#uicanvasimagemodkey-uirect-uicolor)) of a horizontal strip whose row 0 lies on the cover side and whose bottom rows hang toward the picture; tiled horizontally along each edge. |
| `Fill` | `UiColor` | Solid colour filling the space between the picture's edge and each side's inner edge. |
| `In` | `float` | How far the cover has slid in, from 0 (wholly outside the screen) to 1 (slid in); clamped to [0, 1] where used. |

### `PictureCover.Edge`

```csharp
public ModKey Edge { get; init; }
```

Image resource key (same lookup as [`Image`](UiCanvas.md#uicanvasimagemodkey-uirect-uicolor)) of a horizontal strip whose row 0 lies on the cover side and whose bottom rows hang toward the picture; tiled horizontally along each edge.

Set when the object is created (`init`), read-only after that.

### `PictureCover.Fill`

```csharp
public UiColor Fill { get; init; }
```

Solid colour filling the space between the picture's edge and each side's inner edge.

Set when the object is created (`init`), read-only after that.

### `PictureCover.In`

```csharp
public float In { get; init; }
```

How far the cover has slid in, from 0 (wholly outside the screen) to 1 (slid in); clamped to [0, 1] where used.

Set when the object is created (`init`), read-only after that.
