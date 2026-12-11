using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Assets;
using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.SdkExamples.AssetCheck;

/// <summary>
/// Graphics verification. Adds PIXELPUP, drawn from the mod's own PNGs (front, back, palette, a shiny palette paired from
/// a truecolour picture) and a preconverted 4bpp icon, and replaces game pictures through the resource store: Torchic's and
/// Mudkip's fronts (asset-check-rival claims both too; asset-check is above it in the list, so it wins and the host reports
/// both clashes), and Bulbasaur's with a picture of the wrong size (refused, Bulbasaur keeps its own).
/// </summary>
public sealed class AssetCheckMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        ModKey Own(string name) => ModKey.Of(mod.Manifest.Id, name);
        Func<byte[]> File(string path) => () => mod.ReadFile(path);

        mod.Resources.Add(mod, Own("pixelpup/front"), GbaFormats.Png, File("assets/pixelpup-front.png"));
        mod.Resources.Add(mod, Own("pixelpup/back"), GbaFormats.Png, File("assets/pixelpup-back.png"));
        mod.Resources.Add(mod, Own("pixelpup/shiny"), GbaFormats.Png, File("assets/pixelpup-shiny.png"));
        mod.Resources.Add(mod, Own("pixelpup/icon"), GbaFormats.Tiles4bpp, File("assets/pixelpup-icon.4bpp"));

        mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/torchic/front"), GbaFormats.Png, File("assets/torchic-front.png"));
        mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/mudkip/front"), GbaFormats.Png, File("assets/mudkip-front-a.png"));
        mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/bulbasaur/front"), GbaFormats.Png, File("assets/wrong-size.png"));

        var key = game.Content.Add(ExpansionContent.Species, "pixelpup", row => row
            .CopyFrom("SPECIES_EEVEE")
            // Eevee's form and evolution tables name Eevee and its forms; a new species has none of its own
            .SetPointer("formSpeciesIdTable", 0)
            .SetPointer("formChangeTable", 0)
            .SetPointer("evolutions", 0)
            .SetText("speciesName", "PIXELPUP")
            .FrontPic(Own("pixelpup/front"))
            .BackPic(Own("pixelpup/back"))
            .Palette(Own("pixelpup/front"))
            .ShinyPalette(Own("pixelpup/shiny"), Own("pixelpup/front"))
            .Icon(Own("pixelpup/icon"), iconPalette: 0));
        mod.Log.Info($"PIXELPUP declared as {key}.");
    }
}
