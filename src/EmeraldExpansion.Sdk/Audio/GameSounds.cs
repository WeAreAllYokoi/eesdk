using System.Buffers.Binary;
using System.Text.Json;
using ADMG101.ModApi.Audio;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Guest;

namespace EmeraldExpansion.Sdk.Audio;

/// <summary>One of the game's sounds, as <see cref="GameSounds"/> names it.</summary>
/// <param name="Key">Its key, like <c>game:music/route101</c>.</param>
/// <param name="Slot">The slot the game plays it in: the music player's songs in <see cref="AudioSlot.Music"/>, the sound effect
/// players' in <see cref="AudioSlot.SoundEffect"/>, cries in <see cref="AudioSlot.Voice"/>.</param>
/// <param name="Header">Where its song header is, or 0 for a cry (cries are played from one song the game rewrites).</param>
/// <param name="Songs">Its song numbers in the song table (the <c>MUS_</c>/<c>SE_</c> constants), or none for a cry.</param>
public sealed record GameSound(ModKey Key, AudioSlot Slot, uint Header, IReadOnlyList<int> Songs);

/// <summary>
/// The game's sounds by key, named from the running build: its song table, the names of the song headers it points at,
/// and its species.
/// <list type="bullet">
/// <item><c>game:music/&lt;name&gt;</c>: a <c>mus_</c> song the music player plays (<c>mus_route101</c> is
/// <c>game:music/route101</c>), in <see cref="AudioSlot.Music"/>.</item>
/// <item><c>game:fanfare/&lt;name&gt;</c>: a <c>mus_</c> song a sound effect player plays (the jingles, like
/// <c>game:fanfare/level-up</c>), in <see cref="AudioSlot.SoundEffect"/>.</item>
/// <item><c>game:sfx/&lt;name&gt;</c>: an <c>se_</c> song (<c>game:sfx/select</c>), and the <c>ph_</c> phoneme songs as
/// <c>game:sfx/ph-&lt;name&gt;</c>, in <see cref="AudioSlot.SoundEffect"/>.</item>
/// <item><c>game:cry/&lt;species&gt;</c>: a species' cry (<c>game:cry/torchic</c>), in <see cref="AudioSlot.Voice"/>.</item>
/// </list>
/// Names are lowercase with <c>-</c> for <c>_</c>. The dummy songs, which play nothing, are not named.
/// </summary>
public sealed class GameSounds
{
    /// <summary>What a music player's <c>ident</c> holds while nothing is changing it (the engine's <c>ID_NUMBER</c>).</summary>
    internal const uint IdNumber = 0x68736D53;

    private const int SongBytes = 8;
    private const int MusicPlayerBytes = 12;

    private readonly Dictionary<ModKey, GameSound> _sounds = [];
    private readonly Dictionary<uint, ModKey> _byHeader = [];
    private readonly Dictionary<int, (ModKey? Key, uint Player)> _songs = [];
    private readonly Dictionary<uint, string> _species = [];

    private GameSounds()
    {
    }

    /// <summary>The catalog the host installed, or null before that (or for a build it could not name).</summary>
    public static GameSounds? Current { get; private set; }

    /// <summary>Every named sound.</summary>
    public IReadOnlyCollection<GameSound> All => _sounds.Values;

    /// <summary>The music players and the slot each plays in: the music player, the sound effect players, the cry players.</summary>
    internal IReadOnlyList<(uint Address, AudioSlot Slot)> Players { get; private set; } = [];

    /// <summary>Where <c>gMPlay_PokemonCry</c> is: the pointer to the player of the cry that started last.</summary>
    internal uint CryPlayerPointer { get; private set; }

    /// <summary>The sound named <paramref name="key"/>, if the game has one.</summary>
    public bool TryGet(ModKey key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GameSound? sound) => _sounds.TryGetValue(key, out sound);

    /// <summary>The key of a species' cry, by its id, or null for an id the build does not name.</summary>
    public ModKey? CryKey(uint species) => _species.TryGetValue(species, out string? name) ? ModKey.Of(ModKey.Game, "cry/" + name) : null;

    /// <summary>The key (null for a dummy or unnamed song) and player of a song number, or null for a number outside the table.</summary>
    internal (ModKey? Key, uint Player)? Song(int number) => _songs.TryGetValue(number, out var song) ? song : null;

    /// <summary>The key of the song at <paramref name="header"/>, or null when it is not one of the table's named songs.</summary>
    internal ModKey? ByHeader(uint header) => _byHeader.TryGetValue(header, out var key) ? key : null;

    /// <summary>The slot <paramref name="player"/> plays in, or null when it is not one of the game's players.</summary>
    internal AudioSlot? SlotOf(uint player)
    {
        foreach (var (address, slot) in Players)
        {
            if (address == player)
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Names the build's sounds from a plain ROM's bytes, all of them cartridge (<see cref="Install(GameApiDescriptor, Func{string, uint?}, IEnumerable{ValueTuple{string, uint}}, GameImage, Action{string})"/>).</summary>
    public static GameSounds Install(GameApiDescriptor descriptor, Func<string, uint?> address, IEnumerable<(string Name, uint Address)> dataSymbols,
        ReadOnlyMemory<byte> rom, Action<string> log) => Install(descriptor, address, dataSymbols, new GameImage(rom, []), log);

    /// <summary>
    /// Names the build's sounds. Call it once, before mods load; installing again replaces <see cref="Current"/>.
    /// </summary>
    /// <param name="descriptor">The build's descriptor, for its species names.</param>
    /// <param name="address">The address of a data symbol, or null when the build has none by that name.</param>
    /// <param name="dataSymbols">Every data symbol and its address, to name the song headers.</param>
    /// <param name="rom">The validated ROM by the game's addresses (<c>IPluginContext.StoredGame</c>): the song and player tables are read from it, in the cartridge or the extended ROM.</param>
    /// <param name="log">Where the result is reported.</param>
    /// <exception cref="NotSupportedException">The build lacks the song table or the players it needs.</exception>
    public static GameSounds Install(GameApiDescriptor descriptor, Func<string, uint?> address, IEnumerable<(string Name, uint Address)> dataSymbols,
        GameImage rom, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(rom);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(dataSymbols);
        uint Require(string name) => address(name) ?? throw new NotSupportedException($"{descriptor.Identity.GameId} has no {name}, so its sounds are not named.");

        var catalog = new GameSounds();
        uint songTable = Require("gSongTable"), playerTable = Require("gMPlayTable");
        var playerSlots = new Dictionary<uint, AudioSlot>
        {
            [Require("gMPlayInfo_BGM")] = AudioSlot.Music,
            [Require("gMPlayInfo_SE1")] = AudioSlot.SoundEffect,
            [Require("gMPlayInfo_SE2")] = AudioSlot.SoundEffect,
            [Require("gMPlayInfo_SE3")] = AudioSlot.SoundEffect,
        };
        uint cryPlayers = Require("gPokemonCryMusicPlayers");
        catalog.CryPlayerPointer = Require("gMPlay_PokemonCry");

        // MAX_POKEMON_CRIES players of 0x40 bytes each (the engine's MusicPlayerInfo)
        catalog.Players = [.. playerSlots.Select(p => (p.Key, p.Value)),
            .. Enumerable.Range(0, M4aLayout.CryPlayers).Select(i => (cryPlayers + (uint)(i * M4aLayout.PlayerBytes), AudioSlot.Voice))];

        var names = new Dictionary<uint, string>();
        foreach (var (name, at) in dataSymbols.Where(s => s.Name.StartsWith("mus_", StringComparison.Ordinal) || s.Name.StartsWith("se_", StringComparison.Ordinal)
            || s.Name.StartsWith("ph_", StringComparison.Ordinal)).OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            names.TryAdd(at, name);
        }

        uint rows = address("dummy_song_header") is { } end && end > songTable && (end - songTable) / SongBytes < 4096
            ? (end - songTable) / SongBytes : 4096;
        for (int number = 0; number < rows; number++)
        {
            uint row = songTable + (uint)(number * SongBytes);
            if (!TryRead32(rom, row, out uint header) || !TryRead16(rom, row + 4, out ushort player) || !IsRom(rom, header))
            {
                break;
            }

            if (!TryRead32(rom, playerTable + (uint)(player * MusicPlayerBytes), out uint info) || !playerSlots.TryGetValue(info, out var slot))
            {
                continue;
            }

            if (!names.TryGetValue(header, out string? name) || name == "mus_dummy")
            {
                catalog._songs[number] = (null, info);
                continue;
            }

            string kind = name.StartsWith("se_", StringComparison.Ordinal) ? "sfx/" : name.StartsWith("ph_", StringComparison.Ordinal) ? "sfx/ph-"
                : slot == AudioSlot.Music ? "music/" : "fanfare/";
            var key = ModKey.Of(ModKey.Game, kind + Slug(name[(name.IndexOf('_') + 1)..]));
            catalog._songs[number] = (key, info);
            catalog._byHeader.TryAdd(header, key);
            catalog._sounds[key] = catalog._sounds.TryGetValue(key, out var existing)
                ? existing with { Songs = [.. existing.Songs, number] }
                : new GameSound(key, slot, header, [number]);
        }

        if (catalog._byHeader.Count == 0)
        {
            throw new NotSupportedException($"{descriptor.Identity.GameId}'s song table names no songs.");
        }

        foreach (var (name, id) in SpeciesNames(descriptor))
        {
            catalog._species[id] = name;
            catalog._sounds.TryAdd(ModKey.Of(ModKey.Game, "cry/" + name), new GameSound(ModKey.Of(ModKey.Game, "cry/" + name), AudioSlot.Voice, 0, []));
        }

        log($"Game sounds: {catalog._sounds.Values.Count(s => s.Slot == AudioSlot.Music)} music, {catalog._sounds.Values.Count(s => s.Key.Name.StartsWith("fanfare/", StringComparison.Ordinal))} fanfares, "
            + $"{catalog._sounds.Values.Count(s => s.Key.Name.StartsWith("sfx/", StringComparison.Ordinal))} sound effects and {catalog._species.Count} cries named.");
        Current = catalog;
        return catalog;
    }

    /// <summary><c>ROUTE_101</c> or <c>route101</c> as <c>route-101</c> / <c>route101</c>.</summary>
    public static string Slug(string name) => name.ToLowerInvariant().Replace('_', '-');

    private static IEnumerable<(string Name, uint Id)> SpeciesNames(GameApiDescriptor descriptor)
    {
        if (!descriptor.TryGetSection("ids", out var ids) || !ids.TryGetProperty("species", out var entry) || !entry.TryGetProperty("names", out var species))
        {
            yield break;
        }

        var seen = new HashSet<long>();
        foreach (var property in species.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Number && property.Name.StartsWith("SPECIES_", StringComparison.Ordinal)
                && property.Name != "SPECIES_NONE" && property.Value.GetInt64() is > 0 and <= uint.MaxValue and var id && seen.Add(id))
            {
                yield return (Slug(property.Name["SPECIES_".Length..]), (uint)id);
            }
        }
    }

    private static bool IsRom(GameImage rom, uint address) => rom.IsGameData(address, 1);

    private static bool TryRead32(GameImage rom, uint address, out uint value)
    {
        value = rom.TryGetGameData(address, 4, out var bytes) ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : 0;
        return bytes.Length == 4;
    }

    private static bool TryRead16(GameImage rom, uint address, out ushort value)
    {
        value = rom.TryGetGameData(address, 2, out var bytes) ? BinaryPrimitives.ReadUInt16LittleEndian(bytes) : (ushort)0;
        return bytes.Length == 2;
    }
}

/// <summary>
/// Where the game's sound engine (the m4a engine in <c>src/m4a.c</c> and <c>src/m4a_1.s</c>) keeps what the SDK reads. The
/// engine's assembly reads these fields at fixed offsets, so the layout is the engine's and cannot change without rewriting it;
/// the SDK checks it in the running game (every player's <c>ident</c>) before it relies on it.
/// </summary>
internal static class M4aLayout
{
    // struct MusicPlayerInfo
    public const int PlayerBytes = 0x40;
    public const uint SongHeader = 0x00;
    public const uint Status = 0x04;
    public const uint TrackCount = 0x08;
    public const uint Clock = 0x0C;
    public const uint Tracks = 0x2C;
    public const uint Ident = 0x34;

    // struct MusicPlayerTrack
    public const int TrackBytes = 0x50;
    public const uint Flags = 0x00;
    public const uint VolMR = 0x10;
    public const uint VolML = 0x11;
    public const uint VolX = 0x13;

    public const byte FlagExist = 0x80;
    public const byte FlagVolumeChanged = 0x03;
    public const uint StatusPause = 0x80000000;
    public const uint StatusTracks = 0x0000FFFF;
    public const int MaxTracks = 16;
    public const int FullVolume = 64;

    // MAX_POKEMON_CRIES
    public const int CryPlayers = 2;
}
