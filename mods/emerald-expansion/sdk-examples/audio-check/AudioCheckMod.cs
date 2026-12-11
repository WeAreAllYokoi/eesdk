using ADMG101.ModApi.Audio;
using ADMG101.ModApi.Input;

namespace EmeraldExpansion.SdkExamples.AudioCheck;

/// <summary>
/// Verification: a looping Ogg Vorbis replacement of the Route 101 theme (above audio-check-rival's in the list, so it wins), a WAV replacement of Torchic's cry,
/// and a chime of the mod's own that F7 (a global action) plays in the sound effect slot.
/// </summary>
public sealed class AudioCheckMod : IMod
{
    public static readonly ModKey Theme = ModKey.Parse("game:music/route101");
    public static readonly ModKey Cry = ModKey.Parse("game:cry/torchic");
    public static readonly ModKey Chime = ModKey.Parse("audio-check:chime");
    public static readonly ModKey PlayChime = ModKey.Parse("audio-check:play-chime");
    private long _chimes;

    public void Load(Mod mod)
    {
        Func<byte[]> File(string path) => () => mod.ReadFile(path);

        // Sound files are resources of the mod's own; the routes play them from the store, looping where the files say
        var theme = ModKey.Parse("audio-check:theme");
        var cry = ModKey.Parse("audio-check:torchic-cry");
        mod.Resources.Add(mod, theme, AudioFormats.Ogg, File("assets/theme.ogg"));
        mod.Resources.Add(mod, cry, AudioFormats.Wav, File("assets/cry.wav"));
        mod.Resources.Add(mod, Chime, AudioFormats.Wav, File("assets/chime.wav"));
        mod.Audio.Replace(mod, Theme, AudioSlot.Music, mod.Audio.ClipFromResource(theme));
        mod.Audio.Replace(mod, Cry, AudioSlot.Voice, mod.Audio.ClipFromResource(cry));
        mod.Audio.Add(mod, Chime, AudioSlot.SoundEffect, mod.Audio.ClipFromResource(Chime));
        mod.Input.Declare(mod, new InputAction(PlayChime, "Play the chime", [new InputControl("key:F7")], Global: true));

        // The host's mixer comes from the SDK's built-in mod once the game starts; presses are counted on the game thread
        mod.FrameFinished += () =>
        {
            long presses = mod.Input.PressCount(PlayChime);
            for (; _chimes < presses; _chimes++)
            {
                if (mod.GetServices<IAudioMixer>().FirstOrDefault() is { } mixer)
                {
                    mixer.Play(mod.Audio.Resolve(Chime, AudioSlot.SoundEffect));
                    mod.Log.Info("Chime played.");
                }
            }
        };
    }
}
