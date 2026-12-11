using ADMG101.ModApi.Audio;

namespace EmeraldExpansion.SdkExamples.AudioCheckRival;

/// <summary>Verification: a replacement of the Route 101 theme below audio-check's in the list (<c>load_below</c>), which audio-check's must beat.</summary>
public sealed class AudioCheckRivalMod : IMod
{
    public void Load(Mod mod)
    {
        var theme = ModKey.Parse("audio-check-rival:theme");
        mod.Resources.Add(mod, theme, AudioFormats.Ogg, () => mod.ReadFile("assets/rival-theme.ogg"));
        mod.Audio.Replace(mod, ModKey.Parse("game:music/route101"), AudioSlot.Music, mod.Audio.ClipFromResource(theme));
    }
}
