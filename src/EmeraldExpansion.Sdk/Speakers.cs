using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>A mod's speaker name: <see cref="Id"/> is what <c>setspeaker</c> (<see cref="ScriptBuilder.SetSpeaker(Speaker)"/>) and the
/// in-text speaker code (<see cref="Code"/>) carry.</summary>
public sealed class Speaker
{
    private readonly Func<uint> _id;

    internal Speaker(string key, Func<uint> id)
    {
        Key = key;
        _id = id;
    }

    /// <summary><c>mod-id:name</c>.</summary>
    public string Key { get; }

    /// <summary>
    /// The speaker ID, from <c>SP_NAME_COUNT</c> up to 255. Reading it, or any speaker's ID, assigns the IDs of every speaker
    /// defined so far, and from then on no mod can define another (<see cref="GameSpeakers.Define"/> throws).
    /// </summary>
    public uint Id => _id();

    /// <summary>The in-text speaker code for message text (<c>{SPEAKER n}</c>): a message starting with it opens the name box, in
    /// field messages and PokéNav match calls alike.</summary>
    public string Code => $"{{SPEAKER {Id}}}";
}

/// <summary>
/// Name-box speakers for mods, as <see cref="ExpansionGame.Speakers"/>. The game's own names (<see cref="SpeakerName"/>) stay where
/// they are; a mod's names take the IDs after them, up to 255, and the game finds them through <c>ADMG_GetSpeakerName</c>
/// wherever it shows a speaker: <c>setspeaker</c>, the in-text speaker code and match calls. Approaching trainers show their
/// trainer name when <c>OW_NAME_BOX_NPC_TRAINER</c> is on.
/// </summary>
public sealed class GameSpeakers
{
    /// <summary>The native entry points speakers need.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetSpeakerName(u32)->ptr"],
        constants: ["SP_NAME_COUNT"]);

    private const string Prefix = "game:speakers/";

    // Keys every mod declared; IDs are assigned in sorted key order once mods have loaded
    private static readonly SortedSet<string> s_keys = new(StringComparer.Ordinal);
    private static Dictionary<string, uint>? s_ids;
    private static Dictionary<uint, uint> s_placed => s_names.Current.Addresses;

    // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
    private static readonly PerMachine<PlacedNames> s_names = new();

    private sealed class PlacedNames
    {
        internal readonly Dictionary<uint, uint> Addresses = [];
    }

    private static readonly Lock s_sync = new();

    private readonly ExpansionGame _game;
    private bool _installed;

    internal GameSpeakers(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "name-box speakers");
        // A reset keeps the speakers, their IDs and their placed names: mods don't load again to define them
    }

    /// <summary>A speaker named <paramref name="text"/> (game text, up to the name box's width), keyed <c>mod-id:name</c>. The key holds
    /// your mod's ID, so no other mod defines the same speaker; defining the name again replaces your mod's
    /// earlier definition.</summary>
    /// <exception cref="InvalidOperationException">Mods have finished loading.</exception>
    public Speaker Define(string name, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrEmpty(text);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Define speakers while mods load.");
        _game.Scripts.Encoding.EncodeText(text);   // refused before anything is kept
        string key = $"{_game.Mod.Manifest.Id}/{name}";
        lock (s_sync)
        {
            if (s_ids is not null) throw new InvalidOperationException("Speaker IDs are assigned already: define speakers while mods load, before scripts compose.");
            s_keys.Add(key);
        }
        _game.Mod.Provide(ModKey.Parse(Prefix + key), new Definition(text));
        Install();
        return new Speaker($"{_game.Mod.Manifest.Id}:{name}", () => IdOf(key));
    }

    /// <summary>Where the game finds a speaker ID's name (the game's own or a mod's), or 0 for none.</summary>
    public uint NameAddress(GuestContext context, uint id) => _game.Functions.Call(context, "ADMG_GetSpeakerName", id).Value;

    /// <summary>A speaker ID's name as text (control codes such as <c>{PLAYER}</c> read as '?'), or null for none.</summary>
    public string? Name(GuestContext context, uint id)
    {
        uint address = NameAddress(context, id);
        if (address == 0) return null;
        var text = _game.Layout.StateLayout?.Text ?? throw new NotSupportedException($"{_game.Layout.Identity.GameId} has no text encoding.");
        byte[] bytes = new byte[64];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = Guest.Memory.Read8(address + (uint)i);
        return text.Decode(bytes);
    }

    // IDs are assigned the first time any speaker's ID is read, for every speaker defined by then; later definitions are refused.
    // A script defined while mods load reads it at once (GameScripts.Define builds the script then), so that can be during a
    // mod's Load, before other mods have defined theirs.
    private uint IdOf(string key)
    {
        return Assign().TryGetValue(key, out uint id) ? id : throw new KeyNotFoundException($"No speaker {key}.");
    }

    private Dictionary<string, uint> Assign()
    {
        lock (s_sync)
        {
            if (s_ids is not null) return s_ids;
            uint first = checked((uint)_game.Layout.Constant("SP_NAME_COUNT"));
            if (first + s_keys.Count > 256) throw new InvalidOperationException($"Too many speakers: IDs are bytes in text, {256 - first} are left for mods.");
            return s_ids = s_keys.Select((key, i) => (key, id: first + (uint)i)).ToDictionary(p => p.key, p => p.id, StringComparer.Ordinal);
        }
    }

    // The game asks for a speaker ID's name: a mod's speaker answers for its ID, its text placed in native memory once
    private void Install()
    {
        if (_installed) return;
        _installed = true;
        _game.Functions.Wrap("ADMG_GetSpeakerName", (context, next) =>
        {
            uint id = context.Argument(0);
            string? key = Assign().FirstOrDefault(p => p.Value == id).Key;
            if (key is null || !SdkHost.Mod.Providers.TryGetKeyed<Definition>(ModKey.Parse(Prefix + key), out var definition, out _)) { next(); return; }
            lock (s_sync)
            {
                if (!s_placed.TryGetValue(id, out uint address))
                {
                    byte[] encoded = _game.Scripts.Encoding.EncodeText(definition.Text);
                    address = Guest.Machine.NativeMemory.Allocate(encoded.Length, "speaker:" + key);
                    for (int i = 0; i < encoded.Length; i++) Guest.Memory.Write8(address + (uint)i, encoded[i]);
                    s_placed[id] = address;
                }

                context.Result = address;
            }
        });
    }

    private sealed record Definition(string Text);
}

public sealed partial class ExpansionGame
{
    private GameSpeakers? _speakers;

    /// <summary>Name-box speakers for mods (<see cref="GameSpeakers"/>).</summary>
    public GameSpeakers Speakers => CreateOnce(ref _speakers, () => new GameSpeakers(this));
}
