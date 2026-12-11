# GameSounds.cs

Source: `src/EmeraldExpansion.Sdk/Audio/GameSounds.cs`. Namespace: `EmeraldExpansion.Sdk.Audio`.

The catalog of the game's sounds. The SDK gives every song, sound effect and cry a key, such as
`game:music/route101`, which a mod uses to replace it. [Audio](https://github.com/WeAreAllYokoi/eesdk/wiki/Audio) shows how.

## `GameSound`

```csharp
public sealed record GameSound
```

One of the game's sounds: its key, the slot the game plays it in, and where the game keeps it.

### `GameSound(ModKey, AudioSlot, uint, IReadOnlyList<int>)`

```csharp
public GameSound(ModKey Key, AudioSlot Slot, uint Header, IReadOnlyList<int> Songs)
```

Describes a sound. The SDK makes these when it builds the catalog; a mod gets them from
[`GameSounds.TryGet`](#gamesoundstrygetmodkey-gamesound) or [`GameSounds.All`](#gamesoundsall).

| Parameter | Type | Meaning |
|---|---|---|
| `Key` | `ModKey` | Its key, such as `game:music/route101`. |
| `Slot` | `AudioSlot` | The slot the game plays it in. |
| `Header` | `uint` | Where its song header is, or 0 for a cry. |
| `Songs` | `IReadOnlyList<int>` | Its numbers in the song table, or none for a cry. |

### `GameSound.Key`

```csharp
public ModKey Key { get; init; }
```

The sound's key. A mod passes it to `mod.Audio.Replace` to replace the sound.

Set when the object is created (`init`), read-only after that.

### `GameSound.Slot`

```csharp
public AudioSlot Slot { get; init; }
```

The slot the game plays the sound in. A replacement must claim the same slot, or it never plays.

- `AudioSlot.Music`: songs the music player plays.
- `AudioSlot.SoundEffect`: songs the three sound effect players play, which covers sound effects and fanfares.
- `AudioSlot.Voice`: cries.

Set when the object is created (`init`), read-only after that.

### `GameSound.Header`

```csharp
public uint Header { get; init; }
```

The ROM address of the sound's song header. A cry has 0 here, because the game plays every cry through one song that
it rewrites for each species.

Set when the object is created (`init`), read-only after that.

### `GameSound.Songs`

```csharp
public IReadOnlyList<int> Songs { get; init; }
```

The sound's numbers in the song table: the values of its `MUS_` or `SE_` constants. A song the table lists under
several numbers has all of them here. A cry has none.

Set when the object is created (`init`), read-only after that.

## `GameSounds`

```csharp
public sealed class GameSounds
```

The game's sounds by key.

The host builds the catalog while it prepares the game, before mods load. It names the sounds of the running build
from three sources: the song table, the names of the song headers it points at, and the build's species. These are
the keys:

| Key | What it is | Usual slot |
|---|---|---|
| `game:music/<name>` | A `mus_` song the music player plays. `mus_route101` is `game:music/route101`. | `Music` |
| `game:fanfare/<name>` | A `mus_` song a sound effect player plays: the jingles, such as `game:fanfare/level-up`. | `SoundEffect` |
| `game:sfx/<name>` | An `se_` song, such as `game:sfx/select`. | `SoundEffect` |
| `game:sfx/ph-<name>` | A `ph_` phoneme song. | `SoundEffect` |
| `game:cry/<species>` | A species' cry, such as `game:cry/torchic`. | `Voice` |

The slot comes from the player the song table assigns. The key's prefix comes from the header's symbol for `se_` and
`ph_` songs, and from the slot for `mus_` songs: `music/` for the music player, `fanfare/` for a sound effect player.
So an `se_` song the table gave to the music player would be `game:sfx/...` in `Music`. Check
[`GameSound.Slot`](#gamesoundslot) when it matters.

A name is the header's symbol without its prefix, in lower case with hyphens for underscores, so `mus_level_up` is
`level-up`. A header with more than one `mus_`, `se_` or `ph_` symbol is named after the first of them in ordinal
order. A species' name is its `SPECIES_` constant without the prefix, in the same form. These aren't named: the
dummy songs, which play nothing; songs whose header has no `mus_`, `se_` or `ph_` symbol; and songs the table assigns
to a player other than the music and sound effect players.

**Warnings.** Whenever the host doesn't install the catalog, `Current` stays `null`. That happens when the host has no
API descriptor or stored ROM for the game, which isn't logged, and when naming fails, which the host logs as an
error. Replacements of the game's sounds are then never heard, but sounds that mods add still play.

### `GameSounds.Current`

```csharp
public static GameSounds? Current { get; }
```

The catalog the host installed, or `null` whenever the host didn't install it (see [`GameSounds`](#gamesounds)).

Read-only.

**Example:**

```csharp
if (GameSounds.Current?.TryGet(ModKey.Parse("game:music/route101"), out var song) == true)
{
    mod.Log.Info($"{song.Key} plays in {song.Slot}, song numbers {string.Join(", ", song.Songs)}.");
}
```

### `GameSounds.All`

```csharp
public IReadOnlyCollection<GameSound> All { get; }
```

Every sound in the catalog, cries included.

Read-only.

### `GameSounds.TryGet(ModKey, GameSound?)`

```csharp
public bool TryGet(ModKey key, out GameSound? sound)
```

Looks up one of the game's sounds by key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The key, such as `game:sfx/select`. |
| `sound` | `GameSound?` | The sound, when there is one; otherwise `null`. |

**Returns:** `true` if the catalog has a sound by that key.

### `GameSounds.CryKey(uint)`

```csharp
public ModKey? CryKey(uint species)
```

The key of a species' cry.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `uint` | The species ID. |

**Returns:** `game:cry/<species>`, or `null` for an ID the build doesn't name. `SPECIES_NONE` has no cry.

### `GameSounds.Install(GameApiDescriptor, Func<string, uint?>, IEnumerable<(string Name, uint Address)>, GameImage, Action<string>)`

```csharp
public static GameSounds Install(GameApiDescriptor descriptor, Func<string, uint?> address, IEnumerable<(string Name, uint Address)> dataSymbols, GameImage rom, Action<string> log)
```

Builds the catalog from the ROM. The host calls this once, before mods load; a mod doesn't need to. Installing again
replaces `Current`.

It reads the song table and the player table from `rom`, in the cartridge or an extended ROM's data, finds each song's
player and slot, and names the song from its header's symbol. It stops at the end of the table, or at the first row
whose header isn't in the game's data. At the end it logs how many songs, fanfares, sound effects and cries it named.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor, which gives the species names. |
| `address` | `Func<string, uint?>` | Looks up a data symbol's address, returning `null` when the build has none by that name. |
| `dataSymbols` | `IEnumerable<(string Name, uint Address)>` | Every data symbol and its address, used to name the song headers. |
| `rom` | `GameImage` | The validated ROM by the game's addresses ([`IPluginContext.StoredGame`](../platform/IPluginContext.md#iplugincontextstoredgame)). |
| `log` | `Action<string>` | Receives the totals. |

**Returns:** the catalog, which is also `Current` from then on.

**Warnings.** It throws `NotSupportedException` if the build lacks any of the symbols it needs: `gSongTable`,
`gMPlayTable`, `gMPlayInfo_BGM`, `gMPlayInfo_SE1` to `gMPlayInfo_SE3`, `gPokemonCryMusicPlayers` and
`gMPlay_PokemonCry`. It also throws `NotSupportedException` if the song table names no songs at all, and
`ArgumentNullException` if `descriptor`, `rom`, `address` or `dataSymbols` is null.

### `GameSounds.Install(GameApiDescriptor, Func<string, uint?>, IEnumerable<(string Name, uint Address)>, ReadOnlyMemory<byte>, Action<string>)`

```csharp
public static GameSounds Install(GameApiDescriptor descriptor, Func<string, uint?> address, IEnumerable<(string Name, uint Address)> dataSymbols, ReadOnlyMemory<byte> rom, Action<string> log)
```

The same, for a plain ROM's bytes: `rom` is read as a cartridge, its first 32 MiB at `0x08000000`, with no extended
data, as the `GameImage` overload reads an image with no segments. Pass a `GameImage` for an extended ROM.

Builds the catalog from the ROM. The host calls this once, before mods load; a mod doesn't need to. Installing again
replaces `Current`.

It reads the song table and the player table from `rom`, finds each song's player and slot, and names the song from
its header's symbol. It stops at the end of the table, or at the first row whose header isn't in the ROM. At the end
it logs how many songs, fanfares, sound effects and cries it named.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor, which gives the species names. |
| `address` | `Func<string, uint?>` | Looks up a data symbol's address, returning `null` when the build has none by that name. |
| `dataSymbols` | `IEnumerable<(string Name, uint Address)>` | Every data symbol and its address, used to name the song headers. |
| `rom` | `ReadOnlyMemory<byte>` | The validated ROM (`Recomp.StoredROM`). |
| `log` | `Action<string>` | Receives the totals. |

**Returns:** the catalog, which is also `Current` from then on.

**Warnings.** It throws `NotSupportedException` if the build lacks any of the symbols it needs: `gSongTable`,
`gMPlayTable`, `gMPlayInfo_BGM`, `gMPlayInfo_SE1` to `gMPlayInfo_SE3`, `gPokemonCryMusicPlayers` and
`gMPlay_PokemonCry`. It also throws `NotSupportedException` if the song table names no songs at all, and
`ArgumentNullException` if `descriptor`, `address` or `dataSymbols` is null.

### `GameSounds.Slug(string)`

```csharp
public static string Slug(string name)
```

Turns a name into the form used in keys.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name, such as `ROUTE_101` or `route101`. |

**Returns:** the name in lower case, with underscores as hyphens: `route-101`, `route101`.
