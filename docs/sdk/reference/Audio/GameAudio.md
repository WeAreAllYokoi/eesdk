# GameAudio.cs

Source: `src/EmeraldExpansion.Sdk/Audio/GameAudio.cs`. Namespace: `EmeraldExpansion.Sdk.Audio`.

How a mod's replacement for one of the game's sounds gets heard instead of the game's. A mod doesn't call anything
here: it claims a sound with `mod.Audio.Replace`, and this class does the rest. [Audio](https://github.com/WeAreAllYokoi/eesdk/wiki/Audio) has
the steps.

## `GameAudio`

```csharp
public static class GameAudio
```

Routes the game's sounds through the host's mixer.

When the game starts a song or cry that a mod replaces, the replacement plays in the host's mixer and the game's own
playback of it is silenced. Everything else, the game plays itself. Nothing is hooked unless some mod replaces or adds
a sound. Without that, the game runs and sounds exactly as it does without mods. Reading and writing the sound engine's
memory costs the game no cycles.

The routing works in three parts.

**Starts.** The SDK wraps the game's song starts (`m4aSongNumStart`, plus `m4aSongNumStartOrChange` and `MPlayStart`
when the build has them) and its cry start (`PlayCryInternal`). After a start has run, the SDK looks up the player it
started and the sound's key and slot in [`GameSounds`](GameSounds.md#gamesounds). Then it asks the mixer to play the
winning route. If a mod replaces the sound, the replacement plays. If not, the game's own route takes the slot, which
stops any mod sound playing there. Only the outermost start is routed, so a start that calls another counts once. A
start the engine refused, because the player was busy with a higher-priority song, routes nothing. A song the catalog
doesn't name is routed under `game:sound/unnamed-<header address in hex>` in two cases: a song number the table gives
the music or a sound effect player, and an `MPlayStart` on one of the game's players. A song number outside the table,
or one the table gives any other player, routes nothing.

**Silencing.** While a mod's sound plays in a slot, the game's players for that slot keep running exactly as before:
the same notes, timing and status. Only their output is zero. The SDK wraps the engine's `TrkVolPitSet`, and after it
works out a track's left and right volume, sets both to 0. Those two values only set how loud the track's notes
come out, so the game's state, timing and random numbers are unaffected. When the slot belongs to the game again, the SDK marks the
tracks for a volume update and the engine restores their volume. The game's sound comes back from wherever it has got
to.

**Following.** Once each VBlank (the SDK wraps `m4aSoundMain`), a replacement follows its game player's volume. That
includes fades, and the dip while a cry plays. A music replacement pauses while the game pauses the music player, as
it does for a fanfare, and resumes when the game continues it. It stops when the game's song ends or another song
starts. A sound effect or cry replacement plays to its own end, unless the game stops its player or starts another
sound in that slot.

**Warnings.** The SDK checks the sound engine's layout in the running game the first time a sound starts. If a player
isn't laid out as expected, routing turns itself off for the rest of the run, the game's sound is unmuted, and a
warning is logged. These problems are logged as warnings and never stop the game:

- a replacement of a key the build has no sound by, logged as "never plays". A `game:sound/unnamed-...` key isn't
  logged: it plays when that song starts, because the start is routed under that key.
- a replacement claimed in a slot other than the one the game plays the sound in (it never plays)
- a sound two or more mods replace (the mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins)
- a build without one of the functions it hooks
- the SDK's built-in mod not being loaded

In each case where routing doesn't happen, the game plays its own sounds, and mods' own sounds still play.

### `GameAudio.Install(GameSounds, IGameSurface, IAudioMixer, Action<string>, Action<string>)`

```csharp
public static void Install(GameSounds sounds, IGameSurface surface, IAudioMixer mixer, Action<string> info, Action<string> warn)
```

Arranges for the game's sounds to be routed through `mixer` when the game starts. The host calls it once, straight
after [`GameSounds.Install`](GameSounds.md#gamesoundsinstallgameapidescriptor-funcstring-uint-ienumerablestring-name-uint-address-readonlymemorybyte-actionstring).
A mod doesn't call it.

| Parameter | Type | Meaning |
|---|---|---|
| `sounds` | `GameSounds` | The catalog of the game's sounds. |
| `surface` | `IGameSurface` | The running game's functions, which the hooks are attached through. |
| `mixer` | `IAudioMixer` | The host's mixer, which plays replacements. |
| `info` | `Action<string>` | Receives a line for each replaced sound and for what was hooked. `null` discards them. |
| `warn` | `Action<string>` | Receives the problems listed under [`GameAudio`](#gameaudio). `null` discards them. |

**When it fires:** the hooks go in as the game starts (`Relocations.Freezing`), once every mod has made its claims,
and only if some mod replaces or adds a sound.

**Warnings.** Throws `ArgumentNullException` if `sounds`, `surface` or `mixer` is null. If setting up the routing at
the start of the game throws an `ArgumentException` (including `ArgumentOutOfRangeException`),
`InvalidOperationException` or `NotSupportedException`, that's caught and logged as a warning, and the game plays its
own sounds.
