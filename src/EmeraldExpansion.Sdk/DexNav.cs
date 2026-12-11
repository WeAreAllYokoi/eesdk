
namespace EmeraldExpansion.Sdk;

/// <summary>The native encounter environment for a registered DexNav species.</summary>
public enum DexNavEnvironment
{
    /// <summary>Land encounters.</summary>
    Land,
    /// <summary>Water encounters.</summary>
    Water,
    /// <summary>Hidden encounters whose terrain is chosen from their source data.</summary>
    Hidden,
}

/// <summary>A registered full-width species identity and its independently stored encounter environment.</summary>
public sealed record DexNavSelection(uint Species, DexNavEnvironment Environment);

/// <summary>
/// Access to the native DexNav search-history record. Data access is independent of the DexNav GUI and search-level
/// gameplay policies. Enabling a policy does not open a scene or provide missing field bindings.
/// </summary>
public sealed partial class GameDexNav
{
    private readonly ExpansionGame _game;
    private readonly uint _levelsState;

    /// <summary>Measured host-backed search-history entry points; no optional GUI state is needed to read these records.</summary>
    public static Requirements SearchLevelRequirements { get; } = Requirements.Create(
        functions: ["ADMG_DexNavSearchLevelsAvailable()->u32", "ADMG_GetDexNavSearchLevel(u32)->u32",
                    "ADMG_SetDexNavSearchLevel(u32,u32)->u32", "ADMG_IncrementDexNavSearchLevel(u32)->u32",
                    "ADMG_GetEffectiveDexNavSearchLevel(u32)->u32", "ADMG_GetFeatureStateCount(u32)->u32",
                    "ADMG_ResetFeatureState(u32)->u32"], constants: ["ADMG_FEATURE_STATE_DEXNAV_SEARCH_LEVELS"]);

    /// <summary>Requirements for checking the effective feature selection and its field bindings.</summary>
    public static Requirements ActivationRequirements { get; } = Requirements.Create(functions: ["ADMG_DexNavEnabled()->u32"]);

    /// <summary>Registered selection access, including measured environment values instead of packed species bits.</summary>
    public static Requirements SelectionRequirements { get; } = Requirements.Create(
        functions: ["ADMG_DexNavSelectionAvailable()->u32", "ADMG_GetDexNavRegisteredSpecies()->u32",
                    "ADMG_GetDexNavRegisteredEnvironment()->u32", "ADMG_SetDexNavSelection(u32,u32)->u32"],
        constants: ["ADMG_FEATURE_STATE_DEXNAV_SELECTION", "ENCOUNTER_TYPE_LAND", "ENCOUNTER_TYPE_WATER", "ENCOUNTER_TYPE_HIDDEN"]);

    internal GameDexNav(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(SearchLevelRequirements, "DexNav species search history");
        if (!game.Layout.Descriptor.TryGetNamedValue("ADMG_FEATURE_STATE_DEXNAV_SEARCH_LEVELS", out long id) || id <= 0 || id > uint.MaxValue)
            throw new InvalidDataException("The target has no measured DexNav search-history state identity.");
        _levelsState = (uint)id;
    }

    /// <summary>Whether DexNav is selected and its four required field bindings are present. Does not open a scene.</summary>
    public bool IsEnabled(GuestContext context)
    {
        _game.Validator.Require(ActivationRequirements, "DexNav activation prerequisites");
        return Boolean(_game.Functions.Call(context, "ADMG_DexNavEnabled").Value);
    }

    /// <summary>Whether the host provider can supply search-history storage. This does not enable either gameplay policy.</summary>
    public bool SearchLevelsAvailable(GuestContext context) => Boolean(_game.Functions.Call(context, "ADMG_DexNavSearchLevelsAvailable").Value);

    /// <summary>Number of addressable species slots after content composition; species zero is not an eligible search target.</summary>
    public uint SearchLevelCapacity(GuestContext context) => _game.Functions.Call(context, "ADMG_GetFeatureStateCount", _levelsState).Value;

    /// <summary>Read a persisted level even when its gameplay policy is disabled.</summary>
    public byte GetSearchLevel(GuestContext context, uint species)
    {
        CheckSpecies(context, species);
        uint level = _game.Functions.Call(context, "ADMG_GetDexNavSearchLevel", species).Value;
        return level <= byte.MaxValue ? (byte)level : throw new InvalidOperationException("The host DexNav search-history state is unavailable.");
    }

    /// <summary>Write a persisted level from 0 through 255 without enabling DexNav or its search-level policy.</summary>
    public void SetSearchLevel(GuestContext context, uint species, byte level)
    {
        CheckSpecies(context, species);
        RequireCompleted(_game.Functions.Call(context, "ADMG_SetDexNavSearchLevel", species, level).Value);
    }

    /// <summary>Increment a persisted level, retaining the source maximum of 255. Does not enable gameplay.</summary>
    public void IncrementSearchLevel(GuestContext context, uint species)
    {
        CheckSpecies(context, species);
        RequireCompleted(_game.Functions.Call(context, "ADMG_IncrementDexNavSearchLevel", species).Value);
    }

    /// <summary>Level currently used by native encounter-generation consumers; zero when their independent policy is disabled.</summary>
    public byte EffectiveSearchLevel(GuestContext context, uint species)
    {
        CheckSpecies(context, species);
        uint value = _game.Functions.Call(context, "ADMG_GetEffectiveDexNavSearchLevel", species).Value;
        return value <= byte.MaxValue ? (byte)value : throw new InvalidDataException("The native DexNav effective level is not an unsigned byte.");
    }

    /// <summary>Clear this domain's allocated or dormant saved history using the existing native state reset contract.</summary>
    public void ResetSearchLevels(GuestContext context) => RequireCompleted(_game.Functions.Call(context, "ADMG_ResetFeatureState", _levelsState).Value);

    /// <summary>Whether the existing species binding and host-backed environment record are available, even while gameplay is disabled.</summary>
    public bool SelectionAvailable(GuestContext context)
    {
        _game.Validator.Require(SelectionRequirements, "DexNav registered selection");
        return Boolean(_game.Functions.Call(context, "ADMG_DexNavSelectionAvailable").Value);
    }

    /// <summary>Read the registered species and environment. Null means the available binding contains no selected species.</summary>
    public DexNavSelection? GetSelection(GuestContext context)
    {
        RequireSelection(context);
        uint species = _game.Functions.Call(context, "ADMG_GetDexNavRegisteredSpecies").Value;
        uint environment = _game.Functions.Call(context, "ADMG_GetDexNavRegisteredEnvironment").Value;
        DexNavEnvironment selected = Enum.GetValues<DexNavEnvironment>().SingleOrDefault(value => EnvironmentValue(value) == environment, (DexNavEnvironment)(-1));
        if (species >= SearchLevelCapacity(context) || !Enum.IsDefined(selected))
            throw new InvalidDataException("The native DexNav selection contains an invalid species or encounter environment.");
        return species == 0 ? null : new DexNavSelection(species, selected);
    }

    /// <summary>Register a full-width species for the next search. Does not start a search or enable DexNav.</summary>
    public void Select(GuestContext context, uint species, DexNavEnvironment environment)
    {
        CheckSpecies(context, species);
        uint nativeEnvironment = EnvironmentValue(environment);
        RequireSelection(context);
        RequireSelectionCompleted(_game.Functions.Call(context, "ADMG_SetDexNavSelection", species, nativeEnvironment).Value);
    }

    /// <summary>Clear the registered species and restore the land environment without changing active search/history state.</summary>
    public void ClearSelection(GuestContext context)
    {
        RequireSelection(context);
        RequireSelectionCompleted(_game.Functions.Call(context, "ADMG_SetDexNavSelection", 0, EnvironmentValue(DexNavEnvironment.Land)).Value);
    }

    private uint EnvironmentValue(DexNavEnvironment environment)
    {
        string name = environment switch
        {
            DexNavEnvironment.Land => "ENCOUNTER_TYPE_LAND",
            DexNavEnvironment.Water => "ENCOUNTER_TYPE_WATER",
            DexNavEnvironment.Hidden => "ENCOUNTER_TYPE_HIDDEN",
            _ => throw new ArgumentOutOfRangeException(nameof(environment)),
        };
        if (!_game.Layout.Descriptor.TryGetNamedValue(name, out long value) || value < 0 || value > uint.MaxValue)
            throw new NotSupportedException($"The target has no measured DexNav environment {name}.");
        return (uint)value;
    }
    private void RequireSelection(GuestContext context)
    {
        if (!SelectionAvailable(context)) throw new InvalidOperationException("DexNav selection requires its species binding and the native host environment-state provider.");
    }
    private static void RequireSelectionCompleted(uint value)
    {
        if (!Boolean(value)) throw new InvalidOperationException("The native DexNav selection was rejected; species and environment were not changed.");
    }

    private void CheckSpecies(GuestContext context, uint species)
    {
        if (species == 0 || species >= SearchLevelCapacity(context)) throw new ArgumentOutOfRangeException(nameof(species), "Species must name a nonzero slot in the composed species table.");
    }
    private static bool Boolean(uint value) => value <= 1 ? value != 0 : throw new InvalidDataException("Native DexNav availability returned a non-Boolean result.");
    private static void RequireCompleted(uint value)
    {
        if (!Boolean(value)) throw new InvalidOperationException("The host DexNav search-history state is unavailable.");
    }
}

public sealed partial class ExpansionGame
{
    private GameDexNav? _dexNav;
    /// <summary>Persisted DexNav species search history, independent of opening the DexNav GUI.</summary>
    public GameDexNav DexNav => CreateOnce(ref _dexNav, () => new GameDexNav(this));
}
