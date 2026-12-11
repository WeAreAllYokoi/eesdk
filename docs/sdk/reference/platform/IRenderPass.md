# IRenderPass

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Rendering`.

What a mod implements to draw over the game's picture with a compute shader. [Render passes](https://github.com/WeAreAllYokoi/eesdk/wiki/Render-passes)
has the steps.

## `IRenderPass`

```csharp
public interface IRenderPass
```

A pass a mod adds to the renderer. Provide one with [`mod.Provide`](Mod.md#modprovidett); within a
[stage](RenderStage.md#renderstage), passes run in [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order), the mod highest in it
first, each reading the previous one's output. No game SDK is needed, and a pass never touches game state: it changes
only the picture.

The renderer runs at most 16 passes per stage for one picture. With no pass provided, it draws exactly as it would
without mods.

**Failures.** A pass is retired, with the fault recorded against its mod, when its shader breaks the
[contract](ShaderProgram.md#shaderprogram) (checked before the GPU sees it), when Vulkan refuses the shader, when
[`Prepare`](#irenderpasspreparerenderpassframe) throws, or when it sets more than 64 bytes of constants. The picture goes
on with the passes that remain. A GPU or device failure isn't contained: it's reported.

**Example:**

```csharp
sealed class Scanlines(byte[] spirv) : IRenderPass
{
    public RenderStage Stage => RenderStage.PostProcess;
    public ShaderProgram Shader { get; } = new(spirv, "main", 8);
    public bool Prepare(RenderPassFrame frame) => true;   // no constants of its own
}

mod.Provide<IRenderPass>(new Scanlines(mod.ReadFile("shaders/scanlines.spv")));
```

### `IRenderPass.Prepare(RenderPassFrame)`

```csharp
bool Prepare(RenderPassFrame frame)
```

Called once for each picture, before the shader runs, to set the shader's own constants.

| Parameter | Type | Meaning |
|---|---|---|
| `frame` | `RenderPassFrame` | The picture's size and frame number, the game's scene, and the constants to set. |

**Returns:** `true` to run the shader on this picture, `false` to skip it.

**When it fires:** for every picture presented, before the pass's shader runs on it.

### `IRenderPass.Stage`

```csharp
RenderStage Stage { get; }
```

Where in the frame the pass runs. See [`RenderStage`](RenderStage.md#renderstage).

Read-only.

### `IRenderPass.Shader`

```csharp
ShaderProgram Shader { get; }
```

The pass's compute shader. See [`ShaderProgram`](ShaderProgram.md#shaderprogram).

Read-only.
