# AudioLoop

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

Where a sound clip loops. Pass one to [`OpenClip`](IAudioRouting.md#iaudioroutingopenclipbyte-string-audioloop) or [`ClipFromResource`](IAudioRouting.md#iaudioroutingclipfromresourcemodkey-audioloop) to override the file's own loop.

## `AudioLoop`

```csharp
public sealed record AudioLoop
```

Where a clip loops, counted in frames from its start: when it reaches [`End`](#audioloopend), it goes back to
[`Start`](#audioloopstart), for as long as it plays. A frame is one sample per channel, so at 44,100 Hz a second is
44,100 frames.

**Example:**

```csharp
// A one-bar intro, then loop from bar two to the end
mod.Audio.ClipFromResource(theme, new AudioLoop(Start: 96_000, End: 0));
```

### `AudioLoop(long, long)`

```csharp
public AudioLoop(long Start, long End)
```

Describes a loop.

| Parameter | Type | Meaning |
|---|---|---|
| `Start` | `long` | The first frame of the loop. |
| `End` | `long` | The frame after the loop's last one, or 0 for the end of the clip. |

### `AudioLoop.Start`

```csharp
public long Start { get; init; }
```

The first frame of the loop. A negative value means the clip doesn't loop, as in [`None`](#audioloopnone).

Set when the object is created (`init`), read-only after that.

### `AudioLoop.End`

```csharp
public long End { get; init; }
```

The frame after the loop's last one, or 0 for the end of the clip.

Set when the object is created (`init`), read-only after that.

### `AudioLoop.None`

```csharp
public static AudioLoop None { get; }
```

Plays the clip once, even when its file has loop points.

Read-only.

### `AudioLoop.Whole`

```csharp
public static AudioLoop Whole { get; }
```

Loops the whole clip, from its first frame to its last.

Read-only.
