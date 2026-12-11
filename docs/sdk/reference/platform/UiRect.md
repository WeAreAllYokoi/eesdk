# UiRect

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.UI`.

A rectangle a [UI layer](IUiLayer.md#iuilayer) draws in.

## `UiRect`

```csharp
public readonly record struct UiRect
```

A rectangle in canvas pixels, from the canvas's top left.

### `UiRect(int, int, int, int)`

```csharp
public UiRect(int X, int Y, int Width, int Height)
```

Makes a rectangle.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `int` | The left edge. |
| `Y` | `int` | The top edge. |
| `Width` | `int` | The width. |
| `Height` | `int` | The height. |

### `UiRect.X`

```csharp
public int X { get; init; }
```

The left edge.

Set when the object is created (`init`), read-only after that.

### `UiRect.Y`

```csharp
public int Y { get; init; }
```

The top edge.

Set when the object is created (`init`), read-only after that.

### `UiRect.Width`

```csharp
public int Width { get; init; }
```

The width in pixels.

Set when the object is created (`init`), read-only after that.

### `UiRect.Height`

```csharp
public int Height { get; init; }
```

The height in pixels.

Set when the object is created (`init`), read-only after that.
