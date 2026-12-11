using System.Text.Json;

namespace EmeraldExpansion.Sdk;

/// <summary>An apricorn tree: the item it bears (any item, full-width) and how many it gives a day, Minimum..Maximum inclusive (1-255).</summary>
public sealed record ApricornTreeDefinition(uint Item, int Minimum, int Maximum);

/// <summary>The game's answer to picking an apricorn tree.</summary>
public enum ApricornPickStatus
{
    /// <summary>The items went into the bag and the tree is now marked picked.</summary>
    Picked,

    /// <summary>No tree has this ID: it is outside 1 to 255, or no tree with a valid item and yield is defined for it.</summary>
    InvalidTree,

    /// <summary>The tree has already been picked since the last daily update.</summary>
    AlreadyPicked,

    /// <summary>The bag had no room for the items, so nothing was added and the tree stays unpicked.</summary>
    BagFull,

    /// <summary>The saved record of picked trees isn't attached, so the tree can't be picked.</summary>
    StateUnavailable
}

/// <summary>The outcome of <see cref="GameApricorns.Pick"/>.</summary>
/// <param name="Status">What happened.</param>
/// <param name="Item">The tree's item as defined, or 0 when no tree is defined for the ID.</param>
/// <param name="Count">
/// How many items the pick gave, or would have given if the bag was full: the yield the tree last showed the player when talked to, otherwise a new roll. 0 when the pick stopped before that.
/// </param>
public sealed record ApricornPickResult(ApricornPickStatus Status, uint Item, int Count);

/// <summary>A tree now: what it is, and whether it was picked today (Picked is true without the saved record).</summary>
public sealed record ApricornTreeState(int TreeId, uint Item, int Minimum, int Maximum, bool Picked, bool StateAvailable);

/// <summary>
/// Apricorn trees for mods. Define a tree while mods load and give its ID (1-255) to a map object with
/// <c>ApricornTreeScript</c> and <c>OBJ_EVENT_GFX_APRICORN_TREE</c> (the object's <c>trainerRange_berryTreeId</c>); talking to it
/// runs the game's own script, which picks it through the same transaction as <see cref="Pick"/>. Picked trees are remembered in a
/// record saved with the game and all grow back at the daily update. IDs follow the definitions in mod-load order and key order,
/// so they can change when mods are added or removed; each mod also saves which of its trees are picked by name, and after the
/// game reads its save the trees take that state at their IDs of this session.
/// </summary>
public sealed class GameApricorns
{
    private static readonly string[] Results = ["ADMG_APRICORN_PICKED", "ADMG_APRICORN_INVALID_TREE", "ADMG_APRICORN_ALREADY_PICKED",
        "ADMG_APRICORN_BAG_FULL", "ADMG_APRICORN_STATE_UNAVAILABLE"];
    /// <summary>
    /// The native functions, fields and constants apricorn trees use. They are checked the first time
    /// <see cref="ExpansionGame.Apricorns"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetApricornTree(u32,ptr)->u32", "ADMG_PickApricornTree(u32,ptr)->u32", "ADMG_SetApricornTreePicked(u32,u32)->u32",
            "IsApricornTreePicked(u32)->u8", "DailyResetApricornTrees()->void", "ADMG_GetFeatureState(u32)->u32"],
        fields: ["ADMG_ApricornTree.item:u32", "ADMG_ApricornTree.minimum:u8", "ADMG_ApricornTree.maximum:u8"],
        constants: ["ADMG_APRICORN_TREE_ID_LIMIT", "ADMG_FEATURE_STATE_APRICORN_TREES", .. Results]);

    // Trees of every loaded mod, numbered from 1 in definition order (the saved bit index is the ID)
    private static readonly List<(string Key, ApricornTreeDefinition Definition)> Trees = [];
    private static bool _wrapped;
    // This mod's trees by name, and the save data block that keeps which of them are picked
    private const string PickedBlock = "apricorn-trees-picked";
    private readonly List<(string Name, int Id)> _own = [];
    private bool _persisting;
    private readonly ExpansionGame _game;

    internal GameApricorns(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "apricorn trees");
    }

    /// <summary>Defines a tree; the returned ID (1-255) is the one map objects carry.</summary>
    public int Define(string name, ApricornTreeDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(definition);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Define apricorn trees while mods load.");
        if (definition.Minimum is < 1 or > 255 || definition.Maximum < definition.Minimum || definition.Maximum > 255)
            throw new ArgumentOutOfRangeException(nameof(definition), "A tree gives 1-255 items, Minimum <= Maximum.");
        if (definition.Item == 0 || !_game.Ids.Items.Any(entry => entry.Value == (int)definition.Item))
            throw new ArgumentException("The tree's item is not an item of this build.", nameof(definition));
        string key = $"{_game.Mod.Manifest.Id}:{name}";
        int id;
        lock (Trees)
        {
            if (Trees.Any(t => t.Key == key)) throw new InvalidOperationException($"Apricorn tree {key} is defined already.");
            if (Trees.Count + 1 >= Named("ADMG_APRICORN_TREE_ID_LIMIT")) throw new InvalidOperationException("No apricorn tree IDs are left (object events keep a u8).");
            Trees.Add((key, definition));
            id = Trees.Count;
            if (!_wrapped)
            {
                var layout = _game.Layout.Descriptor.Struct("ADMG_ApricornTree");
                _game.Functions.Wrap("ADMG_GetApricornTree", (context, next) =>
                {
                    uint tree = context.Argument(0), output = context.Argument(1);
                    ApricornTreeDefinition? found;
                    lock (Trees) found = tree >= 1 && tree <= Trees.Count ? Trees[(int)tree - 1].Definition : null;
                    if (found is null || output == 0) { next(); return; }
                    Guest.Memory.Write32(output + (uint)layout["item"].Offset, found.Item);
                    Guest.Memory.Write8(output + (uint)layout["minimum"].Offset, (byte)found.Minimum);
                    Guest.Memory.Write8(output + (uint)layout["maximum"].Offset, (byte)found.Maximum);
                    context.Result = 1;
                });
                _wrapped = true;
            }
        }
        _own.Add((name, id));
        Persist();
        return id;
    }

    // On a native save, this mod's picked trees go into its save data by name, and come back from it at this session's IDs
    private void Persist()
    {
        if (_persisting || SdkHost.Context.ContentStore is null) return;
        _persisting = true;
        _game.Events.Saving += Record;
        _game.Events.SaveLoaded += Restore;
    }

    private void Record(GameEventContext e)
    {
        // Without the saved record there is nothing to describe: the block from the last save stays
        if (_game.Functions.Call(e.Guest, "ADMG_GetFeatureState", Named("ADMG_FEATURE_STATE_APRICORN_TREES")).Value == 0) return;
        string[] picked = [.. _own.Where(t => (_game.Functions.Call(e.Guest, "IsApricornTreePicked", (uint)t.Id).Value & 0xFF) != 0).Select(t => t.Name)];
        _game.SaveData.Set(PickedBlock, JsonSerializer.SerializeToUtf8Bytes(picked));
    }

    // The game has read its save: each of this mod's trees is picked as the save says by name. A save this mod never wrote
    // (a new save, or the mod newly added) has none picked, whatever a removed mod's bits at the same IDs said.
    private void Restore(GameEventContext e)
    {
        var picked = _game.SaveData.Get(PickedBlock) is { } block ? JsonSerializer.Deserialize<string[]>(block) ?? [] : [];
        foreach (var (name, id) in _own) SetPicked(e.Guest, id, picked.Contains(name, StringComparer.Ordinal));
    }

    /// <summary>Test seam: the trees of a finished process.</summary>
    internal static void ResetTrees() { lock (Trees) { Trees.Clear(); _wrapped = false; } }

    /// <summary>The tree with this ID now, or null when no tree has it.</summary>
    public ApricornTreeState? Inspect(GuestContext context, int treeId)
    {
        var layout = _game.Layout.Descriptor.Struct("ADMG_ApricornTree");
        uint pointer = context.Reserve(layout.Size);
        if (treeId < 1 || _game.Functions.Call(context, "ADMG_GetApricornTree", (uint)treeId, pointer).Value == 0) return null;
        bool available = _game.Functions.Call(context, "ADMG_GetFeatureState", Named("ADMG_FEATURE_STATE_APRICORN_TREES")).Value != 0;
        return new(treeId, layout.Access("item").ReadUInt(pointer), (int)layout.Access("minimum").ReadUInt(pointer), (int)layout.Access("maximum").ReadUInt(pointer),
            (_game.Functions.Call(context, "IsApricornTreePicked", (uint)treeId).Value & 0xFF) != 0, available);
    }

    /// <summary>Picks the tree into the bag (the game's own transaction: one roll, the bag checked before the tree is marked).</summary>
    public ApricornPickResult Pick(GuestContext context, int treeId)
    {
        uint count = context.Reserve(4);
        Guest.Memory.Write32(count, 0);
        uint result = _game.Functions.Call(context, "ADMG_PickApricornTree", (uint)Math.Max(treeId, 0), count).Value;
        var state = Inspect(context, treeId);
        var status = (ApricornPickStatus)Array.FindIndex(Results, name => Named(name) == result);
        if ((int)status < 0) throw new InvalidDataException($"Unknown apricorn result {result}.");
        return new(status, state?.Item ?? 0, (int)Guest.Memory.Read32(count));
    }

    /// <summary>Marks one tree picked or grown back. Returns false for an unknown tree or without the saved record.</summary>
    public bool SetPicked(GuestContext context, int treeId, bool picked) =>
        treeId >= 1 && _game.Functions.Call(context, "ADMG_SetApricornTreePicked", (uint)treeId, picked ? 1u : 0).Value != 0;

    /// <summary>Every tree grows back now, as the daily update does.</summary>
    public void ResetDay(GuestContext context) => _game.Functions.Call(context, "DailyResetApricornTrees");

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no apricorn identity {name}.");
}

public sealed partial class ExpansionGame
{
    private GameApricorns? _apricorns;
    /// <summary>Apricorn trees (<see cref="GameApricorns"/>).</summary>
    public GameApricorns Apricorns => CreateOnce(ref _apricorns, () => new GameApricorns(this));
}
