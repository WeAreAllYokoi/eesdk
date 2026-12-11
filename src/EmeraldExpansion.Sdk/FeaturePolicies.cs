
namespace EmeraldExpansion.Sdk;

/// <summary>
/// The native on/off selectors behind <see cref="GameConfig"/>: each one stands for a Boolean option of
/// <c>include/config/*.h</c> and is named by it. Selection uses the mod ownership, conflict reporting and failed-load
/// cleanup; without a claim the native default runs. A selection is not a request to open a scene or proof that a feature's
/// other prerequisites are met.
/// </summary>
internal sealed class GameFeaturePolicies
{
    private const string Getter = "ADMG_GetFeaturePolicy";
    private const string DefaultGetter = "ADMG_GetFeaturePolicyDefault";
    private const string Known = "ADMG_IsFeaturePolicyKnown";

    /// <summary>A policy: its source option, measured native identity, whether the native selector means the opposite of the
    /// source option (it enables what the option hides), and what it does.</summary>
    internal sealed record Policy(string Source, string Constant, bool Inverted, string Description);

    internal static readonly IReadOnlyList<Policy> All =
    [
        new("P_SUMMARY_SCREEN_MOVE_RELEARNER", "ADMG_POLICY_SUMMARY_MOVE_RELEARNER", false, "Offer eligible move relearning with Start on the Summary moves pages."),
        new("P_SUMMARY_SCREEN_NATURE_COLORS", "ADMG_POLICY_SUMMARY_NATURE_COLORS", false, "Color nature-boosted and nature-reduced Summary stats red and blue."),
        new("P_SUMMARY_SCREEN_RENAME", "ADMG_POLICY_SUMMARY_RENAME", false, "Offer renaming owned, non-egg Pokémon from the Summary information page."),
        new("C_HIDE_CONTEST_DATA", "ADMG_POLICY_CONTEST_INFORMATION", true, "Hide contest information in Summary, move relearning and shared move information windows (TRUE hides it)."),
        new("P_SHOW_DYNAMIC_TYPES", "ADMG_POLICY_DYNAMIC_MOVE_TYPES", false, "Show the Pokémon's current dynamic move types in Summary and the battle move interface."),
        new("I_FISHING_CHAIN", "ADMG_POLICY_FISHING_CHAIN", false, "Fishing-only additional shiny checks from the fishing streak."),
        new("P_CAN_FORGET_HIDDEN_MOVE", "ADMG_POLICY_FORGET_HIDDEN_MOVES", false, "Allow the native forgetting workflows to remove hidden moves."),
        new("POKEDEX_PLUS_HGSS", "ADMG_POLICY_HGSS_POKEDEX", false, "Select the retained HGSS-style Pokédex consumers."),
        new("P_SUMMARY_SCREEN_IV_EV_INFO", "ADMG_POLICY_SUMMARY_IV_EV", false, "Allow cycling between stats, individual values and effort values on the summary skills page."),
        new("OW_BERRY_MUTATIONS", "ADMG_POLICY_BERRY_MUTATIONS", false, "Allow the native neighboring-tree mutation rules and their harvest results."),
        new("OW_USE_FAKE_RTC", "ADMG_POLICY_FAKE_RTC", false, "Use the host-backed in-game calendar; an installed native state provider is also required."),
        new("FNPC_ENABLE_NPC_FOLLOWERS", "ADMG_POLICY_NPC_FOLLOWERS", false, "Select host-backed companion state consumers; scenes and required resources must also be available."),
        new("B_HP_PERCENTAGE_DISPLAY", "ADMG_POLICY_ENEMY_HP_PERCENTAGE", false, "Show opposing Pokémon HP percentages using the retained healthbox graphics and layout."),
        new("B_INFO_ENABLED", "ADMG_POLICY_BATTLE_INFO", false, "Let the player open the battle info screen while choosing an action."),
        new("DEXNAV_ENABLED", "ADMG_POLICY_DEXNAV", false, "Enable retained DexNav scene/search entry points when their flag/variable bindings are present."),
        new("USE_DEXNAV_SEARCH_LEVELS", "ADMG_POLICY_DEXNAV_SEARCH_LEVELS", false, "Use persisted per-species DexNav search levels in encounter generation; independent of GUI selection."),
        new("WE_OW_ENCOUNTERS", "ADMG_POLICY_OVERWORLD_ENCOUNTERS", false, "Generate visible wild Pokémon through the retained native map-encounter system."),
        new("OW_TIME_OF_DAY_ENCOUNTERS", "ADMG_POLICY_TIME_ENCOUNTERS", false, "Use the current game clock to select per-map encounter tables."),
        new("OW_TIME_OF_DAY_DISABLE_FALLBACK", "ADMG_POLICY_DISABLE_TIME_ENCOUNTER_FALLBACK", false, "Leave missing time/category tables empty instead of selecting the configured fallback period."),
        new("MPS_ENABLE_MAP_PREVIEWS", "ADMG_POLICY_MAP_PREVIEWS", false, "Show registered location previews from the native entry-transition path."),
        new("OW_BERRY_MOISTURE", "ADMG_POLICY_BERRY_MOISTURE", false, "Berry soil moisture: soil dries over time and watering refills it, instead of one watering per stage."),
        new("OW_BERRY_ALWAYS_WATERABLE", "ADMG_POLICY_BERRY_ALWAYS_WATERABLE", false, "With moisture on, soil can be watered at any time and dry soil lowers the harvest (Generation 4)."),
        new("OW_BERRY_MULCH_USAGE", "ADMG_POLICY_BERRY_MULCH", false, "Mulch can be scattered on empty soil and changes growth, drying, harvest, regrowth or mutation."),
        new("OW_BERRY_WEEDS", "ADMG_POLICY_BERRY_WEEDS", false, "Weeds can grow on berry plants; pulling them adds the berry's weeding bonus."),
        new("OW_BERRY_PESTS", "ADMG_POLICY_BERRY_PESTS", false, "Pests can gather on growing plants; the player battles them through the tree."),
        new("OW_BERRY_SIX_STAGES", "ADMG_POLICY_BERRY_SIX_STAGES", false, "Berry plants show six growth stages (adding trunk and budding) instead of four."),
        new("OW_BERRY_IMMORTAL", "ADMG_POLICY_BERRY_IMMORTAL", false, "A tree with berries keeps them until picked, never withering or regrowing."),
    ];
    private static readonly IReadOnlyDictionary<string, Policy> BySource = All.ToDictionary(p => p.Source, StringComparer.Ordinal);
    private static readonly string[] FunctionPins = [Getter + "(u32)->u32", DefaultGetter + "(u32)->u32", Known + "(u32)->u32"];

    internal static Requirements Requirements { get; } = Requirements.Create(functions: FunctionPins);
    internal static Requirements RequirementsFor(string source) => Requirements.Create(functions: FunctionPins, constants: [Get(source).Constant]);

    private readonly ExpansionGame _game;
    private readonly Dictionary<string, uint> _ids = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, string> _sources = [];
    private bool _installed;

    internal GameFeaturePolicies(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "native feature policy selectors");
        foreach (var policy in All)
        {
            if (!game.Layout.Descriptor.TryGetNamedValue(policy.Constant, out long value)) continue;
            if (value <= 0 || value > uint.MaxValue) throw new InvalidDataException($"{policy.Constant} is not a valid native policy ID.");
            _ids.Add(policy.Source, (uint)value);
            _sources.Add((uint)value, policy.Source);
        }
    }

    /// <summary>The source options this target measured.</summary>
    internal IEnumerable<string> Available => _ids.Keys;

    internal static bool IsPolicy(string source) => BySource.ContainsKey(source);
    internal static Policy Get(string source) => BySource.TryGetValue(source, out var policy) ? policy
        : throw new ArgumentOutOfRangeException(nameof(source), source, "Not a feature policy option.");

    /// <summary>Select the source option's value (TRUE or FALSE) while mods load.</summary>
    internal void Configure(string source, bool value)
    {
        _ = Id(source);
        if (Guest.Machine.Relocations.IsFrozen)
            throw new InvalidOperationException("Configure options while mods load, before content composition and scene initialization.");
        _game.Mod.Provide(Key(source), new Selection(value != Get(source).Inverted));
        if (_installed) return;
        _game.Functions.Wrap(Getter, (context, next) =>
        {
            if (_sources.TryGetValue(context.Argument(0), out var selected) && SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(selected), out var choice, out _))
                context.Result = choice.Enabled ? 1u : 0u;
            else next();
        });
        _installed = true;
    }

    /// <summary>The source option's effective value, with installed claims applied.</summary>
    internal bool Current(GuestContext context, string source) => Read(context, Getter, source);

    /// <summary>The source option's compiled default, independent of claims.</summary>
    internal bool Default(GuestContext context, string source) => Read(context, DefaultGetter, source);

    internal static IReadOnlyList<ModKeyConflict> Conflicts => SdkHost.Mod.Providers.KeyedConflicts<Selection>();

    private bool Read(GuestContext context, string function, string source)
    {
        uint id = Id(source);
        if (_game.Functions.Call(context, Known, id).Value == 0)
            throw new NotSupportedException($"The running native target does not know option {source}.");
        uint value = _game.Functions.Call(context, function, id).Value;
        if (value > 1) throw new InvalidDataException($"Native Boolean option {source} returned {value}.");
        return (value != 0) != Get(source).Inverted;
    }

    private uint Id(string source) => _ids.TryGetValue(source, out uint id) ? id
        : throw new NotSupportedException($"The target descriptor has no native selector for {source} ({Get(source).Constant}).");

    private static ModKey Key(string source) => ModKey.Parse("game:config/" + source.ToLowerInvariant());

    private sealed record Selection(bool Enabled);
}

public sealed partial class ExpansionGame
{
    private GameFeaturePolicies? _featurePolicies;
    internal GameFeaturePolicies FeaturePolicies => CreateOnce(ref _featurePolicies, () => new GameFeaturePolicies(this));
}
