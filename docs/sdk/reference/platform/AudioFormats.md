# AudioFormats

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

The names of the sound file formats the runtime plays. Use one as the `format` when you register a sound file in the
[resource store](IResourceStore.md#iresourcestore).

## `AudioFormats`

```csharp
public static class AudioFormats
```

The resource formats of sound files a mod ships.

### `AudioFormats.Wav`

```csharp
public const string Wav = "wav"
```

A RIFF WAVE file: 8, 16, 24 or 32-bit integer PCM, or 32-bit float. A mono file plays in both channels. A file with more
than two channels plays its first two.

### `AudioFormats.Ogg`

```csharp
public const string Ogg = "ogg"
```

An Ogg Vorbis file.
