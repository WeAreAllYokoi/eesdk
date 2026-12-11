
namespace EmeraldExpansion.Sdk;

/// <summary>
/// The flag and variable options behind <see cref="GameConfig"/> (<c>B_FLAG_*</c>, <c>B_VAR_*</c>, <c>OW_FLAG_*</c>, ...). In
/// <c>include/config/*.h</c> each is set to a flag or variable ID, or 0 to leave the feature off. Here TRUE binds the target's
/// reserved storage for it and FALSE leaves it at 0; without a claim the compiled value runs. A bound slot is read and
/// written through the ordinary Flags/Vars services. Binding does not start a battle, open DexNav or certify a workflow.
/// </summary>
internal sealed class GameFeatureBindings
{
    private const string Getter = "ADMG_GetFeatureBinding";
    private const string DefaultGetter = "ADMG_GetFeatureBindingDefault";
    private const string SlotGetter = "ADMG_GetFeatureBindingSlot";
    private const string KindGetter = "ADMG_GetFeatureBindingKind";

    internal static readonly IReadOnlyList<string> All =
    [
        "B_EV_CAP_VARIABLE",
        "B_FLAG_AI_VS_AI_BATTLE",
        "B_FLAG_BADGE_BOOST_ATTACK",
        "B_FLAG_BADGE_BOOST_DEFENSE",
        "B_FLAG_BADGE_BOOST_SPATK",
        "B_FLAG_BADGE_BOOST_SPDEF",
        "B_FLAG_BADGE_BOOST_SPEED",
        "B_FLAG_DYNAMAX_BATTLE",
        "B_FLAG_FOLLOWERS_DISABLED",
        "B_FLAG_INVERSE_BATTLE",
        "B_FLAG_NO_WHITEOUT",
        "B_FLAG_SKY_BATTLE",
        "B_FLAG_SLEEP_CLAUSE",
        "B_FLAG_TERA_ORB_CHARGED",
        "B_FLAG_TERA_ORB_NO_COST",
        "B_FLAG_VICTORY_CATCH_GUARANTEED",
        "B_FLAG_VICTORY_CATCH_RANDOM",
        "B_LEVEL_CAP_VARIABLE",
        "B_VAR_DIFFICULTY",
        "B_VAR_NO_BAG_USE",
        "B_VAR_SKY_BATTLE",
        "B_VAR_WILD_AI_FLAGS",
        "DN_FLAG_DETECTOR_MODE",
        "DN_FLAG_DEXNAV_GET",
        "DN_FLAG_SEARCHING",
        "DN_VAR_SPECIES",
        "DN_VAR_STEP_COUNTER",
        "FLAG_TEXT_SPEED_INSTANT",
        "FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE",
        "FNPC_FLAG_PARTNER_WILD_BATTLES",
        "I_EXP_SHARE_FLAG",
        "I_ORAS_DOWSING_FLAG",
        "I_VS_SEEKER_CHARGING",
        "OW_FLAG_MOVE_UNION_ROOM_CHECK",
        "OW_FLAG_NO_COLLISION",
        "OW_FLAG_NO_TRAINER_SEE",
        "OW_FLAG_PAUSE_TIME",
        "OW_FLAG_POKE_RIDER",
        "OW_FLAG_SUPPRESS_NAME_BOX",
        "OW_FOLLOWERS_ALLOWED_MET_LOC",
        "OW_FOLLOWERS_ALLOWED_MET_LVL",
        "OW_FOLLOWERS_ALLOWED_SPECIES",
        "P_FLAG_EGG_MOVES",
        "P_FLAG_FORCE_NO_SHINY",
        "P_FLAG_FORCE_SHINY",
        "P_FLAG_SUMMARY_SCREEN_IV_EV_INFO",
        "P_FLAG_TUTOR_MOVES",
        "P_POKERUS_FLAG_INFECTION",
        "VAR_LAST_REPEL_LURE_USED",
        "WE_FLAG_FORCE_DOUBLE_WILD",
        "WE_FLAG_NO_CATCHING",
        "WE_FLAG_NO_ENCOUNTER",
        "WE_FLAG_NO_RUNNING",
        "WE_OWE_FLAG_DISABLED",
        "WE_SMART_WILD_AI_FLAG"
    ];
    private static readonly HashSet<string> Known = new(All, StringComparer.Ordinal);
    private static readonly string[] Pins = [Getter + "(u32)->u32", DefaultGetter + "(u32)->u32", SlotGetter + "(u32)->u32", KindGetter + "(u32)->u32"];
    private static readonly string[] KindPins = ["ADMG_BINDING_KIND_FLAG", "ADMG_BINDING_KIND_VAR"];

    internal static Requirements Requirements { get; } = Requirements.Create(functions: Pins, constants: KindPins);
    internal static Requirements RequirementsFor(string source) => Requirements.Create(functions: Pins, constants: [.. KindPins, Constant(source)]);

    private readonly ExpansionGame _game;
    private readonly Dictionary<string, ushort> _slots = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, string> _sources = [];
    private readonly uint _flagKind, _varKind;
    private bool _installed;

    internal GameFeatureBindings(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "effective native feature bindings");
        uint Kind(string name)
        {
            if (!game.Layout.Descriptor.TryGetNamedValue(name, out long value) || value <= 0 || value > uint.MaxValue)
                throw new InvalidDataException($"{name} is not a positive native binding kind.");
            return (uint)value;
        }
        _flagKind = Kind(KindPins[0]);
        _varKind = Kind(KindPins[1]);
        if (_flagKind == _varKind) throw new InvalidDataException("Native flag and variable binding kinds must be distinct.");
        foreach (string source in All)
        {
            if (!game.Layout.Descriptor.TryGetNamedValue(Constant(source), out long value)) continue;
            if (value is <= 0 or > ushort.MaxValue)
                throw new InvalidDataException($"{Constant(source)} is not a nonzero 16-bit binding identity.");
            var region = game.Layout.Flags.RegionOf((uint)value) ?? game.Layout.Vars.RegionOf((uint)value);
            if (region is null || region.Kind != "featureBinding")
                throw new InvalidDataException($"{Constant(source)} has no measured feature binding storage region.");
            _slots.Add(source, (ushort)value);
            _sources.Add((uint)value, source);
        }
    }

    /// <summary>The binding options this target measured.</summary>
    internal IEnumerable<string> Available => _slots.Keys;

    internal static bool IsBinding(string source) => Known.Contains(source);

    /// <summary>The reserved storage ID measured from this target. The bank is directly addressable even while unbound.</summary>
    internal ushort Slot(string source) => _slots.TryGetValue(source, out ushort slot) ? slot : throw Missing(source);

    /// <summary>Bind this option to its reserved slot (TRUE), or leave it at 0 (FALSE).</summary>
    internal void Configure(string source, bool bound)
    {
        _ = Slot(source);
        if (Guest.Machine.Relocations.IsFrozen)
            throw new InvalidOperationException("Configure options while mods load, before content composition and scene initialization.");
        _game.Mod.Provide(Key(source), new Selection(bound));
        if (_installed) return;
        _game.Functions.Wrap(Getter, (context, next) =>
        {
            if (_sources.TryGetValue(context.Argument(0), out var selected) && SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(selected), out var claim, out _))
                context.Result = claim.Bound ? Slot(selected) : 0u;
            else next();
        });
        _installed = true;
    }

    /// <summary>The effective flag or variable ID; 0 means the feature is off.</summary>
    internal ushort Current(GuestContext context, string source) => Read(context, Getter, source);
    /// <summary>The compiled ID, independent of mod selections.</summary>
    internal ushort Default(GuestContext context, string source) => Read(context, DefaultGetter, source);
    internal static IReadOnlyList<ModKeyConflict> Conflicts => SdkHost.Mod.Providers.KeyedConflicts<Selection>();

    private ushort Read(GuestContext context, string function, string source)
    {
        uint slot = Slot(source);
        uint kind = _game.Functions.Call(context, KindGetter, slot).Value;
        if ((kind != _flagKind && kind != _varKind) || _game.Functions.Call(context, SlotGetter, slot).Value != slot)
            throw new NotSupportedException($"The running native target has no matching storage for {source}.");
        bool isFlag = _game.Layout.Flags.RegionOf(slot)?.Kind == "featureBinding";
        if ((kind == _flagKind) != isFlag)
            throw new InvalidDataException($"The native binding kind disagrees with the measured region for {source}.");
        uint value = _game.Functions.Call(context, function, slot).Value;
        return value <= ushort.MaxValue ? (ushort)value
            : throw new InvalidDataException($"Native binding {source} returned an ID wider than a script operand.");
    }

    private static string Constant(string source) => "ADMG_BINDING_" + source;
    private static ModKey Key(string source) => ModKey.Parse("game:config/" + source.ToLowerInvariant());
    private static Exception Missing(string source) => new NotSupportedException($"The target descriptor has no {Constant(source)}.");
    private sealed record Selection(bool Bound);
}

public sealed partial class ExpansionGame
{
    private GameFeatureBindings? _featureBindings;
    internal GameFeatureBindings FeatureBindings => CreateOnce(ref _featureBindings, () => new GameFeatureBindings(this));
}
