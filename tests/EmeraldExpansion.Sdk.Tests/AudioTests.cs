using System.Buffers.Binary;
using ADMG101.Modding.Descriptors;
using AGBModern;
using EmeraldExpansion.Sdk.Audio;
using LibRecomp.Audio;
using LibRecomp.Mods;
using ADMG101.ModApi.Audio;
using ADMG101.ModApi.Descriptors;
using ModKey = ADMG101.ModApi.ModKey;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The game's sounds by key and their routing, over build 46's descriptor, a synthetic song table and synthetic music
/// players in RAM. The router's hooks are driven directly, the way the wrapped engine functions call them. Claims live for the
/// whole test run (the routing has no reset), so they are made once: audio-check-style replacements of the Route 101 theme
/// (music) and Torchic's cry (voice), a sound effect replacement whose source throws, and a fanfare replacement.
/// </summary>
public sealed class AudioTests : IDisposable
{
    private const string GameId = Target.GameId;
    private const uint SongTable = 0x08300000, PlayerTable = 0x08301000, Theme = 0x08302000, Select = 0x08302010, LevelUp = 0x08302020, Dummy = 0x08302030;
    private const uint Bgm = 0x03001000, Se1 = 0x03001040, Se2 = 0x03001080, Se3 = 0x030010C0, Cries = 0x03001100, CryPointer = 0x03001200;
    private const uint Tracks = 0x02010000;
    private const int TrackBytes = 0x50;

    private static readonly Lazy<bool> Claims = new(() =>
    {
        AudioRouting.Replace(ModApiMod.RuntimeOf(TestMods.A), ModKey.Parse("game:music/route101"), AudioSlot.Music, () => new Constant(0.25f));
        AudioRouting.Replace(ModApiMod.RuntimeOf(TestMods.A), ModKey.Parse("game:cry/torchic"), AudioSlot.Voice, () => new Constant(0.25f));
        AudioRouting.Replace(ModApiMod.RuntimeOf(TestMods.B), ModKey.Parse("game:sfx/select"), AudioSlot.SoundEffect, () => new Throwing());
        AudioRouting.Replace(ModApiMod.RuntimeOf(TestMods.B), ModKey.Parse("game:fanfare/level-up"), AudioSlot.SoundEffect, () => new Constant(0.25f));
        // Keys no table names: a song the build starts by header only, and a sound the build doesn't have (no test plays either)
        AudioRouting.Replace(ModApiMod.RuntimeOf(TestMods.A), ModKey.Parse("game:sound/unnamed-0badf00d"), AudioSlot.Music, () => new Constant(0.25f));
        AudioRouting.Replace(ModApiMod.RuntimeOf(TestMods.A), ModKey.Parse("game:music/no-such-song"), AudioSlot.Music, () => new Constant(0.25f));
        return true;
    });

    private readonly GameApiDescriptor _descriptor = ApiDescriptors.Load(GameId);
    private readonly byte[] _rom = new byte[0x400000];
    private readonly List<string> _log = [];
    private readonly AudioMixer _mixer = new();

    public AudioTests()
    {
        _ = Claims.Value;
        // The audio routes the mods' claims through the SDK's host
        SdkTestHost.Bind(TestMods.C, FakeGame.Game.Binding);
        (uint Header, ushort Player)[] songs = [(Theme, 0), (Select, 1), (LevelUp, 2), (Dummy, 0)];
        for (int i = 0; i < songs.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(_rom.AsSpan((int)(SongTable - 0x08000000) + (i * 8)), songs[i].Header);
            BinaryPrimitives.WriteUInt16LittleEndian(_rom.AsSpan((int)(SongTable - 0x08000000) + (i * 8) + 4), songs[i].Player);
        }

        uint[] players = [Bgm, Se1, Se2, Se3];
        for (int i = 0; i < players.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(_rom.AsSpan((int)(PlayerTable - 0x08000000) + (i * 12)), players[i]);
        }

        // Every player initialized, with two tracks of its own; the music player's tracks exist and play at full volume
        uint[] all = [.. players, Cries, Cries + 0x40];
        for (int i = 0; i < all.Length; i++)
        {
            Guest.Clear(all[i], 0x40);
            Guest.U32(all[i] + 0x34, GameSounds.IdNumber);
            Guest.U8(all[i] + 0x08, 2);
            Guest.U32(all[i] + 0x2C, Tracks + (uint)(i * 2 * TrackBytes));
            Guest.Clear(Tracks + (uint)(i * 2 * TrackBytes), 2 * TrackBytes);
        }

        for (int t = 0; t < 2; t++)
        {
            Guest.U8(Track(Bgm, t), 0x80);
            Guest.U8(Track(Bgm, t) + 0x13, 64);
        }
    }

    public void Dispose()
    {
        foreach (var slot in Enum.GetValues<AudioSlot>())
        {
            _mixer.Stop(slot);
        }
    }

    [Fact]
    public void SoundsAreNamedBySymbolAndPlayer()
    {
        var sounds = Install();

        Assert.Equal(AudioSlot.Music, Sound(sounds, "game:music/route101").Slot);
        Assert.Equal((AudioSlot.SoundEffect, Select), (Sound(sounds, "game:sfx/select").Slot, Sound(sounds, "game:sfx/select").Header));
        Assert.Equal(AudioSlot.SoundEffect, Sound(sounds, "game:fanfare/level-up").Slot);
        Assert.Equal(AudioSlot.Voice, Sound(sounds, "game:cry/torchic").Slot);
        Assert.False(sounds.TryGet(ModKey.Parse("game:music/dummy"), out _));
        Assert.Equal((null, Bgm), sounds.Song(3));
        Assert.Equal(ModKey.Parse("game:cry/torchic"), sounds.CryKey(Species("SPECIES_TORCHIC")));
        Assert.Equal([AudioSlot.Music, AudioSlot.SoundEffect, AudioSlot.SoundEffect, AudioSlot.SoundEffect, AudioSlot.Voice, AudioSlot.Voice],
            sounds.Players.Select(p => p.Slot));
        Assert.Contains(_log, line => line.StartsWith("Game sounds: 1 music, 1 fanfares, 1 sound effects and ", StringComparison.Ordinal));
    }

    [Fact]
    public void StartingWarnsOfAReplacementThatNeverPlaysButNotOfAnUnnamedSong()
    {
        // The SDK's built-in mod isn't loaded here, so Start reports the replacements and stops before it needs the surface
        Assert.Null(GameAudio.Router.Start(Install(), null!, _mixer, _log.Add, _log.Add));
        Assert.Contains(_log, line => line.Contains("replace game:music/no-such-song, which this build has no sound by; it never plays.", StringComparison.Ordinal));
        Assert.DoesNotContain(_log, line => line.Contains("unnamed-0badf00d", StringComparison.Ordinal));
    }

    [Fact]
    public void AReplacedSongPlaysNativelyWhileItsPlayerRunsSilenced()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Bgm, Theme);

        router.OnSongStart(0, () => { });
        router.OnSoundMain(() => Guest.U32(Bgm + 4, 0x0003));

        Assert.Equal(("sdk-test-a", ModKey.Parse("game:music/route101")), (_mixer.Playing(AudioSlot.Music)!.Owner, _mixer.Playing(AudioSlot.Music)!.Sound));
        Assert.Equal([AudioSlot.Music], router.Muted);
        Assert.Equal(0x83, Memory.Peek<byte>(Track(Bgm, 0)));
        router.OnTrackVolume(Bgm, Track(Bgm, 0), () => SetVolume(Track(Bgm, 0), 90, 80));
        router.OnTrackVolume(Se1, Track(Se1, 0), () => SetVolume(Track(Se1, 0), 90, 80));
        Assert.Equal((0, 0), Volume(Track(Bgm, 0)));
        Assert.Equal((90, 80), Volume(Track(Se1, 0)));

        // The player's state (status, header, clock) is the game's: only its tracks' output volumes were touched
        Assert.Equal((Theme, 3u), (Memory.Peek<uint>(Bgm), Memory.Peek<uint>(Bgm + 4)));
    }

    [Fact]
    public void AReplacementFollowsItsPlayersPauseVolumeAndEnd()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Bgm, Theme);
        router.OnSongStart(0, () => { });

        // Paused by the game (a fanfare, a stop): the replacement adds nothing and keeps its place
        router.OnSoundMain(() => Guest.U32(Bgm + 4, 0x80000003));
        Assert.True(Mixes(0));

        // Continued at half volume (a fade or the ducking while a cry plays): the replacement follows
        Guest.U8(Track(Bgm, 0) + 0x13, 32);
        router.OnSoundMain(() => Guest.U32(Bgm + 4, 0x0003));
        Assert.True(Mixes(4096, tolerance: 1));

        // The song ends (no track left, not paused): music follows the game and stops
        Guest.U32(Bgm + 4, 0);
        router.OnSoundMain(() => { });
        Assert.Null(_mixer.Playing(AudioSlot.Music));
    }

    [Fact]
    public void TheGameStartingAnotherSongTakesTheSlotBackAndRestoresVolumes()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Bgm, Theme);
        router.OnSongStart(0, () => { });
        router.OnSoundMain(() => Guest.U32(Bgm + 4, 0x0003));
        Guest.U8(Track(Bgm, 0), 0x80);

        Start(Bgm, Dummy);
        router.OnSongStart(3, () => { });
        router.OnSoundMain(() => Guest.U32(Bgm + 4, 0x0003));

        Assert.True(_mixer.Playing(AudioSlot.Music)!.IsGame);
        Assert.Empty(router.Muted);
        Assert.Equal(0x83, Memory.Peek<byte>(Track(Bgm, 0)));
        router.OnTrackVolume(Bgm, Track(Bgm, 0), () => SetVolume(Track(Bgm, 0), 90, 80));
        Assert.Equal((90, 80), Volume(Track(Bgm, 0)));
    }

    [Fact]
    public void ASoundEffectTheGameStopsIsOver()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Se2, LevelUp);
        router.OnSongStart(2, () => { });
        router.OnSoundMain(() => Guest.U32(Se2 + 4, 0x0003));
        Assert.Equal("sdk-test-b", _mixer.Playing(AudioSlot.SoundEffect)!.Owner);

        router.OnSoundMain(() => Guest.U32(Se2 + 4, 0x80000003));
        router.OnSoundMain(() => { });

        Assert.Null(_mixer.Playing(AudioSlot.SoundEffect));
        Assert.Empty(router.Muted);
    }

    [Fact]
    public void ARefusedStartRoutesNothing()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Bgm, Theme);
        Guest.U32(Bgm + 4, 0x0001);

        router.OnSongStart(0, () => { });

        Assert.Null(_mixer.Playing(AudioSlot.Music));
    }

    [Fact]
    public void AFailedSourceGivesTheGameItsSoundBack()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Se1, Select);
        router.OnSongStart(1, () => { });
        router.OnSoundMain(() => { });
        Assert.Equal([AudioSlot.SoundEffect], router.Muted);
        Guest.U8(Track(Se1, 0), 0x80);
        int faults = ModManager.Faults.Count;

        _mixer.Mix(new short[8192], 65536);
        router.OnSoundMain(() => { });

        Assert.Equal("sdk-test-b", Assert.Single(ModManager.Faults.Skip(faults)).ModId);
        Assert.Null(_mixer.Playing(AudioSlot.SoundEffect));
        Assert.Empty(router.Muted);
        Assert.Equal(0x83, Memory.Peek<byte>(Track(Se1, 0)));
    }

    [Fact]
    public void APlayerTheGameIsChangingIsMarkedAtALaterVBlank()
    {
        var router = new GameAudio.Router(Install(), _mixer, _log.Add);
        Start(Bgm, Theme);
        router.OnSongStart(0, () => { });
        Guest.U32(Bgm + 0x34, GameSounds.IdNumber + 1);

        router.OnSoundMain(() => Guest.U32(Bgm + 4, 0x0003));
        Assert.Equal(0x80, Memory.Peek<byte>(Track(Bgm, 0)));

        Guest.U32(Bgm + 0x34, GameSounds.IdNumber);
        router.OnSoundMain(() => { });
        Assert.Equal(0x83, Memory.Peek<byte>(Track(Bgm, 0)));
    }

    [Fact]
    public void AReplacedCryPlaysInTheVoiceSlot()
    {
        var sounds = Install();
        var router = new GameAudio.Router(sounds, _mixer, _log.Add);
        Guest.U32(CryPointer, Cries + 0x40);
        Start(Cries + 0x40, 0x02020000);

        router.OnCry(Species("SPECIES_TORCHIC"), () => { });

        Assert.Equal(("sdk-test-a", ModKey.Parse("game:cry/torchic")), (_mixer.Playing(AudioSlot.Voice)!.Owner, _mixer.Playing(AudioSlot.Voice)!.Sound));
    }

    [Fact]
    public void ABuildWithoutItsSongTableIsRefused()
    {
        Assert.Throws<NotSupportedException>(() => GameSounds.Install(_descriptor, _ => null, [], _rom, _log.Add));
    }

    private GameSounds Install()
    {
        var symbols = new Dictionary<string, uint>
        {
            ["gSongTable"] = SongTable, ["gMPlayTable"] = PlayerTable, ["dummy_song_header"] = SongTable + (4 * 8),
            ["gMPlayInfo_BGM"] = Bgm, ["gMPlayInfo_SE1"] = Se1, ["gMPlayInfo_SE2"] = Se2, ["gMPlayInfo_SE3"] = Se3,
            ["gPokemonCryMusicPlayers"] = Cries, ["gMPlay_PokemonCry"] = CryPointer,
        };
        return GameSounds.Install(_descriptor, name => symbols.TryGetValue(name, out uint at) ? at : null,
            [("mus_route101", Theme), ("se_select", Select), ("mus_level_up", LevelUp), ("mus_dummy", Dummy), ("gUnrelated", Theme)],
            _rom, _log.Add);
    }

    private static GameSound Sound(GameSounds sounds, string key) => sounds.TryGet(ModKey.Parse(key), out var sound) ? sound : throw new KeyNotFoundException(key);

    private static uint Track(uint player, int index) => Memory.Peek<uint>(player + 0x2C) + (uint)(index * TrackBytes);

    // What MPlayStart leaves: the header set, status and clock zero
    private static void Start(uint player, uint header)
    {
        Guest.U32(player, header);
        Guest.U32(player + 4, 0);
        Guest.U32(player + 0x0C, 0);
    }

    private static void SetVolume(uint track, byte right, byte left)
    {
        Guest.U8(track + 0x10, right);
        Guest.U8(track + 0x11, left);
    }

    private static (int Right, int Left) Volume(uint track) => (Memory.Peek<byte>(track + 0x10), Memory.Peek<byte>(track + 0x11));

    // Whether the mixer adds about this much to silence at the end of 4096 frames, after any volume ramp
    private bool Mixes(int expected, int tolerance = 0)
    {
        short[] silence = new short[8192];
        var mixed = _mixer.Mix(silence, 65536);
        return Math.Abs(mixed[^2] - expected) <= tolerance;
    }

    private uint Species(string name) =>
        _descriptor.TryGetSection("ids", out var ids) ? (uint)ids.GetProperty("species").GetProperty("names").GetProperty(name).GetInt64() : throw new KeyNotFoundException("ids");

    private sealed class Constant(float value) : IAudioSource
    {
        public int SampleRate => 65536;

        public int Render(Span<float> interleavedStereo)
        {
            interleavedStereo.Fill(value);
            return interleavedStereo.Length / 2;
        }
    }

    private sealed class Throwing : IAudioSource
    {
        public int SampleRate => 65536;

        public int Render(Span<float> interleavedStereo) => throw new InvalidOperationException("broken");
    }
}
