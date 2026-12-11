# AudioRoute

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

Who plays a sound: the game, or a mod's replacement. The Emerald Expansion SDK routes sounds through
[`GameAudio`](../Audio/GameAudio.md).

## `AudioRoute`

```csharp
public sealed record AudioRoute
```

Who plays a sound: the game's own sound engine, or a mod's native source, through the host's
[mixer](IAudioMixer.md).

### `AudioRoute(ModKey, AudioSlot, string?, Func<IAudioSource>?)`

```csharp
public AudioRoute(ModKey Sound, AudioSlot Slot, string? Owner, Func<IAudioSource>? Source)
```

Describes a route.

| Parameter | Type | Meaning |
|---|---|---|
| `Sound` | `ModKey` | The sound's key. |
| `Slot` | `AudioSlot` | Its playback path. |
| `Owner` | `string?` | The mod whose replacement plays, or `null`. |
| `Source` | `Func<IAudioSource>?` | Makes the mod's source, or `null`. |

### `AudioRoute.Sound`

```csharp
public ModKey Sound { get; init; }
```

The sound's key, such as `game:music/route101`. See [`ModKey`](ModKey.md).

Set when the object is created (`init`), read-only after that.

### `AudioRoute.Slot`

```csharp
public AudioSlot Slot { get; init; }
```

Its playback path. See [`AudioSlot`](AudioSlot.md).

Set when the object is created (`init`), read-only after that.

### `AudioRoute.Owner`

```csharp
public string? Owner { get; init; }
```

The ID of the mod whose replacement plays, or `null` when the game plays the sound itself.

Set when the object is created (`init`), read-only after that.

### `AudioRoute.Source`

```csharp
public Func<IAudioSource>? Source { get; init; }
```

Makes the mod's source, or `null` when the game plays the sound.

Set when the object is created (`init`), read-only after that.

### `AudioRoute.IsGame`

```csharp
public bool IsGame { get; }
```

Whether the game's own engine plays it: a game sound no mod replaces.

Read-only.
