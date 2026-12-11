using System.Collections.Frozen;
using System.Text.Json;
using ADMG101.GameState;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Layout;

/// <summary>
/// One Emerald Expansion build as the SDK reads it: the build's game API descriptor (struct offsets and bit fields, constants,
/// what each table symbol holds, function prototypes; <see cref="GameApiDescriptor"/>) plus the Emerald sections of it (flag and
/// var rules, the name tables) and the build's developer state layout. It holds no address: those come from the game assembly
/// the host loaded.
/// </summary>
public sealed class SdkLayout
{
    private const string StateLayoutResourcePrefix = "EmeraldExpansion.Sdk.StateLayouts.";

    private readonly Lazy<StateLayout?> _stateLayout;

    private SdkLayout(GameApiDescriptor descriptor, FlagVarRules flags, FlagVarRules vars, GameIds ids)
    {
        Descriptor = descriptor;
        Flags = flags;
        Vars = vars;
        Ids = ids;
        _stateLayout = new Lazy<StateLayout?>(() => LoadStateLayout(descriptor.Identity.GameId));
    }

    /// <summary>The build's game API descriptor.</summary>
    public GameApiDescriptor Descriptor { get; }

    /// <summary>Which build this is (provenance).</summary>
    public ApiDescriptorIdentity Identity => Descriptor.Identity;

    /// <summary>Every measured struct, by its C tag (<c>SpeciesInfo</c>, <c>ObjectEvent</c>...).</summary>
    public IReadOnlyDictionary<string, StructLayout> Structs => Descriptor.Structs;

    /// <summary>Every constant the compiler evaluated (<c>NUM_SPECIES</c>, <c>PARTY_SIZE</c>...).</summary>
    public IReadOnlyDictionary<string, long> Constants => Descriptor.Constants;

    /// <summary>What each table symbol holds (<c>gSpeciesInfo</c> is <c>SpeciesInfo[NUM_SPECIES + 1]</c>...). The address is not here.</summary>
    public IReadOnlyDictionary<string, TableLayout> Tables => Descriptor.Tables;

    /// <summary>What pointer fields point at, by <c>Struct.field</c> (<c>Trainer.party</c> is <c>partySize</c> <c>TrainerMon</c>s...).</summary>
    public IReadOnlyDictionary<string, ListLayout> Lists => Descriptor.Lists;

    /// <summary>Which flag ids the game accepts, what each range is, and the ids no game code uses.</summary>
    public FlagVarRules Flags { get; }

    /// <summary>Which var ids the game accepts, what each range is, and the ids no game code uses.</summary>
    public FlagVarRules Vars { get; }

    /// <summary>The build's names for species, moves, items, flags, maps and the rest, with their values.</summary>
    public GameIds Ids { get; }

    /// <summary>
    /// The developer state layout of the same build (<c>data/state-layouts</c>), which
    /// <see cref="ADMG101.GameState.PokemonRecord"/> and <see cref="ADMG101.GameState.GameStateView"/> read. Null when the SDK carries none for this build.
    /// </summary>
    public StateLayout? StateLayout => _stateLayout.Value;

    /// <summary>The game ids of the Emerald Expansion builds whose descriptor the platform carries.</summary>
    public static IReadOnlyList<string> EmbeddedGameIds =>
        [.. SdkHost.Context.Descriptors.Embedded.Where(i => i.ModGameId == ExpansionSdk.ModGameId).Select(i => i.GameId)];

    /// <summary>A struct's layout.</summary>
    /// <exception cref="KeyNotFoundException">The descriptor has no such struct.</exception>
    public StructLayout Struct(string name) => Descriptor.Struct(name);

    /// <summary>A constant's value.</summary>
    /// <exception cref="KeyNotFoundException">The descriptor has no such constant.</exception>
    public long Constant(string name) => Descriptor.Constant(name);

    /// <summary>What a table symbol holds.</summary>
    /// <exception cref="KeyNotFoundException">The descriptor has no such table.</exception>
    public TableLayout Table(string symbol) => Descriptor.Table(symbol);

    /// <summary>The precomputed reader for <c>structName.fieldName</c>.</summary>
    /// <exception cref="KeyNotFoundException">The descriptor has no such struct or field.</exception>
    public FieldAccess Access(string structName, string fieldName) => Descriptor.Access(structName, fieldName);

    /// <summary>The layout of a build whose descriptor the platform carries.</summary>
    /// <exception cref="KeyNotFoundException">None is carried for <paramref name="gameId"/>.</exception>
    public static SdkLayout LoadEmbedded(string gameId) => From(SdkHost.Context.Descriptors.Load(gameId));

    /// <summary>Reads a descriptor file as an Emerald Expansion layout.</summary>
    /// <exception cref="InvalidDataException">It is not a valid descriptor with the Emerald sections.</exception>
    public static SdkLayout Parse(Stream stream) => From(GameApiDescriptor.Parse(stream));

    /// <summary>The Emerald Expansion layout over a descriptor.</summary>
    /// <exception cref="InvalidDataException">The descriptor lacks the Emerald sections (flags, vars, ids) or they are malformed.</exception>
    public static SdkLayout From(GameApiDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        try
        {
            return new SdkLayout(descriptor, FlagVarRules.Read("flag", Section(descriptor, "flags")), FlagVarRules.Read("var", Section(descriptor, "vars")), GameIds.Read(Section(descriptor, "ids")));
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"The {descriptor.Identity.GameId} descriptor's Emerald sections are malformed: {e.Message}", e);
        }
    }

    private static JsonElement Section(GameApiDescriptor descriptor, string name) =>
        descriptor.TryGetSection(name, out var section) ? section : throw new InvalidDataException($"The {descriptor.Identity.GameId} descriptor has no {name} section.");

    private static StateLayout? LoadStateLayout(string gameId)
    {
        using var stream = typeof(SdkLayout).Assembly.GetManifestResourceStream(StateLayoutResourcePrefix + gameId + ".json");
        return stream is null ? null : ADMG101.GameState.StateLayout.Parse(stream);
    }
}
/// <summary>When the game clears the ids of a range.</summary>
public enum ClearedWhen
{
    /// <summary>Only when the game itself sets them.</summary>
    Never,

    /// <summary>On every map load.</summary>
    MapLoad,

    /// <summary>When the day changes.</summary>
    Daily,

    /// <summary>On a new game.</summary>
    NewGame,

    /// <summary>At battle start or end.</summary>
    Battle,

    /// <summary>Always: the id has no storage.</summary>
    Always,
}

/// <summary>
/// Where the game keeps how many ids of a range it holds now: a <c>u32</c> field of a struct symbol, such as
/// <c>gADMG_RegistryCounts.addedTrainers</c> for the added trainers' defeat flags.
/// </summary>
/// <param name="Symbol">The symbol that holds the struct (<c>gADMG_RegistryCounts</c>).</param>
/// <param name="Struct">The struct's C tag (<c>ADMG_RegistryCounts</c>).</param>
/// <param name="Field">The field (<c>addedTrainers</c>).</param>
public sealed record FlagVarCount(string Symbol, string Struct, string Field);

/// <summary>A range of flag or var ids the game accepts, and how it keeps them.</summary>
/// <param name="Kind">
/// The range's name in the layout (<c>temp</c>, <c>persistent</c>, <c>daily</c>, <c>kantoNative</c>,
/// <c>addedTrainerDefeats</c>...).
/// </param>
/// <param name="First">The first id.</param>
/// <param name="Last">The last id the game's accessors could take; with a <paramref name="Count"/>, fewer may hold anything.</param>
/// <param name="IsSaved">Whether the ids live in <c>SaveBlock1</c>, which the save keeps.</param>
/// <param name="Cleared">When the game clears them.</param>
/// <param name="Note">Where the rule comes from.</param>
/// <param name="Count">
/// Null when the game accepts every id of the range. Otherwise the game accepts only the first <em>count</em> ids from
/// <paramref name="First"/>, where the count is a value it sets when it starts (the added trainers' defeat flags: one per
/// trainer mods added); an id past it is refused.
/// </param>
// aislop-ignore-next-line complexity/too-many-params -- a positional record: these are its properties
public sealed record FlagVarRegion(string Kind, uint First, uint Last, bool IsSaved, ClearedWhen Cleared, string Note, FlagVarCount? Count = null)
{
    /// <summary>Whether <paramref name="id"/> is in the range (for a counted range, its widest extent).</summary>
    public bool Contains(uint id) => id >= First && id <= Last;
}

/// <summary>
/// Which flag (or var) ids the game accepts. An id outside every region, or one the game refuses inside its region, makes the
/// game's accessor record a state rejection, which can abandon a battle start; never pass one.
/// </summary>
public sealed class FlagVarRules
{
    private readonly FrozenSet<uint> _rejected;

    private FlagVarRules(string kind, IReadOnlyList<FlagVarRegion> regions, IReadOnlyList<uint> rejected, IReadOnlyList<uint> free, string freeProvenance, string freeCaution)
    {
        Kind = kind;
        Regions = regions;
        Rejected = rejected;
        _rejected = rejected.ToFrozenSet();
        Free = free;
        FreeProvenance = freeProvenance;
        FreeCaution = freeCaution;
    }

    /// <summary><c>flag</c> or <c>var</c>.</summary>
    public string Kind { get; }

    /// <summary>The ranges the game accepts, in id order of the layout.</summary>
    public IReadOnlyList<FlagVarRegion> Regions { get; }

    /// <summary>Ids inside a region that the game refuses all the same (ADMG reserved mirrors).</summary>
    public IReadOnlyList<uint> Rejected { get; }

    /// <summary>Saved ids no code, script or data of the build uses, in ascending order.</summary>
    public IReadOnlyList<uint> Free { get; }

    /// <summary>How <see cref="Free"/> was found.</summary>
    public string FreeProvenance { get; }

    /// <summary>What to keep in mind before storing anything in a <see cref="Free"/> id.</summary>
    public string FreeCaution { get; }

    /// <summary>
    /// The region of an id the game accepts, or null for one it refuses. For a region with a <see cref="FlagVarRegion.Count"/>,
    /// the game accepts only as many of its ids as the running game's count says (<see cref="FlagVarStore.IsValid"/> reads it).
    /// </summary>
    public FlagVarRegion? RegionOf(uint id)
    {
        if (_rejected.Contains(id))
        {
            return null;
        }

        foreach (var region in Regions)
        {
            if (region.Contains(id))
            {
                return region;
            }
        }

        return null;
    }

    /// <summary>Whether the id is in a range the game accepts (for a counted range, see <see cref="RegionOf"/>).</summary>
    public bool IsValid(uint id) => RegionOf(id) is not null;

    internal static FlagVarRules Read(string kind, JsonElement e)
    {
        var regions = e.GetProperty("regions").EnumerateArray().Select(r => new FlagVarRegion(
            r.RequiredString("kind"),
            r.GetProperty("first").GetUInt32(),
            r.GetProperty("last").GetUInt32(),
            r.GetProperty("saved").GetBoolean(),
            r.GetProperty("cleared").GetString() switch
            {
                "never" => ClearedWhen.Never,
                "map-load" => ClearedWhen.MapLoad,
                "daily" => ClearedWhen.Daily,
                "new-game" => ClearedWhen.NewGame,
                "battle" => ClearedWhen.Battle,
                "always" => ClearedWhen.Always,
                var other => throw new InvalidDataException($"Unknown clear rule {other}."),
            },
            r.RequiredString("note"),
            r.TryGetProperty("count", out var count) ? ReadCount(count) : null)).ToList();
        var ordered = regions.OrderBy(r => r.First).ToList();
        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].First <= ordered[i - 1].Last)
            {
                throw new InvalidDataException($"The {kind} regions {ordered[i - 1].Kind} and {ordered[i].Kind} overlap.");
            }
        }

        var rejected = e.GetProperty("rejected").EnumerateArray().Select(x => x.GetUInt32()).ToList();
        var free = e.GetProperty("free").EnumerateArray().Select(x => x.GetUInt32()).ToList();
        var rules = new FlagVarRules(kind, regions, rejected, free, e.RequiredString("freeProvenance"), e.RequiredString("freeCaution"));
        foreach (uint id in free)
        {
            if (rules.RegionOf(id) is not { IsSaved: true, Cleared: ClearedWhen.Never })
            {
                throw new InvalidDataException($"Free {kind} 0x{id:X} is not a saved persistent id.");
            }
        }

        return rules;
    }

    // "count": {"symbol": "gADMG_RegistryCounts", "field": "ADMG_RegistryCounts.addedTrainers"}
    private static FlagVarCount ReadCount(JsonElement count)
    {
        string field = count.RequiredString("field");
        int dot = field.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 && dot < field.Length - 1
            ? new FlagVarCount(count.RequiredString("symbol"), field[..dot], field[(dot + 1)..])
            : throw new FormatException($"A region count field must be Struct.field, not {field}.");
    }
}