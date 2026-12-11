using ADMG101.ModApi.Rendering;

namespace EmeraldExpansion.SdkExamples.PassCheck;

/// <summary>
/// Render passes: a scanline PostProcess pass over the picture at its displayed size, and an Overlay pass that draws a
/// red border around the window. Both read their compiled SPIR-V from the mod's package.
/// </summary>
public sealed class PassCheckMod : IMod
{
    public void Load(Mod mod)
    {
        mod.Provide<IRenderPass>(new Pass(RenderStage.PostProcess, new ShaderProgram(mod.ReadFile("assets/scanlines.spv"), "main", 8), BitConverter.GetBytes(0.5f)));
        mod.Provide<IRenderPass>(new Pass(RenderStage.Overlay, new ShaderProgram(mod.ReadFile("assets/border.spv"), "main", 8),
            [.. BitConverter.GetBytes(1f), .. BitConverter.GetBytes(0f), .. BitConverter.GetBytes(0f)]));
    }

    private sealed class Pass(RenderStage stage, ShaderProgram shader, byte[] constants) : IRenderPass
    {
        public RenderStage Stage => stage;

        public ShaderProgram Shader => shader;

        public bool Prepare(RenderPassFrame frame)
        {
            frame.Constants = constants;
            return true;
        }
    }
}
