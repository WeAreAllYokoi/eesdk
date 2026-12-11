using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.ExceptionServices;
using ADMG101.ModApi.Descriptors;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// What a <see cref="GameArrivals.FirstArrival"/> handler gets, at the first idle overworld frame in the map section
/// with no arrival scene left to run.
/// </summary>
/// <param name="Context">The game-thread context of that frame boundary, valid while the handler runs.</param>
/// <param name="MapSection">The map section id (<c>MAPSEC_</c>).</param>
/// <param name="MapSectionName">The <c>MAPSEC_</c> constant's name if the layout has one for the id, else the id as text.</param>
/// <param name="Map">The map id the player is on.</param>
public sealed record FirstArrivalContext(GuestContext Context, int MapSection, string MapSectionName, MapId Map);

/// <summary>
/// Tracks, once per save for this mod, the first time the player arrives in each map section (town, city, route or area)
/// at a gameplay-safe moment when a mod can start a script. Nothing is hooked or stored until a handler subscribes to
/// <see cref="FirstArrival"/>.
/// </summary>
public sealed class GameArrivals
{
    private const string SaveKey = "first-arrivals";

    // The map-script table tag for on-frame scenes, MAP_SCRIPT_ON_FRAME_TABLE in include/constants/map_scripts.h. The
    // build's descriptor carries no value for it (the header only #defines it), and it is part of the map-script data
    // format every map header uses, so it is fixed here.
    private const uint OnFrameTableTag = 2;

    /// <summary>What first-arrival tracking needs from the running build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions:
        [
            "MapHeaderCheckScriptTable(u8)->ptr",
            "ScriptContext_IsEnabled()->u8",
            "ArePlayerFieldControlsLocked()->u8",
            "RunOnTransitionMapScript",
            "Overworld_SendKeysToLinkIsRunning",
            "CB2_ContinueSavedGame",
        ],
        symbols: ["gMapHeader", "gSaveBlock1Ptr", "gMain", "CB2_Overworld"],
        fields: ["MapHeader.regionMapSectionId", "SaveBlock1.location:struct:WarpData", "Main.callback2", "Main.inBattle"]);

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private readonly PerMachine<ArrivalState> _state = new();
    private Action<FirstArrivalContext>? _firstArrival;
    private bool _installed;
    private uint _mapHeader;
    private uint _saveBlock1Ptr;
    private FieldAccess? _regionMapSectionId;
    private FieldAccess? _location;
    private MapField? _warpData;
    private int? _dynamicSection;
    private FrozenDictionary<int, string>? _sectionNames;

    private sealed class ArrivalState
    {
        public int? PendingSection;
        public bool PendOnNextCheck;
        public bool IsCheckQueued;
    }

    internal GameArrivals(ExpansionGame game) => _game = game;

    /// <summary>
    /// Raised once per save for each map section the player arrives in for the first time, at the first idle overworld
    /// frame in that section whose map has no <c>MAP_SCRIPT_ON_FRAME_TABLE</c> arrival scene left to run. A handler
    /// can start a script straight away (<see cref="Scripts.GameScripts.Run"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Never raised or recorded for <c>MAPSEC_DYNAMIC</c> (shared by link rooms, contest halls, SS Tidal and Battle
    /// Pyramid floors). A mod that subscribes mid-save starts counting from the player's next map entry (the section
    /// they are already in isn't raised until they enter it again).
    /// </para>
    /// <para>
    /// Every handler sees the arrival even if an earlier one throws; the single exception (or an
    /// <see cref="AggregateException"/> if several throw) is rethrown after all handlers run. Only one handler should
    /// start a script for an arrival, because a second <see cref="Scripts.GameScripts.Run"/> in the same frame throws.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The build lacks something listed in <see cref="Requirements"/>, <see cref="Capabilities.EventsMap"/> or
    /// <see cref="Capabilities.FieldBoundary"/>.
    /// </exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor or no native save (<see cref="ExpansionGame.SaveData"/>).</exception>
    public event Action<FirstArrivalContext>? FirstArrival
    {
        add
        {
            if (value is null)
            {
                return;
            }

            lock (_sync)
            {
                if (!_installed)
                {
                    _game.Validator.Require(Requirements, "first arrivals");
                    _game.RequireCapability(Capabilities.EventsMap);
                    _game.RequireCapability(Capabilities.FieldBoundary);
                    _ = _game.SaveData;
                    _mapHeader = _game.Symbols.Address("gMapHeader");
                    _saveBlock1Ptr = _game.Symbols.Address("gSaveBlock1Ptr");
                    _regionMapSectionId = _game.Layout.Access("MapHeader", "regionMapSectionId");
                    _location = _game.Layout.Access("SaveBlock1", "location");
                    _warpData = new MapField(_game.Layout, "WarpData");
                    _dynamicSection = TryMapSection("MAPSEC_DYNAMIC", out int dynamicSection) ? dynamicSection : null;
                    _game.Events.MapEntered += OnMapEntered;
                    _game.Events.ContinueGame += OnContinueGame;
                    _game.Mod.Resetting += OnResetting;
                    _installed = true;
                }

                _firstArrival += value;
            }
        }
        remove
        {
            if (value is null)
            {
                return;
            }

            lock (_sync)
            {
                _firstArrival -= value;
            }
        }
    }

    /// <summary>Whether this save has already recorded an arrival in <paramref name="mapSection"/> for this mod.</summary>
    /// <exception cref="NotSupportedException">The build has no native save (<see cref="ExpansionGame.SaveData"/>).</exception>
    public bool HasArrived(int mapSection)
    {
        if (mapSection < 0)
        {
            return false;
        }

        byte[]? bytes = _game.SaveData.Get(SaveKey);
        if (bytes is null)
        {
            return false;
        }

        int byteIndex = mapSection >> 3;
        return byteIndex < bytes.Length && (bytes[byteIndex] & (1 << (mapSection & 7))) != 0;
    }

    /// <summary>Resolves a <c>MAPSEC_</c> constant name to its numeric id in the running build's layout.</summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
    /// <exception cref="KeyNotFoundException">The build's layout has no map section named <paramref name="name"/>.</exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public int MapSection(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return TryMapSection(name, out int id)
            ? id
            : throw new KeyNotFoundException($"This build has no map section named {name}.");
    }

    private bool TryMapSection(string name, out int id)
    {
        if (_game.Layout.Ids.Tables.TryGetValue("mapSections", out var table) && table.TryGetValue(name, out id))
        {
            return true;
        }

        if (_game.Layout.Constants.TryGetValue(name, out long value))
        {
            id = checked((int)value);
            return true;
        }

        id = 0;
        return false;
    }

    private void OnResetting()
    {
        var state = _state.Current;
        state.PendingSection = null;
        state.PendOnNextCheck = false;
        state.IsCheckQueued = false;
    }

    private void OnMapEntered(MapEnteredContext e)
    {
        if (Volatile.Read(ref _firstArrival) is null)
        {
            return;
        }

        int section = ReadCurrentSection();
        var state = _state.Current;
        state.PendOnNextCheck = false;
        if (IsIgnoredOrArrived(section))
        {
            // Clear any earlier unvisited section if the player entered an already-visited or dynamic one before idle
            state.PendingSection = null;
            return;
        }

        state.PendingSection = section;
        if (!state.IsCheckQueued)
        {
            state.IsCheckQueued = true;
            _game.RunAtFieldBoundary(CheckPending);
        }
    }

    private void OnContinueGame(GameEventContext e)
    {
        if (Volatile.Read(ref _firstArrival) is null)
        {
            return;
        }

        // gMapHeader is not loaded yet at CB2_ContinueSavedGame entry; read it on the first idle frame instead
        var state = _state.Current;
        state.PendingSection = null;
        state.PendOnNextCheck = true;
        if (!state.IsCheckQueued)
        {
            state.IsCheckQueued = true;
            _game.RunAtFieldBoundary(CheckPending);
        }
    }

    private void CheckPending(GuestContext context)
    {
        var state = _state.Current;
        state.IsCheckQueued = false;

        int currentSection = ReadCurrentSection();
        if (state.PendOnNextCheck)
        {
            state.PendOnNextCheck = false;
            if (!IsIgnoredOrArrived(currentSection))
            {
                state.PendingSection = currentSection;
            }
        }

        if (state.PendingSection is not { } pending)
        {
            return;
        }

        // A guard: every map load goes through OnMapEntered first, which replaces or clears the pending section, so the
        // player can't normally be in another section here
        if (currentSection != pending)
        {
            state.PendingSection = null;
            return;
        }

        if (IsIgnoredOrArrived(pending))
        {
            state.PendingSection = null;
            return;
        }

        if (!TryGetCurrentMapId(out MapId map))
        {
            state.PendingSection = null;
            return;
        }

        // Wait until any MAP_SCRIPT_ON_FRAME_TABLE scene on this map has finished so we don't preempt it
        if (_game.Functions.Call(context, "MapHeaderCheckScriptTable", OnFrameTableTag) != 0)
        {
            state.IsCheckQueued = true;
            _game.RunAtFieldBoundary(CheckPending);
            return;
        }

        state.PendingSection = null;
        if (Volatile.Read(ref _firstArrival) is not { } handlers)
        {
            return;
        }

        // Commit state before invoking handlers so a throwing handler never leaves this section unrecorded
        RecordArrival(pending);
        RaiseArrival(handlers, new FirstArrivalContext(context, pending, MapSectionName(pending), map));
    }

    private static void RaiseArrival(Action<FirstArrivalContext> handlers, FirstArrivalContext args)
    {
        List<Exception>? errors = null;
        foreach (Action<FirstArrivalContext> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(args);
            }
            catch (Exception e)
            {
                (errors ??= []).Add(e);
            }
        }

        if (errors is { Count: 1 })
        {
            ExceptionDispatchInfo.Capture(errors[0]).Throw();
        }

        if (errors is { Count: > 1 })
        {
            throw new AggregateException(errors);
        }
    }

    private bool IsIgnoredOrArrived(int mapSection) => mapSection == _dynamicSection || HasArrived(mapSection);

    private int ReadCurrentSection() => checked((int)_regionMapSectionId!.ReadUInt(_mapHeader));

    private bool TryGetCurrentMapId(out MapId map)
    {
        map = default;
        uint saveBlock1 = Guest.Memory.Read32(_saveBlock1Ptr);
        if (saveBlock1 == 0 || _location is null || _warpData is null)
        {
            return false;
        }

        map = _warpData.Read(_location.AddressIn(saveBlock1));
        return true;
    }

    private void RecordArrival(int mapSection)
    {
        if (mapSection < 0 || mapSection == _dynamicSection)
        {
            return;
        }

        byte[]? existing = _game.SaveData.Get(SaveKey);
        int byteIndex = mapSection >> 3;
        int neededLength = byteIndex + 1;
        byte[] updated;
        if (existing is null)
        {
            updated = new byte[neededLength];
        }
        else if (existing.Length < neededLength)
        {
            updated = new byte[neededLength];
            existing.CopyTo(updated, 0);
        }
        else
        {
            updated = existing;
        }

        byte mask = (byte)(1 << (mapSection & 7));
        if ((updated[byteIndex] & mask) != 0)
        {
            return;
        }

        updated[byteIndex] |= mask;
        _game.SaveData.Set(SaveKey, updated);
    }

    private string MapSectionName(int mapSection)
    {
        if (_game.Layout.Ids.Tables.TryGetValue("mapSections", out var table) && table.NameOf(mapSection) is { } tableName)
        {
            return tableName;
        }

        _sectionNames ??= BuildSectionNames();
        return _sectionNames.TryGetValue(mapSection, out string? name)
            ? name
            : mapSection.ToString(CultureInfo.InvariantCulture);
    }

    private FrozenDictionary<int, string> BuildSectionNames()
    {
        var names = new Dictionary<int, string>();
        foreach (var (key, value) in _game.Layout.Constants)
        {
            if (key.StartsWith("MAPSEC_", StringComparison.Ordinal)
                && key != "MAPSEC_COUNT"
                && value >= int.MinValue && value <= int.MaxValue)
            {
                names.TryAdd((int)value, key);
            }
        }

        return names.ToFrozenDictionary();
    }
}
