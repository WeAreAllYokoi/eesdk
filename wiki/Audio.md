A mod can replace the game's music, sound effects and cries with sound files of its own, and play sounds the game
doesn't have. The game's sound engine keeps running underneath: while your sound plays, the game's version of it is
only muted, so the game's timing and state are unchanged.

## Replace one of the game's sounds

1. Find the sound's key and slot in the [catalog](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Audio/GameSounds.md#gamesounds). Music is
   `game:music/<name>` in the `Music` slot, fanfares and sound effects are `game:fanfare/<name>` and
   `game:sfx/<name>` in `SoundEffect`, and cries are `game:cry/<species>` in `Voice`. The name comes from the build's
   song: `mus_route101` is `game:music/route101`.
2. Register your file in the [resource store](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceStore.md#iresourcestore) under a key of your
   own, as a WAV or an Ogg Vorbis file ([`AudioFormats`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/AudioFormats.md#audioformats)).
3. Claim the sound with [`mod.Audio.Replace`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IAudioRouting.md#iaudioroutingreplacemod-modkey-audioslot-funciaudiosource),
   in the same slot the game plays it in:

```csharp
var theme = ModKey.Of(mod.Manifest.Id, "route101");
mod.Resources.Add(mod, theme, AudioFormats.Ogg, () => mod.ReadFile("sound/route101.ogg"));
mod.Audio.Replace(mod, ModKey.Parse("game:music/route101"), AudioSlot.Music, mod.Audio.ClipFromResource(theme));

var cry = ModKey.Of(mod.Manifest.Id, "torchic-cry");
mod.Resources.Add(mod, cry, AudioFormats.Wav, () => mod.ReadFile("sound/torchic.wav"));
mod.Audio.Replace(mod, ModKey.Parse("game:cry/torchic"), AudioSlot.Voice, mod.Audio.ClipFromResource(cry));
```

Do this in `Load`. The game hooks its sound starts as it starts, and only if some mod has claimed a sound by then.

Ship the files in your package the way [graphics](Graphics#ship-your-pictures-in-the-package) does, with a
`ModAsset` item for your sound folder.

## How a replacement plays

Your sound follows the game's player for that sound:

- **Music** follows the game's volume, including fades, and dips while a cry plays. It pauses when the game pauses the
  music for a fanfare, and goes on after. It stops when the game's song ends or another song starts.
- **Sound effects and cries** play to their own end, unless the game stops its player or starts another sound in that
  slot.

A mod's sound in a slot mutes the game's sounds in that slot while it plays, and starting another sound in the slot, the
game's or a mod's, stops the mod sound playing there. The game's own sounds can overlap within a slot: sound effects
and fanfares share `SoundEffect`, which has three of the game's players, so a mod sound there mutes all three.
[`GameAudio`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Audio/GameAudio.md#gameaudio) has the details.

## Make music loop

A music file plays once unless it loops. A clip uses its file's own loop points: a WAV's `smpl` loop, or an Ogg file's
`LOOPSTART` with `LOOPLENGTH` or `LOOPEND` comments. To set a loop in code instead, pass an
[`AudioLoop`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/AudioLoop.md#audioloop):

```csharp
mod.Audio.ClipFromResource(theme, AudioLoop.Whole)
```

## Add a sound of your own

A sound the game doesn't have is added with [`mod.Audio.Add`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IAudioRouting.md#iaudioroutingaddmod-modkey-audioslot-funciaudiosource)
under a key in your own namespace. The game never starts it, so your mod plays it through the host's mixer, on the game
thread:

```csharp
var chime = ModKey.Of(mod.Manifest.Id, "chime");
mod.Resources.Add(mod, chime, AudioFormats.Wav, () => mod.ReadFile("sound/chime.wav"));
mod.Audio.Add(mod, chime, AudioSlot.SoundEffect, mod.Audio.ClipFromResource(chime));

game.Events.MapEntered += _ =>
{
    if (mod.GetServices<IAudioMixer>().FirstOrDefault() is { } mixer)
        mixer.Play(mod.Audio.Resolve(chime, AudioSlot.SoundEffect));
};
```

The mixer is there once the game has started. See [`IAudioMixer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IAudioMixer.md#iaudiomixer)
for stopping, fading and pausing a slot. To make sound in code rather than from a file, implement
[`IAudioSource`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IAudioSource.md#iaudiosource).

## When two mods replace the same sound

The replacement of the mod higher in the [load order](Load-order) wins, and the game logs a warning naming both mods. [`mod.Audio.ClaimsOf`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IAudioRouting.md#iaudioroutingclaimsofmodkey) lists every
mod that replaces a sound.

## When it doesn't play

When the game starts, its log has a `Game audio:` line for each sound a mod replaces, and a warning for each
replacement that can't play. None of these stop the game; the game's own sound plays instead.

- The key isn't one the game has, so the replacement never plays.
- The replacement is claimed in another slot than the game plays the sound in.

A file that can't be opened shows up later, the first time the sound starts. The mixer records it as a fault of your
mod and drops the replacement for the rest of the run.
