using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.SdkExamples.AssetCheckRival;

/// <summary>
/// Replacement composition: Torchic's and Mudkip's front pictures, which asset-check claims too. This mod asks to load
/// below asset-check (<c>load_below</c>), so asset-check's pictures win and the host reports both clashes.
/// </summary>
public sealed class AssetCheckRivalMod : IMod
{
    public void Load(Mod mod)
    {
        mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/torchic/front"), GbaFormats.Png, () => mod.ReadFile("assets/torchic-front.png"));
        mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/mudkip/front"), GbaFormats.Png, () => mod.ReadFile("assets/mudkip-front-b.png"));
    }
}
