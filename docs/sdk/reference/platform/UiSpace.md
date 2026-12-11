# UiSpace

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.UI`.

Which space a [UI layer](IUiLayer.md#iuilayer) draws in.

## `UiSpace`

```csharp
public enum UiSpace
```

| Value | Number | Meaning |
|---|---|---|
| `Window` | 0 | The window, at its resolution, drawn on top of everything. |
| `GameScreen` | 1 | The game screen, at the game's resolution with any widescreen margins, and scaled with the picture. |

Game-screen layers are drawn after the post-process passes and before the overlay passes; window layers last. See
[`RenderStage`](RenderStage.md#renderstage).
