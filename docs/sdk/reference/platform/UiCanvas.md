# UiCanvas

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.UI`.

What a [UI layer](IUiLayer.md#iuilayer) draws with.

## `UiCanvas`

```csharp
public abstract class UiCanvas
```

A canvas in the layer's [space](UiSpace.md#uispace), in that space's pixels. Everything drawn is blended over what's
already there, with straight alpha, so overlapping drawing stacks in order. Images and fonts are resources, by key, in
the [resource store](IResourceStore.md#iresourcestore).

The runtime draws in software and uploads a canvas for each picture it changes, so keep layers small and cheap.

### `UiCanvas.DefaultFont`

```csharp
public static readonly ModKey DefaultFont
```

The key of the host's built-in font: printable ASCII in 5x7 cells, scaled by whole numbers. A mod's own fonts are
resources it registers, a `png` glyph sheet or a `ttf` font.

Read-only.

### `UiCanvas.Fill(UiRect, UiColor)`

```csharp
public abstract void Fill(UiRect rect, UiColor color)
```

Fills a rectangle.

| Parameter | Type | Meaning |
|---|---|---|
| `rect` | `UiRect` | The rectangle. |
| `color` | `UiColor` | The colour. |

### `UiCanvas.Image(ModKey, UiRect, UiColor)`

```csharp
public abstract void Image(ModKey image, UiRect rect, UiColor tint)
```

Draws an image resource, scaled into a rectangle.

| Parameter | Type | Meaning |
|---|---|---|
| `image` | `ModKey` | The image's resource key: a `png`, or `rgba8` (two little-endian 32-bit sizes, then the pixels). |
| `rect` | `UiRect` | Where to draw it. |
| `tint` | `UiColor` | A tint multiplied in; white leaves it as it is. |

### `UiCanvas.Text(ModKey, int, string, int, int, UiColor)`

```csharp
public abstract int Text(ModKey font, int size, string text, int x, int y, UiColor color)
```

Draws text.

| Parameter | Type | Meaning |
|---|---|---|
| `font` | `ModKey` | The font: [`DefaultFont`](#uicanvasdefaultfont), or a font resource. |
| `size` | `int` | The pixel size, the height of a line. |
| `text` | `string` | The text. |
| `x` | `int` | The left edge. |
| `y` | `int` | The top of the line. |
| `color` | `UiColor` | The colour. |

**Returns:** the width the text took, in pixels.

### `UiCanvas.PushClip(UiRect)`

```csharp
public abstract void PushClip(UiRect rect)
```

Limits drawing to a rectangle, until [`PopClip`](#uicanvaspopclip). Clips a layer leaves pushed are removed before the
next layer draws.

| Parameter | Type | Meaning |
|---|---|---|
| `rect` | `UiRect` | The rectangle. |

### `UiCanvas.PopClip()`

```csharp
public abstract void PopClip()
```

Ends the last [`PushClip`](#uicanvaspushclipuirect).

**Warnings.** The runtime's canvas throws `InvalidOperationException` when there's no clip to end.

### `UiCanvas()`

```csharp
protected UiCanvas()
```

For a canvas class. The host makes the canvases; a mod doesn't.

### `UiCanvas.Width`

```csharp
public abstract int Width { get; }
```

The canvas width in pixels.

Read-only.

### `UiCanvas.Height`

```csharp
public abstract int Height { get; }
```

The canvas height in pixels.

Read-only.
