using ADMG101.ModApi.Audio;

namespace EmeraldExpansion.Sdk.Audio;

/// <summary>
/// Routes the game's sounds through <see cref="IAudioRouting"/>: when the game starts a song or a cry that a mod
/// replaces, the replacement plays in the host's mixer and the game's own playback of it is silenced; anything else the game
/// plays itself.
/// <list type="bullet">
/// <item><b>Starts.</b> The game's song starts (<c>m4aSongNumStart</c>, <c>m4aSongNumStartOrChange</c>, <c>MPlayStart</c>)
/// and cries (<c>PlayCryInternal</c>) are wrapped. After one has run, the player it started is looked up: its sound's key and
/// slot (<see cref="GameSounds"/>) are resolved, and the winning replacement is played in the mixer, or the game's own route
/// claims the slot, which stops a native source playing there.</item>
/// <item><b>Silencing.</b> While a native source plays in a slot, the game's players of that slot keep running exactly as
/// before, notes, timing, status and all, but their tracks' output volumes are zero: the engine's <c>TrkVolPitSet</c> is
/// wrapped, and after it computes a track's left and right volume they are set to 0. Nothing else in the game reads those, so
/// the game's state, timing and random numbers are unaffected. When the slot is the game's again, the tracks are marked for
/// a volume update and the engine restores their volumes, so the game's sound is heard again from where it is.</item>
/// <item><b>Following.</b> Once a VBlank (<c>m4aSoundMain</c> is wrapped), a replacement follows its game player at the
/// player's volume (fades, and the ducking while a cry plays). A music replacement is paused while the game pauses the music
/// player (a fanfare, a stop) and resumed when the game continues it, and stops when the game's song ends or another starts. A
/// sound effect or cry replacement plays to its own end unless the game stops its player or starts another sound in the
/// slot.</item>
/// </list>
/// Nothing is hooked when no mod replaces or adds a sound, so the game runs and sounds exactly as it does without mods. All
/// reads and writes of the engine's memory cost no game cycles.
/// </summary>
public static class GameAudio
{
    private static Router? s_router;

    /// <summary>The routing installed for this run, for diagnostics; null before the game starts or when nothing is hooked.</summary>
    internal static Router? Current => s_router;

    /// <summary>
    /// Routes <paramref name="sounds"/> through <paramref name="mixer"/> when the game starts. The SDK's plugin calls it once, after
    /// <see cref="GameSounds.Install"/>; the hooks go in as the game starts (<see cref="IRelocations.Freezing"/>), when every mod
    /// has made its claims, and only if some mod replaces or adds a sound.
    /// </summary>
    public static void Install(GameSounds sounds, IGameSurface surface, IAudioMixer mixer, Action<string> info, Action<string> warn)
    {
        ArgumentNullException.ThrowIfNull(sounds);
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(mixer);
        info ??= _ => { };
        warn ??= _ => { };
        Guest.Machine.Relocations.Freezing += () =>
        {
            // A failure here would stop the game from starting: the game plays its own sounds instead
            try
            {
                s_router = Router.Start(sounds, surface, mixer, info, warn);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or ArgumentOutOfRangeException)
            {
                s_router = null;
                warn($"Game audio: the game's sounds are not routed: {e.Message}");
            }
        };
    }

    internal sealed class Router
    {
        private static readonly TimeSpan FollowRamp = TimeSpan.FromSeconds(1.0 / 60);
        private static readonly AudioSlot[] Slots = [AudioSlot.Music, AudioSlot.SoundEffect, AudioSlot.Voice];

        private readonly GameSounds _sounds;
        private readonly IAudioMixer _mixer;
        private readonly Action<string> _warn;
        private readonly bool[] _muted = new bool[Enum.GetValues<AudioSlot>().Length];
        private readonly HashSet<uint> _pendingVolume = [];
        private readonly Replacement?[] _replaced = new Replacement?[Enum.GetValues<AudioSlot>().Length];
        private int _starting;
        private bool _checked;
        private bool _disabled;

        internal Router(GameSounds sounds, IAudioMixer mixer, Action<string> warn)
        {
            _sounds = sounds;
            _mixer = mixer;
            _warn = warn;
        }

        /// <summary>Silenced slots, for diagnostics.</summary>
        public IReadOnlyList<AudioSlot> Muted => [.. Slots.Where(slot => _muted[(int)slot])];

        public static Router? Start(GameSounds sounds, IGameSurface surface, IAudioMixer mixer, Action<string> info, Action<string> warn)
        {
            var keys = SdkHost.Context.AudioRouting.Keys();
            if (keys.Count == 0)
            {
                info("Game audio: no mod replaces or adds a sound, so the game's sound engine is not hooked.");
                return null;
            }

            foreach (var key in keys.Where(k => k.IsGame).OrderBy(k => k.ToString(), StringComparer.Ordinal))
            {
                var claims = SdkHost.Context.AudioRouting.ClaimsOf(key);
                if (!sounds.TryGet(key, out var sound))
                {
                    // An unnamed song is keyed by its header (sound/unnamed-<header>) and plays when the game starts that header
                    if (key.ToString().StartsWith("game:sound/unnamed-", StringComparison.Ordinal)) continue;
                    warn($"Game audio: {string.Join(", ", claims.Select(c => c.Owner).Distinct())} replace {key}, which this build has no sound by; it never plays.");
                    continue;
                }

                foreach (var claim in claims.Where(c => c.Slot != sound.Slot))
                {
                    warn($"Game audio: {claim.Owner} replaces {key} in {claim.Slot}, but the game plays it in {sound.Slot}, so that replacement never plays.");
                }

                var winner = claims.FirstOrDefault(c => c.Slot == sound.Slot);
                if (winner.Owner is not null)
                {
                    info($"Game audio: {key} is replaced by {winner.Owner}.");
                }
            }

            foreach (var conflict in SdkHost.Context.AudioRouting.Conflicts())
            {
                warn($"Game audio: {string.Join(" and ", conflict.Others.Prepend(conflict.Winner))} all replace {conflict.Key}. {conflict.Winner} wins because it is higher in the load order.");
            }

            var sdk = SdkHost.Mod.LoadedMods.FirstOrDefault(mod => mod.Manifest.Id == ExpansionSdk.ModId);
            if (sdk is null)
            {
                warn("Game audio: sounds are replaced or added, but the SDK's built-in mod is not loaded, so the game's sounds are not routed.");
                return null;
            }

            var router = new Router(sounds, mixer, warn);
            var functions = SdkHost.Context.CreateFunctions(sdk, null);
            string[] needed = ["m4aSoundMain", "TrkVolPitSet", "m4aSongNumStart", "PlayCryInternal"];
            if (needed.FirstOrDefault(name => !functions.Exists(name)) is { } missing)
            {
                warn($"Game audio: this build has no hookable {missing}, so the game's sounds are not routed; mods' own sounds still play.");
                return null;
            }

            functions.Wrap("m4aSoundMain", (_, next) => router.OnSoundMain(next));
            functions.Wrap("TrkVolPitSet", (context, next) => router.OnTrackVolume(context.Argument(0), context.Argument(1), next));
            functions.Wrap("m4aSongNumStart", (context, next) => router.OnSongStart((int)(context.Argument(0) & 0xFFFF), next));
            functions.Wrap("PlayCryInternal", (context, next) => router.OnCry(context.Argument(0), next));
            foreach (string name in new[] { "m4aSongNumStartOrChange", "MPlayStart" }.Where(functions.Exists))
            {
                if (name == "MPlayStart")
                {
                    functions.Wrap(name, (context, next) => router.OnPlayerStart(context.Argument(0), context.Argument(1), next));
                }
                else
                {
                    functions.Wrap(name, (context, next) => router.OnSongStart((int)(context.Argument(0) & 0xFFFF), next));
                }
            }

            info($"Game audio: {keys.Count} sound(s) replaced or added; the game's sound engine is hooked at m4aSongNumStart, PlayCryInternal, TrkVolPitSet and m4aSoundMain.");
            return router;
        }

        // Once a VBlank: silence or restore slots as the mixer's native sources start and end, run the engine, then follow
        internal void OnSoundMain(Action next)
        {
            if (!_disabled)
            {
                Sync();
            }

            next();
            if (!_disabled)
            {
                Follow();
            }
        }

        // After the engine computes a track's volume, a silenced slot's track gets none
        internal void OnTrackVolume(uint player, uint track, Action next)
        {
            next();
            if (!_disabled && _sounds.SlotOf(player) is { } slot && _muted[(int)slot])
            {
                Guest.Memory.Poke<byte>(track + M4aLayout.VolMR) = 0;
                Guest.Memory.Poke<byte>(track + M4aLayout.VolML) = 0;
            }
        }

        internal void OnSongStart(int number, Action next)
        {
            Starting(next, () =>
            {
                if (_sounds.Song(number) is { } song)
                {
                    Started(song.Player, Guest.Memory.Peek<uint>(song.Player + M4aLayout.SongHeader), song.Key);
                }
            });
        }

        internal void OnPlayerStart(uint player, uint header, Action next)
        {
            Starting(next, () => Started(player, header, _sounds.ByHeader(header)));
        }

        internal void OnCry(uint species, Action next)
        {
            Starting(next, () =>
            {
                uint player = Guest.Memory.Peek<uint>(_sounds.CryPlayerPointer);
                if (_sounds.SlotOf(player) == AudioSlot.Voice)
                {
                    Started(player, Guest.Memory.Peek<uint>(player + M4aLayout.SongHeader), _sounds.CryKey(species));
                }
            });
        }

        // Runs a start; only the outermost start is routed, so a start that calls another is seen once
        private void Starting(Action next, Action started)
        {
            _starting++;
            try
            {
                next();
            }
            finally
            {
                _starting--;
            }

            if (_starting == 0 && !_disabled && CheckLayout())
            {
                started();
            }
        }

        private void Started(uint player, uint header, ModKey? key)
        {
            // The engine refuses a start for a player busy with a higher-priority song: then nothing started
            if (_sounds.SlotOf(player) is not { } slot || Guest.Memory.Peek<uint>(player + M4aLayout.SongHeader) != header
                || Guest.Memory.Peek<uint>(player + M4aLayout.Status) != 0 || Guest.Memory.Peek<uint>(player + M4aLayout.Clock) != 0)
            {
                return;
            }

            var sound = key ?? ModKey.Of(ModKey.Game, $"sound/unnamed-{header:x8}");
            var route = SdkHost.Context.AudioRouting.Resolve(sound, slot);
            _mixer.Play(route);
            _replaced[(int)slot] = route.Source is not null && ReferenceEquals(_mixer.Playing(slot), route)
                ? new Replacement(player, header, route) : null;
        }

        // The engine's layout, checked once in the running game: every player is initialized and has tracks
        private bool CheckLayout()
        {
            if (_checked)
            {
                return true;
            }

            foreach (var (player, _) in _sounds.Players)
            {
                uint ident = Guest.Memory.Peek<uint>(player + M4aLayout.Ident);
                int tracks = Guest.Memory.Peek<byte>(player + M4aLayout.TrackCount);
                uint first = Guest.Memory.Peek<uint>(player + M4aLayout.Tracks);
                if (ident is not (GameSounds.IdNumber or GameSounds.IdNumber + 1) || tracks is < 1 or > M4aLayout.MaxTracks || !Guest.Memory.TryGetSpan(first, M4aLayout.TrackBytes * tracks, out _))
                {
                    _disabled = true;
                    _warn($"Game audio: the sound engine's player at 0x{player:X8} does not have the expected layout (ident 0x{ident:X8}, {tracks} tracks at 0x{first:X8}); the game's sounds are no longer routed.");
                    Array.Clear(_muted);

                    return false;
                }
            }

            _checked = true;
            return true;
        }

        private void Sync()
        {
            foreach (var slot in Slots)
            {
                bool native = _mixer.Playing(slot)?.Source is not null;
                if (native != _muted[(int)slot] && (native ? CheckLayout() : _checked))
                {
                    _muted[(int)slot] = native;
                    foreach (var (player, playerSlot) in _sounds.Players)
                    {
                        if (playerSlot == slot)
                        {
                            _pendingVolume.Add(player);
                        }
                    }
                }
            }

            // A player the game is changing (its ident is not ID_NUMBER) is marked at a later VBlank, as the engine itself waits
            _pendingVolume.RemoveWhere(player =>
            {
                if (Guest.Memory.Peek<uint>(player + M4aLayout.Ident) != GameSounds.IdNumber)
                {
                    return false;
                }

                uint tracks = Guest.Memory.Peek<uint>(player + M4aLayout.Tracks);
                int count = Guest.Memory.Peek<byte>(player + M4aLayout.TrackCount);
                for (int i = 0; i < count; i++)
                {
                    ref byte flags = ref Guest.Memory.Poke<byte>(tracks + (uint)(i * M4aLayout.TrackBytes) + M4aLayout.Flags);
                    if ((flags & M4aLayout.FlagExist) != 0)
                    {
                        flags |= M4aLayout.FlagVolumeChanged;
                    }
                }

                return true;
            });
        }

        private void Follow()
        {
            foreach (var slot in Slots)
            {
                if (_replaced[(int)slot] is not { } replaced)
                {
                    continue;
                }

                if (!ReferenceEquals(_mixer.Playing(slot), replaced.Route))
                {
                    _replaced[(int)slot] = null;
                    continue;
                }

                uint player = replaced.Player;
                if (Guest.Memory.Peek<uint>(player + M4aLayout.Ident) != GameSounds.IdNumber)
                {
                    continue;
                }

                uint status = Guest.Memory.Peek<uint>(player + M4aLayout.Status);
                bool paused = (status & M4aLayout.StatusPause) != 0;
                bool ended = (status & M4aLayout.StatusTracks) == 0 && !paused;
                // Music pauses with its player (a fanfare, then the game continues it); a sound effect or cry the game stops is over
                if (Guest.Memory.Peek<uint>(player + M4aLayout.SongHeader) != replaced.Header || (ended && slot == AudioSlot.Music)
                    || (paused && slot != AudioSlot.Music))
                {
                    _mixer.Stop(slot);
                    _replaced[(int)slot] = null;
                    continue;
                }

                if (paused != replaced.Paused)
                {
                    _mixer.SetPaused(slot, paused);
                    replaced.Paused = paused;
                }

                float volume = PlayerVolume(player);
                if (volume != replaced.Volume)
                {
                    _mixer.SetVolume(slot, volume, FollowRamp);
                    replaced.Volume = volume;
                }
            }
        }

        // The player's volume as its fades and volume controls set it: its first track's volX, 64 at full volume
        private static float PlayerVolume(uint player)
        {
            uint tracks = Guest.Memory.Peek<uint>(player + M4aLayout.Tracks);
            int count = Guest.Memory.Peek<byte>(player + M4aLayout.TrackCount);
            for (int i = 0; i < count; i++)
            {
                uint track = tracks + (uint)(i * M4aLayout.TrackBytes);
                if ((Guest.Memory.Peek<byte>(track + M4aLayout.Flags) & M4aLayout.FlagExist) != 0)
                {
                    return Math.Min(1f, Guest.Memory.Peek<byte>(track + M4aLayout.VolX) / (float)M4aLayout.FullVolume);
                }
            }

            return 1;
        }

        private sealed class Replacement(uint player, uint header, AudioRoute route)
        {
            public uint Player { get; } = player;

            public uint Header { get; } = header;

            public AudioRoute Route { get; } = route;

            public bool Paused { get; set; }

            public float Volume { get; set; } = 1;
        }
    }
}
