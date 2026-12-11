# RenderPassFrame

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Rendering`.

What [`IRenderPass.Prepare`](IRenderPass.md#irenderpasspreparerenderpassframe) is given for one picture.

## `RenderPassFrame`

```csharp
public sealed class RenderPassFrame
```

The values for one picture: its size, the frame number, the game's scene, and the constants the pass passes its shader.

### `RenderPassFrame.MaxConstantBytes`

```csharp
public const int MaxConstantBytes = 64
```

The most bytes a pass may set as its own constants. A pass that sets more is retired.

### `RenderPassFrame(long, int, int, SceneSample?)`

```csharp
public RenderPassFrame(long frame, int width, int height, SceneSample? scene)
```

Describes a picture. The renderer makes these; a mod doesn't need to.

| Parameter | Type | Meaning |
|---|---|---|
| `frame` | `long` | The frame number. |
| `width` | `int` | The output width in pixels. |
| `height` | `int` | The output height in pixels. |
| `scene` | `SceneSample?` | The game's scene for the frame, or `null`. |

### `RenderPassFrame.Frame`

```csharp
public long Frame { get; }
```

The frame number.

Read-only.

### `RenderPassFrame.Width`

```csharp
public int Width { get; }
```

The output width in pixels.

Read-only.

### `RenderPassFrame.Height`

```csharp
public int Height { get; }
```

The output height in pixels.

Read-only.

### `RenderPassFrame.Scene`

```csharp
public SceneSample? Scene { get; }
```

What the game was showing in the frame whose picture was submitted last: the world, camera, actors, transition and
interface layers. See [`SceneSample`](SceneSample.md#scenesample). On Emerald Expansion, it comes from the SDK's scene
source, or a mod's if one is provided.

It's `null` when the game has no scene source, on a pass's first picture if no game frame has finished since, and once
the host's own source has thrown. The renderer can draw a picture while the next game frame is being sampled, so
`Scene.Frame` can be one ahead of the picture.

Read-only.

### `RenderPassFrame.Constants`

```csharp
public byte[] Constants { get; set; }
```

The pass's own push constants, up to [`MaxConstantBytes`](#renderpassframemaxconstantbytes). Set them in `Prepare`; the
shader reads them after the built-in constants.

**Default:** empty.
