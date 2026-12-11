# IAudioSource

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

Sound a mod makes itself. [`mod.Audio.OpenClip`](IAudioRouting.md#iaudioroutingopenclipbyte-string-audioloop) makes these from sound files; implement it to
generate or stream sound of your own.

## `IAudioSource`

```csharp
public interface IAudioSource
```

Sound a mod plays natively, which the host's mixer adds to the game's own output.

The mixer resamples the source to the game's output rate, scales it by its volume and adds it in. A source runs on the
game's thread, inside the game's audio output, so it must not touch the game's state, and what it renders never
reaches the game. A source that throws is retired: the mixer stops it, and its sound goes to the next replacement or
the game from then on.

**Example:**

```csharp
// A quiet 440 Hz tone for one second
sealed class Tone : IAudioSource
{
    private int _frame;
    public int SampleRate => 48_000;

    public int Render(Span<float> interleavedStereo)
    {
        int frames = Math.Min(interleavedStereo.Length / 2, SampleRate - _frame);
        for (int i = 0; i < frames; i++, _frame++)
            interleavedStereo[i * 2] = interleavedStereo[i * 2 + 1] = 0.2f * MathF.Sin(2 * MathF.PI * 440 * _frame / SampleRate);
        return frames;
    }
}
```

### `IAudioSource.Render(Span<float>)`

```csharp
int Render(Span<float> interleavedStereo)
```

Fills the next frames of sound.

| Parameter | Type | Meaning |
|---|---|---|
| `interleavedStereo` | `Span<float>` | Where to write, as left, right, left, right, each from -1 to 1. |

**Returns:** how many frames it wrote. Fewer than the span holds means the sound has ended, and its slot is freed.

### `IAudioSource.SampleRate`

```csharp
int SampleRate { get; }
```

The source's sample rate in hertz. The mixer resamples it to the game's output rate.

Read-only.
