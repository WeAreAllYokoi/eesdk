
namespace EmeraldExpansion.Sdk;

/// <summary>The live overworld weathers (include/constants/weather.h, WEATHER_NONE..WEATHER_UNDERWATER_BUBBLES): the ones a map can show.</summary>
public enum FieldWeather : uint
{
    /// <summary>
    /// No weather effect (<c>WEATHER_NONE</c>). It's also what shows on screen when the saved weather is
    /// <c>WEATHER_FOG</c>, which has no live form of its own; the save keeps <c>WEATHER_FOG</c>.
    /// </summary>
    None,

    /// <summary>Sunshine with clouds (<c>WEATHER_SUNNY_CLOUDS</c>).</summary>
    SunnyClouds,

    /// <summary>Clear sunshine (<c>WEATHER_SUNNY</c>).</summary>
    Sunny,

    /// <summary>Rain (<c>WEATHER_RAIN</c>).</summary>
    Rain,

    /// <summary>Snow (<c>WEATHER_SNOW</c>). The game's own weather list marks it as unused.</summary>
    Snow,

    /// <summary>Rain with thunder (<c>WEATHER_RAIN_THUNDERSTORM</c>).</summary>
    RainThunderstorm,

    /// <summary>Horizontal fog (<c>WEATHER_FOG_HORIZONTAL</c>).</summary>
    FogHorizontal,

    /// <summary>Falling volcanic ash (<c>WEATHER_VOLCANIC_ASH</c>).</summary>
    VolcanicAsh,

    /// <summary>A sandstorm (<c>WEATHER_SANDSTORM</c>).</summary>
    Sandstorm,

    /// <summary>Diagonal fog (<c>WEATHER_FOG_DIAGONAL</c>). The game's own weather list marks it as unused.</summary>
    FogDiagonal,

    /// <summary>
    /// <c>WEATHER_UNDERWATER</c>. It runs the same effect as <see cref="FogHorizontal"/>, though the game's palette
    /// handling only treats Fog Horizontal specially. The game's own weather list marks it as unused.
    /// </summary>
    Underwater,

    /// <summary>Overcast shade (<c>WEATHER_SHADE</c>).</summary>
    Shade,

    /// <summary>Drought-strength sunlight (<c>WEATHER_DROUGHT</c>).</summary>
    Drought,

    /// <summary>
    /// Heavy rain (<c>WEATHER_DOWNPOUR</c>). It has its own setup, then runs on the thunderstorm effect's main loop and
    /// finish step.
    /// </summary>
    Downpour,

    /// <summary>Underwater bubbles (<c>WEATHER_UNDERWATER_BUBBLES</c>), the last of the live weathers.</summary>
    UnderwaterBubbles,
}

/// <summary>
/// The weather now: the saved weather (SaveBlock1.weather, what the map asked for, already resolved), the live weather showing and
/// the one it is changing to (gWeather), whether that change is complete, the Route 119/123 cycle stage and the daily seed
/// WEATHER_DYNAMIC draws with.
/// </summary>
public readonly record struct WeatherState(uint Saved, uint Current, uint Next, bool ChangeComplete, uint CycleStage, uint DailySeed);

/// <summary>A weather and its weight (how many times it is repeated in the pool the game draws from).</summary>
public readonly record struct WeightedWeather(FieldWeather Weather, int Weight = 1);

/// <summary>Which day a cycle follows: the game's day count (VAR_DAYS, any length), or the save's Route 119/123 stage (four entries).</summary>
public enum WeatherCycleClock
{
    /// <summary>
    /// Moves on one entry for each day of the game's day count (<c>VAR_DAYS</c>), starting over after the last one. A
    /// cycle of this kind can have anywhere from 1 to 255 entries.
    /// </summary>
    Day,

    /// <summary>
    /// Follows the four-step stage that the Route 119 and Route 123 cycles use (<c>weatherCycleStage</c> in the save).
    /// A cycle of this kind needs exactly four entries, the value of <c>ADMG_WEATHER_CYCLE_LENGTH</c>.
    /// </summary>
    Stage
}

/// <summary>Where a <see cref="WeatherRequest"/> is, from the moment it's made until it finishes.</summary>
public enum WeatherRequestState
{
    /// <summary>
    /// Waiting for the next idle field boundary, where the SDK hands the change to the game. This is the only state in
    /// which a request can be cancelled.
    /// </summary>
    Queued,

    /// <summary>
    /// The game accepted the change, and the field weather is moving towards <see cref="WeatherRequest.Target"/>. The SDK
    /// looks again at each idle field boundary until the change settles.
    /// </summary>
    Transitioning,

    /// <summary>The weather on screen has reached the target, and the game says the change is finished.</summary>
    Completed,

    /// <summary>The game wouldn't start the change. <see cref="WeatherRequest.Rejection"/> says why.</summary>
    Refused,

    /// <summary>
    /// Something else took over. Either the same mod asked for another weather change before this one finished, or,
    /// during the transition, the game started heading for a different weather.
    /// </summary>
    Superseded,

    /// <summary>
    /// The request was cancelled while still queued, the player went to another map during the transition, or the game
    /// reset.
    /// </summary>
    Cancelled
}

/// <summary>A mod's saved-weather alias (a cycle or a pool): usable wherever the game takes a saved weather (setweather, map assignments).</summary>
public sealed class WeatherAlias
{
    internal WeatherAlias(string key) => Key = key;
    /// <summary>
    /// The alias's unique key: the mod's ID and the alias's name, as <c>modId:name</c>. The aliases of every loaded mod
    /// are numbered together, in the ordinal order of their keys.
    /// </summary>
    public string Key { get; }
    internal uint? AssignedId;
    /// <summary>The alias's weather ID (above WEATHER_COUNT), assigned in key order as the game starts.</summary>
    public uint Id => AssignedId ?? throw new InvalidOperationException("Weather alias IDs are assigned as the game starts.");
}

/// <summary>A weather change a mod asked for. It starts at the next idle field boundary and is followed on later ones.</summary>
public sealed class WeatherRequest
{
    private readonly Lock _sync = new();
    private WeatherRequestState _state = WeatherRequestState.Queued;
    internal WeatherRequest(uint weather, bool persist) { Weather = weather; Persist = persist; }
    /// <summary>
    /// The weather ID that was asked for, exactly as given; the SDK doesn't check it. A live weather, one of the game's
    /// saved-weather aliases or a mod alias's ID can work, and the game refuses anything else.
    /// </summary>
    public uint Weather { get; }
    /// <summary>
    /// Whether the change is saved. A saved change works like the <c>setweather</c> and <c>doweather</c> script commands:
    /// the save keeps the resolved weather, and the game applies it. An unsaved change only alters what's on screen, so a
    /// weather that has nothing to show by itself, such as <c>WEATHER_ABNORMAL</c>, has to be saved.
    /// </summary>
    public bool Persist { get; }
    /// <summary>The live weather the change goes to (known once it starts).</summary>
    public uint Target { get; internal set; }
    /// <summary>
    /// Why the game refused the request, or null if it didn't.
    /// <list type="bullet">
    /// <item><c>ADMG_WEATHER_REQUEST_INVALID</c>: the weather can't be requested. It's <c>WEATHER_FOG</c>, an ID the game
    /// doesn't know, or a mod alias nobody defined. An unsaved request (<see cref="Persist"/> false) is also refused this
    /// way when the weather has nothing to show by itself, such as <c>WEATHER_ABNORMAL</c>, because an unsaved change
    /// can only alter what's on screen.</item>
    /// <item><c>ADMG_WEATHER_REQUEST_FIELD_NOT_IDLE</c>: the game hasn't set up its save blocks yet, the overworld isn't the
    /// running screen, or the field weather task isn't running.</item>
    /// <item><c>result N</c>: any other value the game returned.</item>
    /// </list>
    /// </summary>
    public string? Rejection { get; internal set; }
    /// <summary>Where the request is now. It's safe to read from any thread.</summary>
    public WeatherRequestState State { get { lock (_sync) return _state; } }
    /// <summary>Cancels a request that has not started yet.</summary>
    public bool Cancel() { lock (_sync) { if (_state != WeatherRequestState.Queued) return false; _state = WeatherRequestState.Cancelled; return true; } }
    internal bool Move(WeatherRequestState from, WeatherRequestState to) { lock (_sync) { if (_state != from) return false; _state = to; return true; } }
    internal void Finish(WeatherRequestState state) { lock (_sync) if (_state is WeatherRequestState.Queued or WeatherRequestState.Transitioning) _state = state; }
}

/// <summary>
/// Overworld weather for mods: what the weather is, a checked change from an idle field, custom cycles and weighted
/// pools as saved-weather aliases, WEATHER_DYNAMIC pools per region map section, and the saved weather a map asks for.
/// Definitions are made while mods load; the game resolves them itself when a map loads or a script sets the weather.
/// </summary>
public sealed class GameWeather
{
    private static readonly string[] Results = ["ADMG_WEATHER_REQUEST_STARTED", "ADMG_WEATHER_REQUEST_INVALID", "ADMG_WEATHER_REQUEST_FIELD_NOT_IDLE"];
    /// <summary>
    /// What the weather API needs from the build: native functions, fields and constants. They're checked the first time
    /// <see cref="ExpansionGame.Weather"/> is read, and that read throws if any are missing.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetMapWeather(u32,u32)->u32", "ADMG_GetRegisteredDynamicWeatherPool(u32,u32,ptr)->ptr", "ADMG_TranslateRegisteredWeather(u32,u32,u32)->u32",
            "ADMG_TranslateWeather(u32)->u32", "ADMG_RequestFieldWeather(u32,u32)->u32", "ADMG_IsFieldWeatherRunning()->u32", "IsWeatherChangeComplete()->u8"],
        symbols: ["gWeatherPtr", "gSaveBlock1Ptr"],
        fields: ["Weather.currWeather", "Weather.nextWeather", "Weather.weatherChangeComplete", "SaveBlock1.weather", "SaveBlock1.weatherCycleStage", "SaveBlock1.dailySeed",
            "SaveBlock1.location"],
        constants: ["WEATHER_NONE", "WEATHER_UNDERWATER_BUBBLES", "WEATHER_ABNORMAL", "WEATHER_ROUTE119_CYCLE", "WEATHER_ROUTE123_CYCLE", "WEATHER_FOG",
            "WEATHER_DYNAMIC", "WEATHER_COUNT", "ADMG_WEATHER_REQUEST_PERSIST", "ADMG_WEATHER_CYCLE_LENGTH", .. Results]);

    // Aliases of every loaded mod, numbered in key order when the relocations freeze (one process-wide numbering, as the save keeps the ID)
    private static readonly SortedDictionary<string, Alias> Aliases = new(StringComparer.Ordinal);
    private static bool _numbering;
    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private List<WeatherRequest> _open => _inFlight.Current.Open;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly List<WeatherRequest> Open = [];
    }

    private bool _mapsWrapped, _poolsWrapped, _aliasesWrapped;

    internal GameWeather(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "overworld weather");
        uint live = Named("WEATHER_UNDERWATER_BUBBLES");
        if (live != (uint)FieldWeather.UnderwaterBubbles || Named("WEATHER_NONE") != 0)
            throw new NotSupportedException("The build's live weather IDs differ from FieldWeather.");
        game.Mod.Resetting += Reset;
    }

    /// <summary>The weather now (pure reads).</summary>
    public WeatherState Query(GuestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        uint save = Save1;
        uint weather = Guest.Memory.Read32(_game.Symbols.Address("gWeatherPtr"));
        return new(Get("SaveBlock1", "weather", save), Get("Weather", "currWeather", weather), Get("Weather", "nextWeather", weather),
            Get("Weather", "weatherChangeComplete", weather) != 0, Get("SaveBlock1", "weatherCycleStage", save), Get("SaveBlock1", "dailySeed", save));
    }

    /// <summary>The live weather a saved weather resolves to now, as the game would resolve it (read-only, no save written).</summary>
    public uint Translate(GuestContext context, uint savedWeather) => _game.Functions.Call(context, "ADMG_TranslateWeather", savedWeather).Value;

    /// <summary>
    /// Changes the weather at the next idle field boundary. A persistent change is saved (as <c>setweather</c> + <c>doweather</c>); a
    /// temporary one shows until the next map load. A live weather, the game's saved aliases (Abnormal, the Route 119/123 cycles,
    /// Dynamic) or a mod alias may be asked for; WEATHER_FOG has no live weather and is refused. One open request per mod: a newer one
    /// supersedes it. The request completes when the live weather reaches its target; a map change cancels it.
    /// </summary>
    public WeatherRequest Request(uint weather, bool persist = true)
    {
        var request = new WeatherRequest(weather, persist);
        lock (_sync)
        {
            foreach (var open in _open) open.Finish(WeatherRequestState.Superseded);
            _open.Clear();
            _open.Add(request);
        }
        _game.RunAtFieldBoundary(context => Start(context, request));
        return request;
    }

    /// <summary>
    /// Changes the weather to one a map can show. It's the same as <see cref="Request(uint, bool)"/>, just typed for the
    /// live weathers.
    /// </summary>
    /// <param name="weather">The weather to show.</param>
    /// <param name="persist">True to save the change, false to change only what's on screen.</param>
    public WeatherRequest Request(FieldWeather weather, bool persist = true) => Request((uint)weather, persist);

    private void Start(GuestContext context, WeatherRequest request)
    {
        if (request.State != WeatherRequestState.Queued) { Remove(request); return; }
        uint result = _game.Functions.Call(context, "ADMG_RequestFieldWeather", request.Weather, request.Persist ? Named("ADMG_WEATHER_REQUEST_PERSIST") : 0).Value;
        if (result != Named(Results[0]))
        {
            request.Rejection = Results.Skip(1).FirstOrDefault(name => Named(name) == result) ?? $"result {result}";
            request.Finish(WeatherRequestState.Refused);
            Remove(request);
            return;
        }
        request.Target = Query(context).Next;
        request.Move(WeatherRequestState.Queued, WeatherRequestState.Transitioning);
        uint map = MapId;
        _game.RunAtFieldBoundary(c => Follow(c, request, map));
    }

    private void Follow(GuestContext context, WeatherRequest request, uint map)
    {
        if (request.State != WeatherRequestState.Transitioning) { Remove(request); return; }
        var state = Query(context);
        if (MapId != map) request.Finish(WeatherRequestState.Cancelled);
        else if (state.Next != request.Target) request.Finish(WeatherRequestState.Superseded);
        else if (state.Current == request.Target && state.ChangeComplete) request.Finish(WeatherRequestState.Completed);
        else { _game.RunAtFieldBoundary(c => Follow(c, request, map)); return; }
        Remove(request);
    }

    /// <summary>A saved-weather alias that follows a sequence of live weathers, one entry a day (or by the save's four-stage cycle).</summary>
    public WeatherAlias DefineCycle(string name, IReadOnlyList<FieldWeather> sequence, WeatherCycleClock clock = WeatherCycleClock.Day)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        if (sequence.Count == 0 || sequence.Count > 255) throw new ArgumentException("A cycle has 1-255 entries.", nameof(sequence));
        if (clock == WeatherCycleClock.Stage && sequence.Count != Named("ADMG_WEATHER_CYCLE_LENGTH"))
            throw new ArgumentException($"A stage cycle has the save's {Named("ADMG_WEATHER_CYCLE_LENGTH")} entries.", nameof(sequence));
        foreach (var weather in sequence) RequireLive(weather);
        return Define(name, [.. sequence.Select(w => (uint)w)], clock, false);
    }

    /// <summary>A saved-weather alias drawn from a weighted pool once a day per map, with the draw WEATHER_DYNAMIC uses.</summary>
    public WeatherAlias DefinePool(string name, IReadOnlyList<WeightedWeather> pool) => Define(name, Expand(pool), WeatherCycleClock.Day, true);

    /// <summary>The pool WEATHER_DYNAMIC draws from on maps of this region map section, instead of the default seven.</summary>
    public void SetDynamicPool(uint mapSection, IReadOnlyList<WeightedWeather> pool)
    {
        RequireLoading();
        var entries = Expand(pool);
        _game.Mod.Provide(PoolKey(mapSection), new Pool(entries));
        if (_poolsWrapped) return;
        _game.Functions.Wrap("ADMG_GetRegisteredDynamicWeatherPool", (context, next) =>
        {
            if (!SdkHost.Mod.Providers.TryGetKeyed<Pool>(PoolKey(context.Argument(0)), out var chosen, out _)) { next(); return; }
            uint address = chosen.Address(this);
            Guest.Memory.Write32(context.Argument(2), (uint)chosen.Entries.Length);
            context.Result = address;
        });
        _poolsWrapped = true;
    }

    /// <summary>The saved weather a map asks for when it loads, instead of its header's (a live weather, a game alias or a mod alias).</summary>
    public void AssignMap(uint mapId, uint savedWeather) => Assign(mapId, new Assignment(savedWeather, null));

    /// <summary>
    /// Makes a map ask for a mod alias when it loads, in place of the weather in its header. From there the game
    /// resolves the alias just as it resolves any saved weather. Call it while mods are loading.
    /// </summary>
    /// <param name="mapId">The map's full ID, the value the save keeps in <c>location.mapId</c>.</param>
    /// <param name="alias">The alias the map should ask for.</param>
    /// <exception cref="ArgumentNullException"><paramref name="alias"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Mods have finished loading, so relocations are frozen.</exception>
    public void AssignMap(uint mapId, WeatherAlias alias) => Assign(mapId, new Assignment(0, alias ?? throw new ArgumentNullException(nameof(alias))));

    private void Assign(uint mapId, Assignment assignment)
    {
        RequireLoading();
        if (assignment.Alias is null && !IsSavedWeather(assignment.Weather)) throw new ArgumentOutOfRangeException(nameof(assignment), "Not a saved weather (WEATHER_FOG has no live weather).");
        _game.Mod.Provide(MapKey(mapId), assignment);
        if (_mapsWrapped) return;
        _game.Functions.Wrap("ADMG_GetMapWeather", (context, next) =>
        {
            if (SdkHost.Mod.Providers.TryGetKeyed<Assignment>(MapKey(context.Argument(0)), out var chosen, out _))
                context.Result = chosen.Alias?.Id ?? chosen.Weather;
            else next();
        });
        _mapsWrapped = true;
    }

    private WeatherAlias Define(string name, uint[] entries, WeatherCycleClock clock, bool isPool)
    {
        RequireLoading();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        string key = $"{_game.Mod.Manifest.Id}:{name}";
        Alias alias;
        lock (Aliases)
        {
            if (Aliases.ContainsKey(key)) throw new InvalidOperationException($"Weather alias {key} is defined already.");
            if (Aliases.Count >= 255 - (int)Named("WEATHER_COUNT")) throw new InvalidOperationException("No weather alias IDs are left (the save keeps a u8).");
            alias = new Alias(entries, clock, isPool, new WeatherAlias(key));
            Aliases.Add(key, alias);
            if (!_numbering)
            {
                uint first = Named("WEATHER_COUNT") + 1;
                Guest.Machine.Relocations.Freezing += () =>
                {
                    lock (Aliases) { uint id = first; foreach (var entry in Aliases.Values) entry.Public.AssignedId = id++; }
                };
                _numbering = true;
            }
        }
        if (!_aliasesWrapped)
        {
            _game.Functions.Wrap("ADMG_TranslateRegisteredWeather", (context, next) =>
            {
                Alias? found;
                lock (Aliases) found = Aliases.Values.FirstOrDefault(a => a.Public.AssignedId == context.Argument(0));
                if (found is null) { next(); return; }
                uint index = found.IsPool ? context.Argument(2) : found.Clock == WeatherCycleClock.Stage ? Get("SaveBlock1", "weatherCycleStage", Save1) : context.Argument(1);
                context.Result = found.Entries[(int)(index % (uint)found.Entries.Length)];
            });
            _aliasesWrapped = true;
        }
        return alias.Public;
    }

    private uint[] Expand(IReadOnlyList<WeightedWeather> pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        var entries = new List<uint>();
        foreach (var (weather, weight) in pool)
        {
            RequireLive(weather);
            if (weight < 1) throw new ArgumentOutOfRangeException(nameof(pool), "Weights are 1 or more.");
            entries.AddRange(Enumerable.Repeat((uint)weather, weight));
        }
        if (entries.Count is 0 or > 255) throw new ArgumentException("A pool has 1-255 entries once weights are expanded (the game's count is a u8).", nameof(pool));
        return [.. entries];
    }

    private void RequireLive(FieldWeather weather)
    {
        if ((uint)weather > Named("WEATHER_UNDERWATER_BUBBLES")) throw new ArgumentOutOfRangeException(nameof(weather), "Only live weathers can be shown.");
    }

    private bool IsSavedWeather(uint weather) => weather <= Named("WEATHER_UNDERWATER_BUBBLES")
        || weather == Named("WEATHER_ABNORMAL") || weather == Named("WEATHER_ROUTE119_CYCLE") || weather == Named("WEATHER_ROUTE123_CYCLE") || weather == Named("WEATHER_DYNAMIC");

    private static void RequireLoading()
    {
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Define weather while mods load.");
    }

    private uint Save1 => Guest.Memory.Read32(_game.Symbols.Address("gSaveBlock1Ptr"));
    private uint MapId => Guest.Memory.Read32(Save1 + (uint)_game.Layout.Struct("SaveBlock1")["location"].Offset);
    private uint Get(string type, string field, uint at) => _game.Layout.Access(type, field).ReadUInt(at);
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no weather identity {name}.");
    private static ModKey MapKey(uint map) => ModKey.Parse($"game:weather-map/{map}");
    private static ModKey PoolKey(uint section) => ModKey.Parse($"game:weather-pool/{section}");

    internal uint Place(uint[] entries)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(entries.Length, $"mod:{_game.Mod.Manifest.Id}", 4);
        for (int i = 0; i < entries.Length; i++) Guest.Memory.Write8(address + (uint)i, (byte)entries[i]);
        return address;
    }

    private void Remove(WeatherRequest request) { lock (_sync) _open.Remove(request); }

    // A reset ends the open requests; the pools and the entries they placed stay for the session (mods don't load again)
    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _open) request.Finish(WeatherRequestState.Cancelled);
            _open.Clear();
        }
    }

    private sealed record Assignment(uint Weather, WeatherAlias? Alias);

    private sealed class Pool(uint[] entries)
    {
        private ref uint _address => ref _placed.Current.Address;

        // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
        private readonly PerMachine<Placed> _placed = new();

        private sealed class Placed
        {
            internal uint Address;
        }

        public uint[] Entries { get; } = entries;
        public uint Address(GameWeather owner) => _address != 0 ? _address : _address = owner.Place(Entries);
    }

    private sealed class Alias(uint[] entries, WeatherCycleClock clock, bool isPool, WeatherAlias publicAlias)
    {
        public uint[] Entries { get; } = entries;
        public WeatherCycleClock Clock { get; } = clock;
        public bool IsPool { get; } = isPool;
        public WeatherAlias Public { get; } = publicAlias;
    }

    /// <summary>Test seam: the aliases of a finished process.</summary>
    internal static void ResetAliases() { lock (Aliases) { Aliases.Clear(); _numbering = false; } }
}

public sealed partial class ExpansionGame
{
    private GameWeather? _weather;
    /// <summary>Overworld weather (<see cref="GameWeather"/>).</summary>
    public GameWeather Weather => CreateOnce(ref _weather, () => new GameWeather(this));
}
