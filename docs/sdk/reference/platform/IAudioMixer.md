# IAudioMixer

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

The host's mixer, which plays mods' native sounds next to the game's own.

## `IAudioMixer`

```csharp
public interface IAudioMixer
```

The host's mixer, which plays native sources next to the game's output, and holds each slot's owner. Game SDKs and mods
get it as a service the host's built-in mod provides. See [`Mod.GetServices`](Mod.md#modgetservicest).

### `IAudioMixer.Play(AudioRoute, float)`

```csharp
void Play(AudioRoute route, float volume = 1)
```

Plays a route in its slot, and stops what played there, on either path. A route the game plays only claims the slot.

| Parameter | Type | Meaning |
|---|---|---|
| `route` | `AudioRoute` | What to play. See [`AudioRoute`](AudioRoute.md). |
| `volume` | `float` | The volume, from 0 to 1. |

**Default:** `volume` is 1.

### `IAudioMixer.Stop(AudioSlot)`

```csharp
void Stop(AudioSlot slot)
```

Stops a slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `AudioSlot` | The slot. See [`AudioSlot`](AudioSlot.md). |

### `IAudioMixer.Playing(AudioSlot)`

```csharp
AudioRoute? Playing(AudioSlot slot)
```

What's playing in a slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `AudioSlot` | The slot. |

**Returns:** the route, or `null` if nothing plays there.

### `IAudioMixer.SetVolume(AudioSlot, float, TimeSpan)`

```csharp
void SetVolume(AudioSlot slot, float volume, TimeSpan fade = default(TimeSpan))
```

Sets the volume of the native source playing in a slot, reaching it over `fade`, or at once when that's zero. Nothing
happens when the game, or nothing, plays there.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `AudioSlot` | The slot. |
| `volume` | `float` | The volume, from 0 to 1. |
| `fade` | `TimeSpan` | How long to take. |

**Default:** `fade` is zero.

### `IAudioMixer.SetPaused(AudioSlot, bool)`

```csharp
void SetPaused(AudioSlot slot, bool paused)
```

Pauses or resumes the native source playing in a slot. A paused source keeps its place, and adds nothing to the output.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `AudioSlot` | The slot. |
| `paused` | `bool` | `true` to pause it. |

### `IAudioMixer.FadeOut(AudioSlot, TimeSpan)`

```csharp
void FadeOut(AudioSlot slot, TimeSpan fade)
```

Fades the native source playing in a slot out, then stops it.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `AudioSlot` | The slot. |
| `fade` | `TimeSpan` | How long to take. |
