# IAudioRouting

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Audio`.

The game's and mods' sounds: which mod replaces or adds each one and plays it in which slot, and the sound files mods
ship. A mod gets it as [`Mod.Audio`](Mod.md#modaudio); a game SDK reads it through `IPluginContext.AudioRouting` to route
the game's sounds as they start.

## `IAudioRouting`

```csharp
public interface IAudioRouting
```

Which sounds mods replace or add, by key and slot, and which mod wins each, and the sound files they play. The host keeps the claims. A mod gets it as [`Audio`](Mod.md#modaudio); a game SDK reads it to route the game's sounds as they start.

A mod that is taken away takes its sounds and replacements with it; what it was playing stops.

### `IAudioRouting.Replace(Mod, ModKey, AudioSlot, Func<IAudioSource>)`

```csharp
void Replace(Mod owner, ModKey sound, AudioSlot slot, Func<IAudioSource> source)
```

Replaces one of the game's sounds, or another mod's, with a native source.

**Example:**

```csharp
var theme = ModKey.Of(mod.Manifest.Id, "music/theme");
mod.Resources.Add(mod, theme, AudioFormats.Ogg, () => mod.ReadFile("assets/theme.ogg"));
mod.Audio.Replace(mod, ModKey.Parse("game:music/route101"), AudioSlot.Music, mod.Audio.ClipFromResource(theme));
```

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | The mod that replaces it. |
| `sound` | `ModKey` | The sound's key, such as `game:music/route101`. |
| `slot` | `AudioSlot` | The slot the replacement plays in. |
| `source` | `Func<IAudioSource>` | Makes a new source each time the sound starts. |

**Warnings.** Throws `ArgumentException`: the sound is the mod's own; use [`Add`](#iaudioroutingaddmod-modkey-audioslot-funciaudiosource).

### `IAudioRouting.Add(Mod, ModKey, AudioSlot, Func<IAudioSource>)`

```csharp
void Add(Mod owner, ModKey sound, AudioSlot slot, Func<IAudioSource> source)
```

Adds a sound of the mod's own.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | The mod that adds it. |
| `sound` | `ModKey` | The sound's key, in the mod's namespace. |
| `slot` | `AudioSlot` | The slot it plays in. |
| `source` | `Func<IAudioSource>` | Makes a new source each time the sound starts. |

**Warnings.** Throws `ArgumentException`: the sound is not in the mod's namespace.

### `IAudioRouting.OpenClip(byte[], string, AudioLoop?)`

```csharp
IAudioSource OpenClip(byte[] data, string format, AudioLoop? loop = null)
```

A source playing `data`, a sound file in `format` ([`AudioFormats`](AudioFormats.md#audioformats)). With no `loop`, the clip uses its file's own loop points (the first loop of a WAV's `smpl` chunk, or an Ogg file's `LOOPSTART` with `LOOPLENGTH` or `LOOPEND`, in frames), and plays once when it has none.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `byte[]` | The file's bytes. |
| `format` | `string` | Its format: [`AudioFormats.Wav`](AudioFormats.md#audioformatswav) or [`AudioFormats.Ogg`](AudioFormats.md#audioformatsogg). |
| `loop` | `AudioLoop?` | Where it loops, or null for the file's own loop points. See [`AudioLoop`](AudioLoop.md). |

**Returns:** A source that plays the file from its start, looping as `loop` or the file's loop points say. A WAV is decoded whole now; an Ogg file is decoded as it plays.

**Warnings.** Throws `InvalidDataException`: the file is not a playable file of that format. Throws `NotSupportedException`: the format is not one of [`AudioFormats`](AudioFormats.md#audioformats).

### `IAudioRouting.ClipFromResource(ModKey, AudioLoop?)`

```csharp
Func<IAudioSource> ClipFromResource(ModKey key, AudioLoop? loop = null)
```

A source factory for [`Replace`](#iaudioroutingreplacemod-modkey-audioslot-funciaudiosource) and [`Add`](#iaudioroutingaddmod-modkey-audioslot-funciaudiosource) that plays the resource registered as `key`, in the winning claim's format, read the first time it plays and kept while that claim stands. It throws `KeyNotFoundException` when the sound starts if nothing is registered under the key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The sound file's resource key. |
| `loop` | `AudioLoop?` | Where it loops, or null for the file's own loop points. |

**Returns:** The factory, for [`Replace`](#iaudioroutingreplacemod-modkey-audioslot-funciaudiosource) or [`Add`](#iaudioroutingaddmod-modkey-audioslot-funciaudiosource).

### `IAudioRouting.Resolve(ModKey, AudioSlot)`

```csharp
AudioRoute Resolve(ModKey sound, AudioSlot slot)
```

Who plays `sound` when it starts in `slot`. For a game sound, the winning replacement among those that claimed that slot plays it; in a slot no replacement claimed, the game plays it. A mod's own sound plays in the slot it was added for, and with no source left resolves to nothing to play ([`Source`](AudioRoute.md#audioroutesource) null).

| Parameter | Type | Meaning |
|---|---|---|
| `sound` | `ModKey` | The sound's key. |
| `slot` | `AudioSlot` | The slot it starts in. |

**Returns:** The route: the winning source, or the game's own sound.

### `IAudioRouting.Conflicts()`

```csharp
IReadOnlyList<ModKeyConflict> Conflicts()
```

Sounds two or more mods replace, and which one plays: the mod highest in the player's list.

**Returns:** The contested sounds, each with the mod that plays it.

### `IAudioRouting.Keys()`

```csharp
IReadOnlyList<ModKey> Keys()
```

Every sound some mod replaces or adds.

**Returns:** The sounds' keys.

### `IAudioRouting.ClaimsOf(ModKey)`

```csharp
IReadOnlyList<(string Owner, AudioSlot Slot)> ClaimsOf(ModKey sound)
```

The claims on `sound`, winner first (the player's order): who claimed it and in which slot.

| Parameter | Type | Meaning |
|---|---|---|
| `sound` | `ModKey` | The sound's key. |

**Returns:** The claims, the winner first.
