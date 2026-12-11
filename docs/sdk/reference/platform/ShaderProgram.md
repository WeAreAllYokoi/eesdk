# ShaderProgram

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Rendering`.

The compute shader a [render pass](IRenderPass.md#irenderpass) runs.

## `ShaderProgram`

```csharp
public sealed record ShaderProgram
```

A compute shader, as SPIR-V, under a fixed contract, so the renderer runs any mod's shader the same way:

- **Binding 0** is the input picture: a sampled `rgba8` image, read with linear filtering.
- **Binding 1** is the output picture: an `rgba8` storage image of the output size. It starts cleared, so a pixel the
  shader doesn't write is black.
- **Push constants** are the input width and height and the output width and height (four `uint`), the frame number
  (`uint`), the time in seconds (`float`), then up to 64 bytes of the pass's own, from
  [`RenderPassFrame.Constants`](RenderPassFrame.md#renderpassframeconstants).
- **Work groups** are [`GroupSize`](#shaderprogramgroupsize) × `GroupSize`, dispatched over the output.

Nothing else is bound: a shader reads no game memory, and writes nothing but its output. A shader written in Slang or
GLSL is compiled to SPIR-V when the mod builds, and shipped in its package.

### `ShaderProgram(byte[], string, int)`

```csharp
public ShaderProgram(byte[] Spirv, string EntryPoint, int GroupSize = 8)
```

Describes a shader.

| Parameter | Type | Meaning |
|---|---|---|
| `Spirv` | `byte[]` | The SPIR-V module. |
| `EntryPoint` | `string` | Its entry point. |
| `GroupSize` | `int` | Its local size in x and y: 8 or 16. |

**Default:** `GroupSize` is 8.

### `ShaderProgram.Spirv`

```csharp
public byte[] Spirv { get; init; }
```

The SPIR-V module.

Set when the object is created (`init`), read-only after that.

### `ShaderProgram.EntryPoint`

```csharp
public string EntryPoint { get; init; }
```

The shader's entry point.

Set when the object is created (`init`), read-only after that.

### `ShaderProgram.GroupSize`

```csharp
public int GroupSize { get; init; }
```

The shader's local size in x and y, 8 or 16. It must match the shader's own declaration.

Set when the object is created (`init`), read-only after that.
