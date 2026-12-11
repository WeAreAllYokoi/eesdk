A render pass draws over the game's picture with a compute shader: scanlines, colour grading, a CRT look, an upscaling
filter, a border around the window. It changes only what the player sees, never the game. A mod provides passes through
[`IRenderPass`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IRenderPass.md#irenderpass); no game SDK is needed.

## Write a pass

A pass names its stage, its shader, and the constants it passes the shader each picture:

```csharp
sealed class Scanlines(ShaderProgram shader) : IRenderPass
{
    public RenderStage Stage => RenderStage.PostProcess;
    public ShaderProgram Shader => shader;

    public bool Prepare(RenderPassFrame frame)
    {
        frame.Constants = BitConverter.GetBytes(0.5f);   // the scanlines' strength
        return true;
    }
}

// While the mod loads
mod.Provide<IRenderPass>(new Scanlines(new ShaderProgram(mod.ReadFile("assets/scanlines.spv"), "main", 8)));
```

- The [stage](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/RenderStage.md#renderstage) is `PostProcess`, over the game's picture, or `Overlay`,
  over the whole window.
- `Prepare` runs before each picture. Set up to 64 bytes of constants, and return `false` to skip the picture.
- Within a stage, passes run in the [load order](Load-order), the mod highest in it first, each reading the previous one's output.

## Write the shader

The shader follows a fixed [contract](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ShaderProgram.md#shaderprogram): the input picture at
binding 0, the output at binding 1, and push constants with the sizes, the frame number, the time, then your own
constants. It reads nothing else. Pixels it doesn't write come out black.

Ship it as SPIR-V in your package. To compile Slang shaders when your mod builds, add to its project:

```xml
<ItemGroup>
  <ModShader Include="shaders/*.slang" />
</ItemGroup>

<Target Name="CompileModShaders" BeforeTargets="CoreCompile" Inputs="@(ModShader)" Outputs="@(ModShader->'$(IntermediateOutputPath)shaders/%(Filename).spv')">
  <MakeDir Directories="$(IntermediateOutputPath)shaders" />
  <Exec Command="slangc &quot;%(ModShader.FullPath)&quot; -target spirv -entry main -stage compute -o &quot;$(IntermediateOutputPath)shaders/%(ModShader.Filename).spv&quot;" />
</Target>
```

and copy the `.spv` files into the package as `assets/`, the way [graphics](Graphics#ship-your-pictures-in-the-package)
copies files. `slangc` must be on your `PATH`.

## Use what the game shows

[`RenderPassFrame.Scene`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/RenderPassFrame.md#renderpassframescene) is what the game was showing for
the picture: whether it's the field or a battle, and the world, camera and actors. A pass can use it, for one, to tint
only the overworld. See [presentation](Presentation).

## When a pass fails

A shader that breaks the contract, one the GPU driver refuses, a `Prepare` that throws, or more than 64 bytes of
constants: the pass is retired, the fault is recorded against your mod, and the picture goes on with the other passes.
At most 16 passes run in a stage. Screenshots show the picture as the passes drew it.

To draw shapes and text rather than a shader, use a [UI layer](UI-and-input).
