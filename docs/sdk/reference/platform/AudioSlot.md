# AudioSlot

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

What a playback path is for.

## `AudioSlot`

```csharp
public enum AudioSlot
```

What a playback path is for. Each one has at most one owner at a time. See [`IAudioMixer`](IAudioMixer.md).

| Value | Number | Meaning |
|---|---|---|
| `Music` | 0 | The background music. |
| `SoundEffect` | 1 | Sound effects. |
| `Voice` | 2 | Creature cries and voices. |
| `Ambient` | 3 | Ambient loops. |
