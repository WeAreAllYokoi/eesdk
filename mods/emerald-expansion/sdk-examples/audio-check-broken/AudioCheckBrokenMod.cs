using ADMG101.ModApi.Audio;

namespace EmeraldExpansion.SdkExamples.AudioCheckBroken;

/// <summary>Fault injection: the Oldale Town theme replaced by a source that throws after one second.</summary>
public sealed class AudioCheckBrokenMod : IMod
{
    public void Load(Mod mod) =>
        mod.Audio.Replace(mod, ModKey.Parse("game:music/oldale"), AudioSlot.Music, () => new FailingTone());

    /// <summary>A 2000 Hz tone at 32000 Hz that throws once it has played 32000 frames.</summary>
    private sealed class FailingTone : IAudioSource
    {
        private const int Rate = 32000;
        private long _frames;

        public int SampleRate => Rate;

        public int Render(Span<float> interleavedStereo)
        {
            if (_frames >= Rate)
            {
                throw new InvalidOperationException("audio-check-broken's decoder failed (deliberately, after one second).");
            }

            for (int i = 0; i < interleavedStereo.Length; i += 2)
            {
                interleavedStereo[i] = interleavedStereo[i + 1] = 0.3f * MathF.Sin(2 * MathF.PI * 2000 * (_frames++ % Rate) / Rate);
            }

            return interleavedStereo.Length / 2;
        }
    }
}
