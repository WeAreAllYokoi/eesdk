# RenderStage

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Rendering`.

Where in the frame a [render pass](IRenderPass.md#irenderpass) runs.

## `RenderStage`

```csharp
public enum RenderStage
```

| Value | Number | Meaning |
|---|---|---|
| `PostProcess` | 0 | Over the game's picture: colour grading, scanlines, CRT effects, upscaling. The first pass reads the picture at render resolution, and later passes read the previous output. The output is the picture's rectangle as shown in the window, inside any letterboxing, so a pass can upscale. |
| `Overlay` | 1 | Over the whole window picture, letterboxing included. The output is the window's size. |

The frame is put together in this order: `PostProcess` passes, game-screen [UI layers](IUiLayer.md#iuilayer), `Overlay`
passes, window UI layers.
