using ADMG101.ModApi.Rendering;

namespace EmeraldExpansion.SdkExamples.PassCheckBroken;

/// <summary>
/// Fault injection: a pass whose shader is not SPIR-V, and a pass that draws scanlines until picture 300 and then
/// throws in Prepare. This mod asks to load above pass-check (<c>load_above</c>), so both run ahead of pass-check's passes,
/// and their retirement must leave those running.
/// </summary>
public sealed class PassCheckBrokenMod : IMod
{
    public void Load(Mod mod)
    {
        byte[] notSpirv = [.. "this is not a SPIR-V module, it has no magic number"u8];
        mod.Provide<IRenderPass>(new Pass(new ShaderProgram([.. notSpirv, .. new byte[4 - (notSpirv.Length % 4)]], "main", 8), throwFrom: long.MaxValue));
        mod.Provide<IRenderPass>(new Pass(new ShaderProgram(mod.ReadFile("assets/scanlines.spv"), "main", 8), throwFrom: 300));
    }

    private sealed class Pass(ShaderProgram shader, long throwFrom) : IRenderPass
    {
        public RenderStage Stage => RenderStage.PostProcess;

        public ShaderProgram Shader => shader;

        public bool Prepare(RenderPassFrame frame)
        {
            if (frame.Frame >= throwFrom)
            {
                throw new InvalidOperationException($"pass-check-broken fails on purpose at picture {frame.Frame}.");
            }

            frame.Constants = BitConverter.GetBytes(0.25f);
            return true;
        }
    }
}
