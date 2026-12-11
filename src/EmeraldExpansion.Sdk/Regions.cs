
namespace EmeraldExpansion.Sdk;

/// <summary>A core-series region, as <c>enum Region</c> numbers it (include/constants/regions.h).</summary>
public enum Region
{
    /// <summary>No region (<c>REGION_NONE</c>).</summary>
    None = 0,
    /// <summary>Kanto (<c>REGION_KANTO</c>).</summary>
    Kanto = 1,
    /// <summary>Johto (<c>REGION_JOHTO</c>).</summary>
    Johto = 2,
    /// <summary>Hoenn (<c>REGION_HOENN</c>).</summary>
    Hoenn = 3,
}

/// <summary>What <see cref="GameRegions.Initialize"/> did.</summary>
public enum RegionInitResult
{
    /// <summary>The region's reset ran now.</summary>
    Initialized,

    /// <summary>It ran before in this save; nothing changed.</summary>
    AlreadyInitialized,

    /// <summary>Not a region with retained content to initialize, a new game is being set up, or the game has no save blocks yet.</summary>
    Refused,
}

/// <summary>
/// The regions of the running build (<see cref="ExpansionGame.Regions"/>). An Emerald build keeps Kanto's maps, scripts, trainers
/// and rematches as retained content next to Hoenn's; their story flags and vars are Kanto's own banks, saved with every save slot.
/// On a map whose layout is FRLG content the game uses the FRLG services where both are
/// compiled (PC tiles, TV and object scripts, surfing and cycling music); elsewhere it is unchanged.
/// <para>
/// What is not retained: Kanto's wild encounters (their headers are FRLG-build only, <c>src/data/wild_encounters.h</c>), the FRLG
/// title screen, Oak's introduction and the FRLG credits. A new game is always Emerald's: the game runs one region's reset, never
/// both, and Kanto's content is initialized on its own with <see cref="Initialize"/>.
/// </para>
/// <para>
/// Every query calls the game, so it needs a current <see cref="GuestContext"/> on the game thread (a hook, an event,
/// <see cref="ExpansionGame.RunAtFieldBoundary"/> work).
/// </para>
/// </summary>
public sealed class GameRegions
{
    /// <summary>What the regions need from the build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetMapRegion(u32)->u32", "ADMG_GetCurrentRegion()->u32", "ADMG_IsFrlgContext()->u32",
            "ADMG_InitRegionalContent(u32)->u32", "ADMG_IsRegionInitialized(u32)->u32"],
        constants: ["REGION_KANTO", "REGION_HOENN", "ADMG_REGION_INITIALIZED", "ADMG_REGION_ALREADY_INITIALIZED", "ADMG_REGION_INIT_REFUSED"]);

    private readonly ExpansionGame _game;

    internal GameRegions(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "regions");
        if (Named("REGION_KANTO") != (uint)Region.Kanto || Named("REGION_HOENN") != (uint)Region.Hoenn)
            throw new InvalidOperationException("This build numbers its regions differently from the SDK's Region.");
    }

    /// <summary>The region of <paramref name="map"/>, from its region map section; <see cref="Region.None"/> for a map that cannot be loaded.</summary>
    public Region RegionOf(GuestContext context, MapId map) => (Region)Call(context, "ADMG_GetMapRegion", map.Value);

    /// <summary>The region of the loaded map.</summary>
    public Region Current(GuestContext context) => (Region)Call(context, "ADMG_GetCurrentRegion");

    /// <summary>Whether the loaded map is FRLG content, so the game uses its FRLG services there.</summary>
    public bool IsFrlgContent(GuestContext context) => Call(context, "ADMG_IsFrlgContext") != 0;

    /// <summary>The build's maps in <paramref name="region"/>, by asking the game for each one's region.</summary>
    public IReadOnlyList<MapId> MapsIn(GuestContext context, Region region)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [.. _game.Ids.Maps.Select(entry => entry.Value).Where(map => RegionOf(context, map) == region)];
    }

    /// <summary>Whether <see cref="Initialize"/> has run for <paramref name="region"/> in this save.</summary>
    public bool IsInitialized(GuestContext context, Region region) => Call(context, "ADMG_IsRegionInitialized", (uint)region) != 0;

    /// <summary>
    /// Initializes <paramref name="region"/>'s retained content in the running save, once: for Kanto, the FRLG new game's map flags
    /// and vars (<c>EventScript_ResetAllMapFlagsFrlg</c>, all of them in Kanto's banks, so no Emerald flag or var changes). The result
    /// is saved with the save slot. Call it from <see cref="ExpansionGame.RunAtFieldBoundary"/> work or a script function, never
    /// while the game sets up a new game (it refuses).
    /// </summary>
    public RegionInitResult Initialize(GuestContext context, Region region)
    {
        uint result = Call(context, "ADMG_InitRegionalContent", (uint)region);
        return result == Named("ADMG_REGION_INITIALIZED") ? RegionInitResult.Initialized
            : result == Named("ADMG_REGION_ALREADY_INITIALIZED") ? RegionInitResult.AlreadyInitialized
            : RegionInitResult.Refused;
    }

    // enum ADMG_RegionInitResult and enum Region are id tables of the descriptor (constants.txt [ids])
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value)
        ? checked((uint)value) : throw new KeyNotFoundException($"The build's descriptor has no {name}.");

    private uint Call(GuestContext context, string function, params uint[] arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _game.Functions.Call(context, function, arguments).Value;
    }
}

public sealed partial class ExpansionGame
{
    private GameRegions? _regions;

    /// <summary>The regions: which region a map is in, Kanto's retained content and its one-time initialization.</summary>
    /// <exception cref="InvalidOperationException">The build lacks the regional entry points.</exception>
    public GameRegions Regions => CreateOnce(ref _regions, () => new GameRegions(this));
}
