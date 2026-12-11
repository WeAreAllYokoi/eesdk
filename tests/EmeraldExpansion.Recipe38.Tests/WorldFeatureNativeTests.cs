using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using LibRecomp.Mods;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // World features (the SDK's GameWeather, GameOutbreaks, GameRematches, GameSpotPatterns,
    // GameOverworldEncounters behaviours, GameApricorns, GameCompanion): c-tests/<feature>, one process each, on the prepared game's
    // own code and real frames. Mods define what they need while they load, before the relocations freeze, as a mod does.

    private sealed record WorldSession(FrameHarness H, Func<uint, uint> Section);

    /// <summary>
    /// The host's order for a mod that defines world content: a private native save (its host-owned feature state), every content
    /// kind, optionally the script registry, then the mod's definitions, the freeze, the feature state attached, the private game.
    /// </summary>
    private static WorldSession StartWorld(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string label, bool scripts,
        Action<Func<uint, uint>> define)
    {
        var descriptor = game.Layout.Descriptor;
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(output, label + "-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);
        if (scripts) ScriptRegistry.Install(ScriptEncoding.For(game.Layout), _ => { }, Console.WriteLine, ScriptGameFunctions.For(new GameSymbols(binding, descriptor)));
        // A map's region map section, read from its ROM header (the game's own data; nothing runs before the freeze)
        uint Section(uint map)
        {
            uint groups = game.Symbols.Address("gMapGroups");
            uint header = Memory.Read32(Memory.Read32(groups + (map >> 8) * 4) + (map & 0xFF) * 4);
            return game.Layout.Access("MapHeader", "regionMapSectionId").ReadUInt(header);
        }
        define(Section);
        Relocations.Freeze();
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        NativeSaveStore.Current = save.Store;
        var h = new FrameHarness(game, context);
        h.StartPrivateGame();
        return new(h, Section);
    }

    private static object VerifyWorldFeature(ExpansionGame game, ExpansionGame other, GameAssemblyBinding binding, GuestContext context, string output, string feature) =>
        feature.Split('/')[0] switch
        {
            "weather" => VerifyWeather(game, binding, context, output, feature),
            "outbreaks" => VerifyOutbreakApi(game, binding, context, output, feature),
            "vs-seeker" => VerifyVsSeekerApi(game, binding, context, output, feature),
            "spots" => VerifySpotPatterns(game, other, binding, context, output, feature),
            "owe" => VerifyOweDetectionLimits(game, binding, context, output),
            "apricorns" => VerifyApricorns(game, binding, context, output, feature),
            "npc-followers" => VerifyCompanion(game, binding, context, output, feature),
            _ => throw new InvalidOperationException("No world test for " + feature),
        };

    // ---------------------------------------------------------------- weather

    private static object VerifyWeather(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var weather = game.Weather;
        WeatherAlias cycle = null!, stageCycle = null!, pool = null!;
        uint route101 = game.Ids.Maps["MAP_ROUTE101"].Value, route103 = game.Ids.Maps["MAP_ROUTE103"].Value, route102 = game.Ids.Maps["MAP_ROUTE102"].Value;
        var refusals = new List<string>();
        var w = StartWorld(game, binding, context, output, "weather", scripts: false, section =>
        {
            cycle = weather.DefineCycle("five-day", [FieldWeather.Sunny, FieldWeather.Rain, FieldWeather.Snow, FieldWeather.Sandstorm, FieldWeather.Drought]);
            stageCycle = weather.DefineCycle("stage", [FieldWeather.Shade, FieldWeather.Rain, FieldWeather.Downpour, FieldWeather.Sunny], WeatherCycleClock.Stage);
            pool = weather.DefinePool("snow-or-sand", [new(FieldWeather.Snow), new(FieldWeather.Sandstorm)]);
            weather.SetDynamicPool(section(route101), [new(FieldWeather.Rain, 3), new(FieldWeather.Sunny)]);
            weather.AssignMap(route103, pool);
            weather.AssignMap(route102, game.Layout.Descriptor.TryGetNamedValue("WEATHER_DYNAMIC", out long dynamic) ? (uint)dynamic : throw new InvalidDataException());
            // Composition refusals: a saved-only ID in a pool, an empty cycle, a stage cycle of the wrong length, WEATHER_FOG for a map
            void Refused(string what, Action action) { try { action(); } catch (ArgumentException) { refusals.Add(what); return; } throw new InvalidOperationException(what + " was accepted"); }
            Refused("pool entry WEATHER_FOG", () => weather.DefinePool("bad", [new((FieldWeather)18)]));
            Refused("empty cycle", () => weather.DefineCycle("empty", []));
            Refused("stage cycle of 3", () => weather.DefineCycle("short", [FieldWeather.Sunny, FieldWeather.Rain, FieldWeather.Snow], WeatherCycleClock.Stage));
            Refused("map assigned WEATHER_FOG", () => weather.AssignMap(route101, 18));
            Refused("zero weight", () => weather.DefinePool("zero", [new(FieldWeather.Rain, 0)]));
        });
        var h = w.H;
        uint Named(string name) => h.Named(name);
        void SetDay(uint day) => h.Call("VarSet", Named("VAR_DAYS"), day);
        uint Saved() => game.Layout.Access("SaveBlock1", "weather").ReadUInt(h.Save1);
        try
        {
            h.Warp("MAP_ROUTE101", 8, 12);
            Assert.Equal(Named("WEATHER_COUNT") + 1, cycle.Id); // aliases numbered in key order from WEATHER_COUNT + 1
            switch (feature)
            {
                case "weather/current-and-next-weather":
                {
                    var start = weather.Query(context);
                    Assert.Equal(Named("WEATHER_SUNNY"), start.Saved); // Route 101's header (WEATHER_SUNNY)
                    Assert.Equal(start.Saved, start.Current);
                    Assert.True(start.ChangeComplete);
                    WeatherRequest Run(WeatherRequest request, string what, int limit = 900)
                    {
                        for (int i = 0; i < limit && request.State is WeatherRequestState.Queued or WeatherRequestState.Transitioning; i++) h.Frame();
                        return request;
                    }
                    // A persistent change: the transition runs in the field's weather task on real frames
                    var rain = weather.Request(FieldWeather.Rain);
                    Assert.Equal(WeatherRequestState.Queued, rain.State);
                    h.Frame();
                    var during = weather.Query(context);
                    Assert.Equal(Named("WEATHER_RAIN"), during.Next);
                    int framesToRain = 0;
                    for (; framesToRain < 900 && rain.State != WeatherRequestState.Completed; framesToRain++) h.Frame();
                    var afterRain = weather.Query(context);
                    Assert.Equal(WeatherRequestState.Completed, rain.State);
                    Assert.Equal(Named("WEATHER_RAIN"), afterRain.Current);
                    Assert.Equal(Named("WEATHER_RAIN"), afterRain.Saved);
                    // A temporary change: live weather only, the saved weather kept
                    var sand = Run(weather.Request(FieldWeather.Sandstorm, persist: false), "sandstorm");
                    var afterSand = weather.Query(context);
                    Assert.Equal(WeatherRequestState.Completed, sand.State);
                    Assert.Equal(Named("WEATHER_SANDSTORM"), afterSand.Current);
                    Assert.Equal(Named("WEATHER_RAIN"), afterSand.Saved);
                    // Refused: WEATHER_FOG (no live weather), an ID no mod defines; the field is not changed
                    var fog = Run(weather.Request(Named("WEATHER_FOG")), "fog");
                    var unknown = Run(weather.Request(200), "unknown");
                    Assert.Equal(WeatherRequestState.Refused, fog.State);
                    Assert.Equal("ADMG_WEATHER_REQUEST_INVALID", fog.Rejection);
                    Assert.Equal(WeatherRequestState.Refused, unknown.State);
                    Assert.Equal(afterSand, weather.Query(context));
                    // Outside the field (another main callback) the native request refuses
                    uint callback2 = h.Address("gMain") + (uint)game.Layout.Struct("Main")["callback2"].Offset, saved = Memory.Read32(callback2);
                    Memory.Write32(callback2, h.Address("CB2_ReturnToField") | 1u);
                    uint notIdle = h.Call("ADMG_RequestFieldWeather", Named("WEATHER_SUNNY"), 0);
                    Memory.Write32(callback2, saved);
                    Assert.Equal(Named("ADMG_WEATHER_REQUEST_FIELD_NOT_IDLE"), notIdle);
                    // A newer request supersedes the open one
                    var first = weather.Request(FieldWeather.Snow);
                    var second = Run(weather.Request(FieldWeather.Sunny), "sunny");
                    Assert.Equal(WeatherRequestState.Superseded, first.State);
                    Assert.Equal(WeatherRequestState.Completed, second.State);
                    // A map change cancels a transition still running
                    var cancelled = weather.Request(FieldWeather.Drought);
                    h.Frame();
                    h.Warp("MAP_ROUTE102", 10, 10);
                    for (int i = 0; i < 4; i++) h.Frame();
                    var afterWarp = weather.Query(context);
                    // A saved-only ID reaching the live layer runs as WEATHER_NONE (it indexed past sWeatherFuncs)
                    h.Call("SetNextWeather", Named("WEATHER_FOG"));
                    uint nextAfterFog = weather.Query(context).Next;
                    Assert.Equal(Named("WEATHER_NONE"), nextAfterFog);
                    return new
                    {
                        start, during, framesToRain, afterRain, afterSand, refused = new { fog = fog.Rejection, unknown = unknown.Rejection, notIdle },
                        superseded = first.State.ToString(), cancelledByWarp = cancelled.State.ToString(), afterWarp, nextAfterFog,
                    };
                }
                case "weather/custom-weather-cycles":
                {
                    var days = new List<object>();
                    FieldWeather[] sequence = [FieldWeather.Sunny, FieldWeather.Rain, FieldWeather.Snow, FieldWeather.Sandstorm, FieldWeather.Drought];
                    for (uint day = 0; day < 10; day++)
                    {
                        SetDay(day);
                        h.Call("SetSavedWeather", cycle.Id);
                        Assert.Equal((uint)sequence[day % 5], Saved());
                        days.Add(new { day, saved = Saved() });
                    }
                    // The stage clock follows SaveBlock1.weatherCycleStage, as the Route 119/123 cycles do
                    uint stageAt = h.Save1Field("weatherCycleStage"); // the save blocks move when a map loads: read the pointer now
                    Memory.Write8(stageAt, 2);
                    h.Call("SetSavedWeather", stageCycle.Id);
                    uint stage2 = Saved();
                    Assert.Equal((uint)FieldWeather.Downpour, stage2);
                    h.Call("SetSavedWeather", Named("WEATHER_ROUTE119_CYCLE"));
                    uint route119 = Saved();
                    Assert.Equal(Named("WEATHER_RAIN_THUNDERSTORM"), route119); // the source cycle unchanged
                    Memory.Write8(stageAt, 3);
                    h.Call("UpdateWeatherPerDay", 5);
                    uint stageAfter = Memory.Read8(stageAt);
                    Assert.Equal(0u, stageAfter); // (3 + 5) % 4
                    h.Call("SetSavedWeather", 250); // an alias no loaded mod defines (a save from another mod set)
                    Assert.Equal(Named("WEATHER_NONE"), Saved());
                    // The cycle through the field: a request for the alias shows today's entry
                    SetDay(7);
                    var request = weather.Request(cycle.Id);
                    for (int i = 0; i < 900 && request.State is WeatherRequestState.Queued or WeatherRequestState.Transitioning; i++) h.Frame();
                    Assert.Equal(WeatherRequestState.Completed, request.State);
                    Assert.Equal((uint)FieldWeather.Snow, weather.Query(context).Current);
                    // A map assigned an alias resolves it when it loads (Route 103: the snow-or-sand pool)
                    h.Warp("MAP_ROUTE103", 10, 10);
                    uint route103Saved = Saved();
                    Assert.Contains(route103Saved, new[] { (uint)FieldWeather.Snow, (uint)FieldWeather.Sandstorm });
                    return new { aliases = new { cycle = cycle.Id, stage = stageCycle.Id, pool = pool.Id }, days, stage2, route119, stageAfter, field = weather.Query(context), route103Saved, refusals };
                }
                case "weather/map-specific-weather-probabilities":
                {
                    uint dynamic = Named("WEATHER_DYNAMIC");
                    uint SeedAt() => h.Save1Field("dailySeed"); // the save blocks move when a map loads
                    int rain = 0, sunny = 0;
                    for (uint seed = 0; seed < 64; seed++)
                    {
                        Memory.Write32(SeedAt(), seed * 2654435761u);
                        uint a = weather.Translate(context, dynamic), b = weather.Translate(context, dynamic);
                        Assert.Equal(a, b); // stable for one day's seed
                        if (a == (uint)FieldWeather.Rain) rain++; else if (a == (uint)FieldWeather.Sunny) sunny++;
                        else throw new InvalidOperationException($"Route 101's pool gave {a}");
                    }
                    Assert.Equal(64, rain + sunny);
                    Assert.InRange(rain, 36, 60); // weight 3 of 4: 48 expected
                    // Another section keeps the default seven
                    uint[] defaults = [.. new[] { "WEATHER_SUNNY", "WEATHER_RAIN", "WEATHER_SNOW", "WEATHER_SANDSTORM", "WEATHER_VOLCANIC_ASH", "WEATHER_RAIN_THUNDERSTORM", "WEATHER_DROUGHT" }.Select(Named)];
                    // Route 102 is assigned WEATHER_DYNAMIC: its header's WEATHER_SUNNY is replaced when it loads
                    var route102Days = new List<uint>();
                    for (uint seed = 1; seed <= 6; seed++)
                    {
                        Memory.Write32(SeedAt(), seed * 40503u);
                        h.Warp("MAP_ROUTE102", 10, 10);
                        route102Days.Add(Saved());
                        Assert.Contains(Saved(), defaults);
                    }
                    // Oldale Town has no assignment: its header's weather
                    h.Warp("MAP_OLDALE_TOWN", 10, 10);
                    uint oldale = Saved();
                    Assert.Equal(Named("WEATHER_SUNNY"), oldale);
                    // The pool through a real map load: WEATHER_DYNAMIC on Route 101 (setweather + doweather from the field)
                    h.Warp("MAP_ROUTE101", 8, 12);
                    var request = weather.Request(dynamic);
                    for (int i = 0; i < 900 && request.State is WeatherRequestState.Queued or WeatherRequestState.Transitioning; i++) h.Frame();
                    Assert.Equal(WeatherRequestState.Completed, request.State);
                    Assert.Contains(weather.Query(context).Current, new[] { (uint)FieldWeather.Rain, (uint)FieldWeather.Sunny });
                    return new { route101Section = w.Section(route101), draws = new { rain, sunny }, route102Days, oldale, field = weather.Query(context), refusals };
                }
            }
            throw new InvalidOperationException(feature);
        }
        finally { h.FreeAll(); }
    }

    // ---------------------------------------------------------------- outbreaks

    private static object VerifyOutbreakApi(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var outbreaks = game.Outbreaks;
        bool scripted = feature == "outbreaks/start-or-choose-an-outbreak-dynamically";
        uint Species(string name) => (uint)game.Ids.Species[name];
        uint Move(string name) => (uint)game.Ids.Moves[name];
        uint route101 = game.Ids.Maps["MAP_ROUTE101"].Value;
        var w = StartWorld(game, binding, context, output, "outbreaks", scripted, _ =>
        {
            if (!scripted) return;
            game.Scripts.Define("start", s => s.SetDynamicOutbreak((int)Species("SPECIES_WURMPLE"), 4, (int)Move("MOVE_TACKLE"), (int)Move("MOVE_STRING_SHOT"), 0, 0, 100, 3,
                (int)route101, noReplacement: false).CheckHasActiveOutbreak().CopyVar("VAR_TEMP_1", "VAR_RESULT").End());
            game.Scripts.Define("clear", s => s.ClearActiveOutbreak().CheckHasActiveOutbreak().CopyVar("VAR_TEMP_2", "VAR_RESULT").End());
        });
        var h = w.H;
        uint Named(string name) => h.Named(name);
        var s1 = game.Layout.Struct("SaveBlock1");
        byte[] Fields() => [.. new[] { "outbreakPokemonSpecies", "outbreakPokemonLevel", "outbreakLocation", "outbreakPokemonMoves", "outbreakPokemonProbability", "outbreakDaysLeft" }
            .SelectMany(f => Enumerable.Range(0, s1[f].Size).Select(i => Memory.Read8(h.Save1 + (uint)s1[f].Offset + (uint)i)))];
        var seedot = new OutbreakDefinition(Species("SPECIES_SEEDOT"), [Move("MOVE_BIDE"), Move("MOVE_HARDEN")], 5, 100, 2, route101);
        try
        {
            h.Warp("MAP_ROUTE101", 8, 12);
            switch (feature)
            {
                case "outbreaks/define-an-outbreak":
                {
                    // The game's rows, with their full-width map (MassOutbreak.location is a MapId)
                    var row0 = outbreaks.Static(context, 0)!;
                    Assert.Equal(Species("SPECIES_SEEDOT"), row0.Species);
                    Assert.Equal(game.Ids.Maps["MAP_ROUTE102"].Value, row0.Location);
                    Assert.Null(outbreaks.Static(context, (uint)outbreaks.StaticCount));
                    Assert.Null(outbreaks.Static(context, uint.MaxValue));
                    // Each invalid value refused by the game's own check, nothing written
                    byte[] before = Fields();
                    var cases = new Dictionary<string, OutbreakStartStatus>
                    {
                        ["valid"] = outbreaks.Validate(context, seedot),
                        ["species 0"] = outbreaks.Validate(context, seedot with { Species = 0 }),
                        ["species past the table"] = outbreaks.Validate(context, seedot with { Species = 0xFFFFFF }),
                        ["level 0"] = outbreaks.Validate(context, seedot with { Level = 0 }),
                        ["level 101"] = outbreaks.Validate(context, seedot with { Level = 101 }),
                        ["move past the table"] = outbreaks.Validate(context, seedot with { Moves = [0xFFFFFF] }),
                        ["five moves"] = outbreaks.Validate(context, seedot with { Moves = [1, 2, 3, 4, 5] }),
                        ["probability 101"] = outbreaks.Validate(context, seedot with { Probability = 101 }),
                        ["0 days"] = outbreaks.Validate(context, seedot with { Days = 0 }),
                        ["70000 days"] = outbreaks.Validate(context, seedot with { Days = 70000 }),
                        ["unknown map"] = outbreaks.Validate(context, seedot with { Location = 0xFFFF }),
                    };
                    var native = new Dictionary<string, uint>();
                    // The native check itself for what C# already refuses (the request record is full-width)
                    uint Native(OutbreakDefinition d)
                    {
                        var layout = game.Layout.Descriptor.Struct("ADMG_OutbreakRequest");
                        uint at = context.Reserve(layout.Size);
                        void Set(string f, uint v, int i = 0) { var a = layout.Access(f); Memory.Write32(a.AddressIn(at) + (uint)(i * 4), v); }
                        Set("species", d.Species); for (int i = 0; i < 4; i++) Set("moves", i < d.Moves.Count ? d.Moves[i] : 0, i);
                        Set("level", (uint)d.Level); Set("probability", (uint)d.Probability); Set("daysLeft", (uint)d.Days); Set("location", d.Location);
                        return h.Call("ADMG_StartOutbreak", at, 0);
                    }
                    native["level 0"] = Native(seedot with { Level = 0 });
                    native["probability 101"] = Native(seedot with { Probability = 101 });
                    native["0 days"] = Native(seedot with { Days = 0 });
                    native["70000 days"] = Native(seedot with { Days = 70000 });
                    Assert.Equal(before, Fields());
                    Assert.Equal(OutbreakStartStatus.Started, cases["valid"]);
                    Assert.Equal(OutbreakStartStatus.InvalidSpecies, cases["species 0"]);
                    Assert.Equal(OutbreakStartStatus.InvalidSpecies, cases["species past the table"]);
                    Assert.Equal(OutbreakStartStatus.InvalidLevel, cases["level 0"]);
                    Assert.Equal(OutbreakStartStatus.InvalidLevel, cases["level 101"]);
                    Assert.Equal(OutbreakStartStatus.InvalidMove, cases["move past the table"]);
                    Assert.Equal(OutbreakStartStatus.InvalidMove, cases["five moves"]);
                    Assert.Equal(OutbreakStartStatus.InvalidProbability, cases["probability 101"]);
                    Assert.Equal(OutbreakStartStatus.InvalidDuration, cases["0 days"]);
                    Assert.Equal(OutbreakStartStatus.InvalidDuration, cases["70000 days"]);
                    Assert.Equal(OutbreakStartStatus.InvalidMap, cases["unknown map"]);
                    Assert.Equal(Named("ADMG_OUTBREAK_INVALID_LEVEL"), native["level 0"]);
                    Assert.Equal(Named("ADMG_OUTBREAK_INVALID_PROBABILITY"), native["probability 101"]);
                    Assert.Equal(Named("ADMG_OUTBREAK_INVALID_DURATION"), native["0 days"]);
                    Assert.Equal(Named("ADMG_OUTBREAK_INVALID_DURATION"), native["70000 days"]);
                    // A definition started is the active outbreak, field for field
                    Assert.Equal(OutbreakStartStatus.Started, outbreaks.Start(context, seedot));
                    var active = outbreaks.Query(context)!;
                    Assert.Equal(seedot.Species, active.Species);
                    Assert.Equal([Move("MOVE_BIDE"), Move("MOVE_HARDEN"), 0u, 0u], active.Moves);
                    Assert.Equal((5, 100, 2, route101), (active.Level, active.Probability, active.DaysLeft, active.Location));
                    return new { row0, cases = cases.ToDictionary(c => c.Key, c => c.Value.ToString()), native, active };
                }
                case "outbreaks/start-or-choose-an-outbreak-dynamically":
                {
                    Assert.Null(outbreaks.Query(context));
                    Assert.Equal(OutbreakStartStatus.Started, outbreaks.Start(context, seedot));
                    byte[] running = Fields();
                    var again = outbreaks.Start(context, seedot with { Level = 9 });
                    Assert.Equal(OutbreakStartStatus.AlreadyActive, again);
                    Assert.Equal(running, Fields());
                    // The encounter consumers: on Route 101 the outbreak is the land encounter, with its moves
                    uint test = h.Call("DoMassOutbreakEncounterTest") & 0xFF;
                    Assert.Equal(1u, test);
                    Assert.Equal(1u, h.Call("SetUpMassOutbreakEncounter", 0) & 0xFF);
                    uint enemy = h.EnemyMon(0);
                    uint Mon(string f) => h.Call("GetMonData2", enemy, Named(f));
                    uint MoveSlot(uint slot) => h.Call("GetMonData2", enemy, Named("MON_DATA_MOVE4") - 3 + slot); // MON_DATA_MOVE1.. (only MOVE4 is measured)
                    var wild = new { species = Mon("MON_DATA_SPECIES"), level = Mon("MON_DATA_LEVEL"), move1 = MoveSlot(0), move2 = MoveSlot(1) };
                    Assert.Equal((Species("SPECIES_SEEDOT"), 5u, Move("MOVE_BIDE"), Move("MOVE_HARDEN")), (wild.species, wild.level, wild.move1, wild.move2));
                    // Replace with a row of the game's table, then end it
                    Assert.Equal(OutbreakStartStatus.Started, outbreaks.StartStatic(context, 1, replace: true));
                    var nuzleaf = outbreaks.Query(context)!;
                    Assert.Equal(Species("SPECIES_NUZLEAF"), nuzleaf.Species);
                    Assert.Equal(game.Ids.Maps["MAP_ROUTE114"].Value, nuzleaf.Location);
                    uint elsewhere = h.Call("DoMassOutbreakEncounterTest") & 0xFF; // Route 101 is not Route 114
                    Assert.Equal(0u, elsewhere);
                    Assert.Equal(OutbreakStartStatus.InvalidIndex, outbreaks.StartStatic(context, 99, replace: true));
                    Assert.True(outbreaks.End(context));
                    Assert.Null(outbreaks.Query(context));
                    Assert.Equal(0u, Memory.Read16(h.Save1 + (uint)s1["outbreakPokemonSpecies"].Offset));
                    // Through the event workflow: a mod's script with setdynamicoutbreak and checkhasactiveoutbreak on the script engine
                    game.Scripts.Run(context, "start");
                    h.PlayUntilIdle("the outbreak script", 600);
                    uint scriptActive = h.Call("VarGet", Named("VAR_TEMP_1"));
                    var fromScript = outbreaks.Query(context)!;
                    Assert.Equal(1u, scriptActive);
                    Assert.Equal((Species("SPECIES_WURMPLE"), 4, 3, route101), (fromScript.Species, fromScript.Level, fromScript.DaysLeft, fromScript.Location));
                    game.Scripts.Run(context, "clear");
                    h.PlayUntilIdle("the clear script", 600);
                    uint scriptCleared = h.Call("VarGet", Named("VAR_TEMP_2"));
                    Assert.Equal(0u, scriptCleared);
                    return new { again = again.ToString(), encounterTest = test, wild, nuzleaf, elsewhere, fromScript, scriptActive, scriptCleared };
                }
            }
            throw new InvalidOperationException(feature);
        }
        finally { h.FreeAll(); ScriptRegistry.Reset(); }
    }

    // ---------------------------------------------------------------- VS Seeker

    // Route 102 (map.json): Calvin, local id 2, at (33, 14) facing down; Rick (25, 15), Tiana (8, 7), Allen (19, 4)
    private static object VerifyVsSeekerApi(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var v = StartVsSeeker(game, binding, context, output);
        var h = v.H;
        var seeker = game.Rematches;
        var objects = game.Layout.Struct("ObjectEvent");
        uint offset = h.Named("MAP_OFFSET");
        try
        {
            h.Warp("MAP_ROUTE102", 33, 15);
            uint calvin = h.Call("GetObjectEventIdByPosition", 33 + offset, 14 + offset, 0);
            uint Movement() => objects.Access("movementType").ReadUInt(h.Address("gObjectEvents") + calvin * (uint)objects.Size);
            VsSeekerTrainer Calvin(VsSeekerProbe probe) => probe.Trainers.Single(t => t.Trainer == v.Trainer("TRAINER_CALVIN_1"));
            switch (feature)
            {
                case "vs-seeker/find-eligible-nearby-trainers":
                {
                    // Not charged: the item's first decision, how far the charge has to go; Calvin unfought
                    v.Counter = 50;
                    byte[] Snapshot(string symbol, int size) => [.. Enumerable.Range(0, size).Select(i => Memory.Read8(h.Address(symbol) + (uint)i))];
                    byte[] text = Snapshot("gStringVar1", 16), rng = Snapshot("gRngValue", 8);
                    uint[] rematches = v.Rematches(100);
                    uint tasks() => (uint)Enumerable.Range(0, 16).Count(i => Memory.Read8(h.Address("gTasks") + (uint)(i * game.Layout.Struct("Task").Size) + (uint)game.Layout.Struct("Task")["isActive"].Offset) != 0);
                    uint tasksBefore = tasks(), movementBefore = Movement();
                    var notCharged = seeker.Probe(context);
                    Assert.Equal(VsSeekerUse.NotCharged, notCharged.Use);
                    Assert.Equal(50, notCharged.StepsRemaining);
                    Assert.False(Calvin(notCharged).Fought);
                    Assert.True(Calvin(notCharged).Visible);
                    Assert.Equal(calvin, Calvin(notCharged).ObjectEventId);
                    // No side effect: the item's "steps left" text, the RNG, the save's rematches, the charge, movements, tasks, the signal
                    Assert.Equal(text, Snapshot("gStringVar1", 16));
                    Assert.Equal(rng, Snapshot("gRngValue", 8));
                    Assert.Equal(rematches, v.Rematches(100));
                    Assert.Equal(50u, v.Counter);
                    Assert.Equal(movementBefore, Movement());
                    Assert.Equal(tasksBefore, tasks());
                    Assert.False(v.Signal);
                    // Charged, Calvin fought with one progress flag: he is eligible for his second team
                    v.Counter = VsSeekerRechargeSteps;
                    v.Fought("TRAINER_CALVIN_1");
                    h.Call("FlagSet", h.Named("FLAG_VISITED_LAVARIDGE_TOWN"));
                    var ready = seeker.Probe(context);
                    Assert.Equal(VsSeekerUse.CanUse, ready.Use);
                    Assert.True(Calvin(ready).Fought);
                    Assert.Equal(v.Trainer("TRAINER_CALVIN_2"), Calvin(ready).RematchTrainer);
                    Assert.Equal(seeker.RematchTrainerFor(context, v.Trainer("TRAINER_CALVIN_1")), Calvin(ready).RematchTrainer);
                    var others = ready.Trainers.Where(t => t.Trainer != v.Trainer("TRAINER_CALVIN_1")).ToArray();
                    Assert.All(others, t => Assert.False(t.Fought));
                    // Out of reach (the player far west on Route 102): Calvin is listed but not visible; the decision follows what is in reach
                    h.Warp("MAP_ROUTE102", 9, 9);
                    var far = seeker.Probe(context);
                    Assert.False(Calvin(far).Visible);
                    bool fightableInReach = far.Trainers.Any(t => t.Visible && (!t.Fought || t.RematchTrainer != 0));
                    Assert.Equal(fightableInReach ? VsSeekerUse.CanUse : VsSeekerUse.NoTrainersInRange, far.Use);
                    // A use in progress owns the gathered state: the probe refuses instead of disturbing it
                    h.Warp("MAP_ROUTE102", 31, 16); // in range, out of Calvin's sight and not facing him (the item's messages take A presses)
                    var use = seeker.Use();
                    VsSeekerUse busy = VsSeekerUse.Failed;
                    for (int i = 0; i < 600 && busy != VsSeekerUse.Busy; i++) { h.Frame(); busy = seeker.Probe(context).Use; }
                    Assert.Equal(VsSeekerUse.Busy, busy);
                    h.PlayUntilIdle("the VS Seeker", 6000);
                    return new { notCharged, ready, far, fightableInReach, busy = busy.ToString(), useState = use.State.ToString(), sideEffectsChecked = new[] { "gStringVar1", "gRngValue", "trainerRematches", "charge", "movementType", "tasks", "signal flag" } };
                }
                case "vs-seeker/signal-ready-trainers":
                {
                    VsSeekerRequest Use()
                    {
                        var request = seeker.Use();
                        for (int i = 0; i < 4; i++) h.Frame();
                        h.PlayUntilIdle("the VS Seeker", 6000);
                        for (int i = 0; i < 8 && !request.Finished; i++) h.Frame();
                        Assert.True(request.Finished, "the request did not finish");
                        return request;
                    }
                    h.Warp("MAP_ROUTE102", 31, 16); // in range, out of Calvin's sight and not facing him (the item's messages take A presses)
                    // Only unfought trainers in reach: they answer with "!", no signal, the charge spent
                    v.Counter = VsSeekerRechargeSteps;
                    var unfought = Use();
                    Assert.Equal(VsSeekerRequestState.UnfoughtOnly, unfought.State);
                    Assert.False(v.Signal);
                    Assert.Equal(0u, v.Counter & 0xFF);
                    // Not charged: the item's own message, nothing signalled
                    var empty = Use();
                    Assert.Equal(VsSeekerRequestState.NotCharged, empty.State);
                    // Calvin fought with a rematch available: the signal, his entry, his response movement
                    v.Fought("TRAINER_CALVIN_1");
                    h.Call("FlagSet", h.Named("FLAG_VISITED_LAVARIDGE_TOWN"));
                    v.Counter = VsSeekerRechargeSteps;
                    uint movementBefore = Movement();
                    var ready = Use();
                    uint movementAfter = Movement(), entry = v.Rematch(RematchCalvin);
                    Assert.Equal(VsSeekerRequestState.RematchesFound, ready.State);
                    Assert.True(seeker.SignalActive(context));
                    Assert.NotEqual(0u, entry);
                    Assert.NotEqual(movementBefore, movementAfter);
                    Assert.Equal(1u, h.Call("ShouldTryRematchBattleForTrainerId", v.Trainer("TRAINER_CALVIN_1")));
                    Assert.Equal(seeker.RematchTrainerFor(context, v.Trainer("TRAINER_CALVIN_1")), h.Call("GetRematchTrainerId", v.Trainer("TRAINER_CALVIN_1")));
                    // EndSignal: as a map change, the signal and the ready entries end
                    seeker.EndSignal(context);
                    bool signalAfterEnd = seeker.SignalActive(context);
                    uint entryAfterEnd = v.Rematch(RematchCalvin);
                    Assert.False(signalAfterEnd);
                    Assert.Equal(0u, entryAfterEnd);
                    // Indoors (not one of the item's indoor exceptions) the use is refused before anything runs
                    h.Warp("MAP_OLDALE_TOWN_POKEMON_CENTER_1F", 7, 6);
                    var indoors = seeker.Use();
                    for (int i = 0; i < 8 && !indoors.Finished; i++) h.Frame();
                    Assert.Equal(VsSeekerRequestState.Rejected, indoors.State);
                    Assert.Equal("INVALID_LOCATION", indoors.Rejection);
                    return new { unfought = unfought.State.ToString(), notCharged = empty.State.ToString(), ready = ready.State.ToString(), entry, movementBefore, movementAfter, signalAfterEnd, entryAfterEnd, indoors = indoors.Rejection };
                }
            }
            throw new InvalidOperationException(feature);
        }
        finally { h.FreeAll(); }
    }

    // ---------------------------------------------------------------- spots

    // A C# copy of DrawPokemonSpots (src/pokemon_spots.c, with the build's own offset): the expected bytes of a front pic
    private static byte[] DrawSpotsReference(byte[] basePic, SpotPattern pattern, uint personality)
    {
        var pic = (byte[])basePic.Clone();
        int scale = (int)pattern.Scale, size = 8 * scale;
        for (int frame = 0; frame < 2; frame++)
            for (int i = 0; i < pattern.Spots.Count; i++)
            {
                var spot = pattern.Spots[i];
                byte b = (byte)(personality >> (8 * (3 - i)));
                int x = spot.X + (b & 0xF) * scale / 2, y = spot.Y + (b >> 4) * scale / 2;
                if (frame == 0) { x -= size / 2; y -= size / 2; }
                else { x += pattern.Frame2OffsetX - size / 2; y += 64 + pattern.Frame2OffsetY - size / 2; }
                for (int r = 0; r < size; r++)
                    for (int c = 0; c < size; c++)
                    {
                        if (((spot.Rows[r] >> c) & 1) == 0) continue;
                        int col = x + c, row = y + r;
                        if (col < 0 || col >= 64 || row < 0 || row >= 128) continue;
                        int at = col / 8 * 32 + col % 8 / 2 + row / 8 * 32 * 8 + row % 8 * 4;
                        int shift = (col & 1) != 0 ? 4 : 0;
                        int pixel = (pic[at] >> shift) & 0xF;
                        if (pixel >= pattern.FirstColor && pixel <= pattern.LastColor) pic[at] = (byte)(pic[at] + (pattern.ColorAdjust << shift));
                    }
            }
        return pic;
    }

    private static SpotPattern ReadSpindaPattern(ExpansionGame game)
    {
        var template = game.Layout.Descriptor.Struct("MonSpotTemplate");
        var spot = game.Layout.Descriptor.Struct("MonSpot");
        uint at = game.Symbols.Address("gSpindaSpotTemplate");
        uint Read(string f) => template.Access(f).ReadUInt(at);
        uint spots = Read("spots");
        var shapes = new List<SpotShape>();
        for (uint i = 0; i < Read("count"); i++)
        {
            uint s = spots + i * (uint)spot.Size;
            uint image = Memory.Read32(s + (uint)spot["image"].Offset);
            shapes.Add(new(Memory.Read8(s + (uint)spot["x"].Offset), Memory.Read8(s + (uint)spot["y"].Offset),
                [.. Enumerable.Range(0, 16).Select(r => (Memory.Read32(image + (uint)(r / 2 * 4)) >> (r % 2 * 16)) & 0xFFFF)]));
        }
        Assert.Equal(2u, Read("scale")); // SCALE_2: 16-pixel spots
        return new(SpotScale.Sixteen, shapes, (sbyte)Read("xOffsetFrame2"), (sbyte)Read("yOffsetFrame2"), (byte)Read("firstColor"), (byte)Read("lastColor"), (byte)Read("colorAdjust"));
    }

    private static object VerifySpotPatterns(ExpansionGame game, ExpansionGame other, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var spots = game.SpotPatterns;
        uint Species(string name) => (uint)game.Ids.Species[name];
        uint spinda = Species("SPECIES_SPINDA"), bulbasaur = Species("SPECIES_BULBASAUR"), ivysaur = Species("SPECIES_IVYSAUR"), smeargle = Species("SPECIES_SMEARGLE");
        uint[] Square(int size) => [.. Enumerable.Range(0, size).Select(_ => size == 32 ? uint.MaxValue : (1u << size) - 1)];
        var custom = new SpotPattern(SpotScale.ThirtyTwo,
            [new(20, 20, Square(32)), new(40, 36, [.. Enumerable.Range(0, 32).Select(r => r % 2 == 0 ? 0xAAAAAAAAu : 0x55555555u)])], 2, -1, 1, 3, 5);
        var eight = new SpotPattern(SpotScale.Eight, [new(30, 30, Square(8))], 0, 0, 1, 14, 1);
        SpotPattern spindaPattern = null!, otherPattern = null!;
        var refusals = new List<string>();
        var w = StartWorld(game, binding, context, output, "spots", scripts: false, _ =>
        {
            void Refused(string what, Action action) { try { action(); } catch (ArgumentException) { refusals.Add(what); return; } throw new InvalidOperationException(what + " was accepted"); }
            Refused("five spots", () => spots.Register(ivysaur, custom with { Spots = [.. Enumerable.Repeat(custom.Spots[0], 5)] }));
            Refused("scale 3", () => spots.Register(ivysaur, custom with { Scale = (SpotScale)3 }));
            Refused("31 rows for 32-pixel spots", () => spots.Register(ivysaur, custom with { Spots = [new(0, 0, Square(32)[..31])] }));
            Refused("colour band past 15", () => spots.Register(ivysaur, custom with { LastColor = 12, ColorAdjust = 4 }));
            Refused("row wider than the spot", () => spots.Register(ivysaur, eight with { Spots = [new(0, 0, [.. Enumerable.Repeat(0x1FFu, 8)])] }));
            if (feature == "spots/custom-spot-shapes-and-positions")
            {
                spots.Register(spinda, custom);
                spots.Register(smeargle, eight);
            }
            else
            {
                spindaPattern = ReadSpindaPattern(game);
                otherPattern = spindaPattern with { FirstColor = 1, LastColor = 2, ColorAdjust = 6 };
                spots.Register(bulbasaur, spindaPattern);
                ModManager.SetIndex(other.Mod.Manifest.Id, 0); // a second mod for the same species, above the first: it wins
                other.SpotPatterns.Register(bulbasaur, otherPattern);
                spots.Remove(spinda);
            }
        });
        var h = w.H;
        // The undecorated pic: the same load with the spot drawing skipped (a fixture wrap; one on the selection would sit inside
        // the SDK's, which answers without calling it)
        bool bare = false;
        game.Functions.Wrap("DrawPokemonSpotsBothFrames", (c, next) => { if (!bare) next(); });
        int size = (int)(h.Named("MON_PIC_SIZE") * h.Named("MAX_MON_PIC_FRAMES"));
        uint dest = h.Allocate(size, "pic");
        byte[] Load(uint species, uint personality, bool withoutSpots = false, bool front = true)
        {
            for (int i = 0; i < size; i++) Memory.Write8(dest + (uint)i, 0);
            bare = withoutSpots;
            h.Call("LoadSpecialPokePic", dest, species, personality, front ? 1u : 0);
            bare = false;
            return [.. Enumerable.Range(0, size).Select(i => Memory.Read8(dest + (uint)i))];
        }
        int Changed(byte[] a, byte[] b) => a.Zip(b).Count(p => p.First != p.Second);
        // A pic against the reference, with where it first differs (the drawn pixels, the base ones, how many bytes each side changed)
        void SamePic(byte[] expected, byte[] drawn, byte[] basePic, string what)
        {
            int first = -1;
            for (int i = 0; i < expected.Length && first < 0; i++) if (expected[i] != drawn[i]) first = i;
            Assert.True(first < 0, first < 0 ? "" : $"{what}: byte {first} (tile {first / 32}, x {first / 32 % 8 * 8 + first % 32 % 4 * 2}, y {first / 256 * 8 + first % 32 / 4}) base {basePic[first]:X2} drawn {drawn[first]:X2} expected {expected[first]:X2}; {Changed(expected, drawn)} bytes differ, the game changed {Changed(basePic, drawn)}, the reference {Changed(basePic, expected)}");
        }
        try
        {
            if (feature == "spots/custom-spot-shapes-and-positions")
            {
                var personalities = new uint[] { 0x12345678, 0, 0xFFFFFFFF, 0x87654321 };
                var results = new List<object>();
                foreach (uint p in personalities)
                {
                    byte[] basePic = Load(spinda, p, withoutSpots: true), drawn = Load(spinda, p);
                    SamePic(DrawSpotsReference(basePic, custom, p), drawn, basePic, $"Spinda 0x{p:X8}");
                    results.Add(new { personality = $"0x{p:X8}", bytesChanged = Changed(basePic, drawn) });
                }
                Assert.NotEqual(Load(spinda, 0), Load(spinda, 0xFFFFFFFF)); // the personality moves the spots
                Assert.Equal(Load(spinda, 0x12345678, withoutSpots: true, front: false), Load(spinda, 0x12345678, front: false)); // back pic: no spots
                // 8-pixel spots move with the personality (upstream they never move)
                Assert.True(spots.HasSpots(context, smeargle), "Smeargle has no spots selected");
                byte[] e0 = Load(smeargle, 0), eF = Load(smeargle, 0x0F000000), eBase = Load(smeargle, 0, withoutSpots: true);
                SamePic(DrawSpotsReference(eBase, eight, 0), e0, eBase, "Smeargle 0");
                SamePic(DrawSpotsReference(eBase, eight, 0x0F000000), eF, eBase, "Smeargle 0x0F000000");
                Assert.NotEqual(e0, eF);
                Assert.True(spots.HasSpots(context, spinda) && spots.HasSpots(context, smeargle));
                return new { spinda = results, eightPixel = new { changedAt0 = Changed(eBase, e0), changedAt0x0F000000 = Changed(eBase, eF), differ = true }, refusals };
            }
            else
            {
                // Bulbasaur carries Spinda's pattern shape with the second mod's colours (it is above the first in the list); Ivysaur has none
                Assert.True(spots.HasSpots(context, bulbasaur));
                Assert.False(spots.HasSpots(context, ivysaur));
                var results = new List<object>();
                foreach (uint p in new uint[] { 0x12345678, 0xA5A5A5A5 })
                {
                    byte[] basePic = Load(bulbasaur, p, withoutSpots: true), drawn = Load(bulbasaur, p);
                    Assert.Equal(DrawSpotsReference(basePic, otherPattern, p), drawn);
                    Assert.NotEqual(DrawSpotsReference(basePic, spindaPattern, p), drawn);
                    results.Add(new { personality = $"0x{p:X8}", bytesChanged = Changed(basePic, drawn) });
                }
                Assert.Equal(Load(ivysaur, 0x12345678, withoutSpots: true), Load(ivysaur, 0x12345678));
                // Spinda without its spots
                Assert.False(spots.HasSpots(context, spinda));
                Assert.Equal(Load(spinda, 0x12345678, withoutSpots: true), Load(spinda, 0x12345678));
                // Calling the drawing without asking first doesn't draw through a NULL pattern
                h.Call("DrawPokemonSpotsBothFrames", 0x12345678, ivysaur, dest);
                return new { bulbasaur = results, ivysaurUnchanged = true, spindaRemoved = true, drawWithoutPattern = "returned", winner = "native-proof-b (priority 5)", refusals };
            }
        }
        finally { h.FreeAll(); }
    }

    // ---------------------------------------------------------------- overworld encounters: detection and movement limits

    private static object VerifyOweDetectionLimits(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var owe = game.OverworldEncounters;
        uint zigzagoon = (uint)game.Ids.Species["SPECIES_ZIGZAGOON"], poochyena = (uint)game.Ids.Species["SPECIES_POOCHYENA"];
        var route101 = game.Ids.Maps["MAP_ROUTE101"];
        var keen = new OverworldEncounterBehavior("MOVEMENT_TYPE_CHASE_PLAYER_OWE", 8, 1, 9, OverworldEncounterSpeed.Normal, OverworldEncounterSpeed.Fast, OverworldEncounterReturn.Never);
        var row3 = new OverworldEncounterBehavior("MOVEMENT_TYPE_WATCH_PLAYER_OWE", 2, 5, 3, OverworldEncounterSpeed.Slow, OverworldEncounterSpeed.Slow, OverworldEncounterReturn.PlayerCantBeSeen);
        var refusals = new List<string>();
        var w = StartWorld(game, binding, context, output, "owe-limits", scripts: false, _ =>
        {
            owe.Configure(OverworldEncounterRestriction.RestrictMetatile, true);
            owe.Configure(OverworldEncounterRestriction.RestrictMap, true);
            owe.Configure(OverworldEncounterRestriction.UnrestrictSight, true);
            owe.DeclareManual(route101, new(210, zigzagoon, 5, new(8, 8)) { MovementType = MovementWanderOwe, Elevation = 3 });
            owe.DeclareManual(route101, new(211, poochyena, 5, new(4, 8)) { MovementType = MovementChaseOwe, Elevation = 3 });
            owe.SetSpeciesBehavior(poochyena, keen);
            owe.SetBehaviorRow(3, row3); // OWE_WATCH_PLAYER_NORMAL
            void Refused(string what, Action action) { try { action(); } catch (ArgumentException) { refusals.Add(what); return; } throw new InvalidOperationException(what + " was accepted"); }
            Refused("view distance 16", () => owe.SetSpeciesBehavior(zigzagoon, keen with { ViewDistance = 16 }));
            Refused("width 0", () => owe.SetSpeciesBehavior(zigzagoon, keen with { ViewWidth = 0 }));
            Refused("a non-encounter movement type", () => owe.SetSpeciesBehavior(zigzagoon, keen with { MovementType = "MOVEMENT_TYPE_FACE_DOWN" }));
        });
        var h = w.H;
        var view = new OweView(game, context, h);
        uint offset = h.Named("MAP_OFFSET");
        const uint south = 1, north = 2, east = 4; // enum Direction (include/constants/global.h)
        try
        {
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_PSYCHIC");
            h.Warp("MAP_ROUTE101", 8, 12);
            uint zig = h.Call("GetObjectEventIdByLocalId", 210), pooch = h.Call("GetObjectEventIdByLocalId", 211);
            Assert.True(zig < h.Named("OBJECT_EVENTS_COUNT") && pooch < h.Named("OBJECT_EVENTS_COUNT"), "the declared encounters did not load");
            uint Obj(uint slot) => view.Object(slot);
            void Place(uint slot, int x, int y, uint facing)
            {
                h.Call("MoveObjectEventToMapCoords", Obj(slot), (uint)(x + offset), (uint)(y + offset));
                h.Call("ObjectEventTurn", Obj(slot), facing);
            }
            uint Sees(uint slot) => h.Call("CanAwareOWESeePlayer", Obj(slot));
            uint InRange(uint slot) => h.Call("IsPlayerInsideOWEActiveDistance", Obj(slot));
            // The behaviours the game uses: Zigzagoon's own row (OWE_CHASE_PLAYER_SLOW), Poochyena's mod behaviour, row 3 replaced
            var zigBehavior = owe.BehaviorOf(context, zigzagoon, 1);
            var poochBehavior = owe.BehaviorOf(context, poochyena, 1);
            var watchRow = owe.BehaviorOf(context, 0xFFFF, 3);
            Assert.Equal((4, 3, 5), (zigBehavior.ViewDistance, zigBehavior.ViewWidth, zigBehavior.ActiveDistance));
            Assert.Equal(keen, poochBehavior);
            Assert.Equal(row3, watchRow);
            // Sight (the player at (8, 12)), measured on the chasing Poochyena with its mod behaviour: 8 tiles ahead, 1 wide.
            // The wandering Zigzagoon never notices (CanAwareOWESeePlayer is FALSE for the wander type)
            var sight = new Dictionary<string, uint>();
            Place(pooch, 8, 4, south); sight["poochyena 8 ahead"] = Sees(pooch);
            Place(pooch, 8, 3, south); sight["poochyena 9 ahead"] = Sees(pooch);
            Place(pooch, 9, 9, south); sight["poochyena 1 aside (width 1)"] = Sees(pooch);
            Place(pooch, 8, 9, north); sight["poochyena facing away"] = Sees(pooch);
            Place(zig, 8, 9, south); sight["zigzagoon wander type"] = Sees(zig);
            Assert.Equal(1u, sight["poochyena 8 ahead"]);
            Assert.Equal(0u, sight["poochyena 9 ahead"]);
            Assert.Equal(0u, sight["poochyena 1 aside (width 1)"]);
            Assert.Equal(0u, sight["poochyena facing away"]);
            Assert.Equal(0u, sight["zigzagoon wander type"]);
            // Active range (Chebyshev: |dx| and |dy| both within the distance): 9 for Poochyena, 5 for Zigzagoon's row
            var range = new Dictionary<string, uint>();
            Place(pooch, 8, 3, south); range["poochyena 9 away"] = InRange(pooch);
            Place(pooch, 8, 2, south); range["poochyena 10 away"] = InRange(pooch);
            Place(zig, 3, 12, east); range["zigzagoon 5 away"] = InRange(zig);
            Place(zig, 2, 12, east); range["zigzagoon 6 away"] = InRange(zig);
            Assert.Equal(new uint[] { 1, 0, 1, 0 }, range.Values.ToArray());
            // Movement limits: a step from encounter ground onto ground of another kind, and across the map's edge
            uint Behavior(int x, int y) => h.Call("MapGridGetMetatileBehaviorAt", (uint)(x + offset), (uint)(y + offset));
            bool Grass(int x, int y) => (h.Call("MetatileBehavior_IsLandWildEncounter", Behavior(x, y)) & 0xFF) != 0;
            bool Open(int x, int y) => h.Call("MapGridGetCollisionAt", (uint)(x + offset), (uint)(y + offset)) == 0;
            (int X, int Y, uint Dir)? edge = null, inside = null;
            int width = (int)game.Layout.Access("MapLayout", "width").ReadUInt(Memory.Read32(h.Address("gMapHeader") + (uint)game.Layout.Struct("MapHeader")["mapLayout"].Offset));
            for (int y = 1; y < 19 && (edge is null || inside is null); y++)
                for (int x = 1; x < width - 1 && (edge is null || inside is null); x++)
                {
                    if (!Grass(x, y) || !Open(x, y) || (x == 8 && y == 12)) continue;
                    if (edge is null && Open(x, y + 1) && !Grass(x, y + 1) && !(x == 8 && y + 1 == 12)) edge = (x, y, south);
                    if (inside is null && Open(x, y + 1) && Grass(x, y + 1) && !(x == 8 && y + 1 == 12)) inside = (x, y, south);
                }
            Assert.True(edge is not null && inside is not null, "Route 101 has no grass edge to test");
            uint Restricted(uint slot, (int X, int Y, uint Dir) at, uint facing) { Place(slot, at.X, at.Y, facing); return h.Call("CheckRestrictedOWEMovement", Obj(slot), at.Dir); }
            uint metatileEdge = Restricted(zig, edge.Value, north), metatileInside = Restricted(zig, inside.Value, north);
            Assert.Equal(1u, metatileEdge);   // WE_OWE_RESTRICT_METATILE: grass to other ground refused
            Assert.Equal(0u, metatileInside); // grass to grass allowed
            // The map's top edge: a step north from row 0 leaves Route 101
            int topX = Enumerable.Range(1, width - 2).First(x => Open(x, 0) && Open(x, -1));
            Place(zig, topX, 0, north);
            uint acrossMap = h.Call("CheckRestrictedOWEMovement", Obj(zig), north);
            Assert.Equal(1u, acrossMap);
            // WE_OWE_UNRESTRICT_SIGHT: a reacting encounter that sees the player ignores the ground and map limits
            var poochEdge = (edge.Value.X, edge.Value.Y, edge.Value.Dir);
            Place(pooch, poochEdge.X, poochEdge.Y, south);
            uint seesThere = Sees(pooch), unrestricted = h.Call("CheckRestrictedOWEMovement", Obj(pooch), south);
            if (seesThere != 0) Assert.Equal(0u, unrestricted);
            // Speed: Poochyena's active speed (OWE_SPEED_FAST) is the walk it chases with
            Place(pooch, 8, 6, south);
            uint fastSouth = h.Call("GetOWEWalkMovementActionInDirectionWithSpeed", south, h.Named("OWE_SPEED_FAST"));
            var actions = new SortedSet<uint>();
            for (int i = 0; i < 240; i++) { h.Frame(); actions.Add(view.Read(pooch, "movementActionId")); if (view.Read(pooch, "active") == 0) break; }
            Assert.Contains(fastSouth, actions);
            return new
            {
                behaviors = new { zigzagoon = zigBehavior, poochyena = poochBehavior, row3 = watchRow }, sight, range,
                restrictions = new { edge, metatileEdge, inside, metatileInside, topX, acrossMap, unrestrictedSight = new { seesThere, unrestricted } },
                speed = new { fastSouth, actions = actions.ToArray() }, refusals,
                boundary = "Declared encounters placed with MoveObjectEventToMapCoords; the game's own sight, range, restriction and step code",
            };
        }
        finally { h.FreeAll(); }
    }

    // ---------------------------------------------------------------- apricorns

    private static object VerifyApricorns(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var apricorns = game.Apricorns;
        uint red = (uint)game.Ids.Items["ITEM_RED_APRICORN"], pink = (uint)game.Ids.Items["ITEM_PINK_APRICORN"];
        int redTree = 0, pinkTree = 0;
        var refusals = new List<string>();
        var w = StartWorld(game, binding, context, output, "apricorns", scripts: false, _ =>
        {
            redTree = apricorns.Define("red", new(red, 1, 1));
            pinkTree = apricorns.Define("pink", new(pink, 2, 4));
            void Refused(string what, Action action) { try { action(); } catch (ArgumentException) { refusals.Add(what); return; } throw new InvalidOperationException(what + " was accepted"); }
            Refused("minimum 0", () => apricorns.Define("zero", new(red, 0, 1)));
            Refused("maximum below minimum", () => apricorns.Define("inverted", new(red, 3, 2)));
            Refused("no item", () => apricorns.Define("none", new(0, 1, 1)));
        });
        var h = w.H;
        uint Var(string name) => h.Call("VarGet", h.Named(name));
        uint InBag(uint item) => h.Call("CountTotalItemQuantityInBag", item);
        try
        {
            Assert.Equal((1, 2), (redTree, pinkTree));
            switch (feature)
            {
                case "apricorns/define-an-apricorn-tree":
                {
                    var redState = apricorns.Inspect(context, redTree)!;
                    var pinkState = apricorns.Inspect(context, pinkTree)!;
                    Assert.Equal((red, 1, 1, false, true), (redState.Item, redState.Minimum, redState.Maximum, redState.Picked, redState.StateAvailable));
                    Assert.Equal((pink, 2, 4), (pinkState.Item, pinkState.Minimum, pinkState.Maximum));
                    Assert.Null(apricorns.Inspect(context, 3));
                    // The game's accessors, bounded on every ID (upstream indexed gApricornTrees unchecked and read one bit past it)
                    var types = new Dictionary<string, uint>();
                    foreach (uint id in new uint[] { 0, 1, 2, 3, 255, 256, 0xFFFFFFFF })
                        types[$"{id}"] = h.Call("GetApricornTypeByApricornTreeId", id);
                    Assert.Equal(new uint[] { 0, red, pink, 0, 0, 0, 0 }, types.Values.ToArray());
                    uint noTreePicked = h.Call("IsApricornTreePicked", 0) & 0xFF, pastPicked = h.Call("IsApricornTreePicked", 3) & 0xFF;
                    Assert.Equal((1u, 1u), (noTreePicked, pastPicked)); // no tree: nothing to pick
                    return new { trees = new[] { redState, pinkState }, types, noTreePicked, pastPicked, refusals };
                }
                case "apricorns/pick-and-count-apricorns":
                {
                    // Through the tree's own interaction: ApricornTreeScript on a map object with the tree's ID, played with A (YES)
                    h.Warp("MAP_OLDALE_TOWN", 10, 10);
                    var objects = game.Layout.Struct("ObjectEvent");
                    uint slot = Enumerable.Range(0, (int)h.Named("OBJECT_EVENTS_COUNT")).Select(i => (uint)i).First(i =>
                        objects.Access("active").ReadUInt(h.Address("gObjectEvents") + i * (uint)objects.Size) != 0
                        && objects.Access("isPlayer").ReadUInt(h.Address("gObjectEvents") + i * (uint)objects.Size) == 0);
                    uint at = h.Address("gObjectEvents") + slot * (uint)objects.Size;
                    Memory.Write8(objects.Access("trainerRange_berryTreeId").AddressIn(at), (byte)pinkTree);
                    Memory.Write8(h.Address("gSelectedObjectEvent"), (byte)slot);
                    Memory.Write16(h.Address("gSpecialVar_LastTalked"), (ushort)objects.Access("localId").ReadUInt(at));
                    uint before = InBag(pink);
                    int shown = -1;
                    game.Functions.Wrap("ObjectEventInteractionPickApricornTree", (c, next) => { shown = (int)game.Functions.Call(c, "VarGet", h.Named("VAR_0x8005")).Value; next(); }); // the callback's own context
                    h.Call("ScriptContext_SetupScript", h.Address("ApricornTreeScript"));
                    h.PlayUntilIdle("the apricorn tree", 3000);
                    uint after = InBag(pink), given = h.Call("VarGet", h.Named("VAR_0x8006"));
                    Assert.InRange(shown, 2, 4);
                    Assert.Equal((uint)shown, after - before); // the count shown is the count given (upstream rolled them apart)
                    Assert.Equal(1u, given);
                    Assert.True(apricorns.Inspect(context, pinkTree)!.Picked);
                    // Picked: the tree shows no apricorns and gives none
                    h.Call("ObjectEventInteractionGetApricornTreeData");
                    uint afterPickCount = Var("VAR_0x8005");
                    Assert.Equal(0u, afterPickCount);
                    var again = apricorns.Pick(context, pinkTree);
                    Assert.Equal(ApricornPickStatus.AlreadyPicked, again.Status);
                    // The yield over many days: always within 2..4, the maximum reachable (upstream drew 2..3)
                    var counts = new SortedDictionary<int, int>();
                    for (int day = 0; day < 60; day++)
                    {
                        apricorns.ResetDay(context);
                        var picked = apricorns.Pick(context, pinkTree);
                        Assert.Equal(ApricornPickStatus.Picked, picked.Status);
                        counts[picked.Count] = counts.GetValueOrDefault(picked.Count) + 1;
                    }
                    Assert.True(counts.Keys.All(c => c is >= 2 and <= 4) && counts.ContainsKey(4), $"yields {string.Join(",", counts)}");
                    // A full bag: the tree is not marked picked and nothing is added
                    apricorns.ResetDay(context);
                    bool full = true;
                    game.Functions.Wrap("CheckBagHasSpace", (c, next) => { if (full) c.Result = 0; else next(); });
                    uint bagBefore = InBag(red);
                    var bagFull = apricorns.Pick(context, redTree);
                    full = false;
                    Assert.Equal(ApricornPickStatus.BagFull, bagFull.Status);
                    Assert.Equal(bagBefore, InBag(red));
                    Assert.False(apricorns.Inspect(context, redTree)!.Picked);
                    var redPick = apricorns.Pick(context, redTree);
                    Assert.Equal((ApricornPickStatus.Picked, red, 1), (redPick.Status, redPick.Item, redPick.Count));
                    return new { scriptShown = shown, scriptGiven = after - before, afterPickCount, again = again.Status.ToString(), counts, bagFull = bagFull.Status.ToString(), redPick,
                        fixtureBoundary = "the bag-full case answers CheckBagHasSpace with 0 (a fixture wrap) instead of filling a pocket" };
                }
                case "apricorns/remember-a-picked-tree":
                {
                    Assert.Equal(ApricornPickStatus.Picked, apricorns.Pick(context, redTree).Status);
                    Assert.True(apricorns.Inspect(context, redTree)!.Picked);
                    Assert.False(apricorns.Inspect(context, pinkTree)!.Picked);
                    uint state = h.Call("ADMG_GetFeatureState", h.Named("ADMG_FEATURE_STATE_APRICORN_TREES"));
                    Assert.NotEqual(0u, state);
                    byte[] Bits() => [.. Enumerable.Range(0, 32).Select(i => Memory.Read8(state + (uint)i))];
                    byte[] bitsPicked = Bits();
                    Assert.Equal(1 << redTree, bitsPicked[0]);
                    // Saved with the game: the native save transaction keeps it, a later change is undone by reading the save
                    var descriptor = game.Layout.Descriptor;
                    uint worldSize = (uint)descriptor.Struct("SaveBlock1").Size;
                    uint regions = h.Allocate(12, "regions");
                    Memory.Write32(regions, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
                    Memory.Write32(regions + 4, h.Save1);
                    Memory.Write32(regions + 8, worldSize);
                    Assert.Equal(1u, h.Call("ADMG_NativeSaveWrite", regions, 1, 0));
                    Assert.True(apricorns.SetPicked(context, redTree, false));
                    Assert.True(apricorns.SetPicked(context, pinkTree, true));
                    Assert.Equal(1u, h.Call("ADMG_NativeSaveRead", regions, 1));
                    state = h.Call("ADMG_GetFeatureState", h.Named("ADMG_FEATURE_STATE_APRICORN_TREES"));
                    byte[] bitsRestored = Bits();
                    Assert.True(apricorns.Inspect(context, redTree)!.Picked);
                    Assert.False(apricorns.Inspect(context, pinkTree)!.Picked);
                    // IDs without a tree are never written (upstream wrote the bit one past the table)
                    Assert.False(apricorns.SetPicked(context, 0, true));
                    Assert.False(apricorns.SetPicked(context, 3, true));
                    h.Call("SetApricornTreePicked", 3); h.Call("SetApricornTreePicked", 0); h.Call("SetApricornTreePicked", 256);
                    Assert.Equal(bitsRestored, Bits());
                    // A new game starts with every tree unpicked
                    h.Call("ADMG_ResetFeatureState", h.Named("ADMG_FEATURE_STATE_APRICORN_TREES"));
                    state = h.Call("ADMG_GetFeatureState", h.Named("ADMG_FEATURE_STATE_APRICORN_TREES"));
                    bool newGamePicked = apricorns.Inspect(context, redTree)!.Picked;
                    Assert.False(newGamePicked);
                    return new { bitsPicked, bitsRestored, newGamePicked, saved = "ADMG_NativeSaveWrite/ADMG_NativeSaveRead (platform/feature-state apricorn-trees)" };
                }
                case "apricorns/daily-tree-reset":
                {
                    Assert.Equal(ApricornPickStatus.Picked, apricorns.Pick(context, redTree).Status);
                    Assert.Equal(ApricornPickStatus.Picked, apricorns.Pick(context, pinkTree).Status);
                    h.Warp("MAP_ROUTE101", 8, 12);
                    // The game's daily update (clock.c DoDailyEvents, from UpdatePerDay when the day changes)
                    h.Call("DoDailyEvents", 1);
                    bool redAfter = apricorns.Inspect(context, redTree)!.Picked, pinkAfter = apricorns.Inspect(context, pinkTree)!.Picked;
                    Assert.False(redAfter);
                    Assert.False(pinkAfter);
                    // The full path: the clock set, VAR_DAYS behind the clock's day, then the map's time-based events
                    Assert.Equal(ApricornPickStatus.Picked, apricorns.Pick(context, redTree).Status);
                    h.Call("FlagSet", h.Named("FLAG_SYS_CLOCK_SET"));
                    h.Call("RtcCalcLocalTime");
                    int today = (short)Memory.Read16(h.Address("gLocalTime"));
                    h.Call("VarSet", h.Named("VAR_DAYS"), (uint)Math.Max(today - 1, 0));
                    bool canAdvance = today >= 1;
                    h.Call("DoTimeBasedEvents");
                    bool redAfterDayChange = apricorns.Inspect(context, redTree)!.Picked;
                    if (canAdvance) Assert.False(redAfterDayChange);
                    return new { redAfter, pinkAfter, today, canAdvance, redAfterDayChange, varDays = h.Call("VarGet", h.Named("VAR_DAYS")) };
                }
            }
            throw new InvalidOperationException(feature);
        }
        finally { h.FreeAll(); }
    }

    // ---------------------------------------------------------------- npc followers (the story companion)

    // Route 101 (map.json): the Boy, local id 6, at (2, 13) with FLAG_HIDE_ROUTE_101_BOY; the Youngster, local id 1, at (16, 8), flag 0
    private static object VerifyCompanion(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var companion = game.Companion;
        uint gfx = 0;
        var w = StartWorld(game, binding, context, output, "companion", scripts: true, _ =>
        {
            game.Config.ConfigureNamed("FNPC_ENABLE_NPC_FOLLOWERS", "TRUE");
            game.FeatureBindings.Configure("FNPC_FLAG_PARTNER_WILD_BATTLES", true); // a reserved flag decides partner wild battles
            gfx = game.Layout.Descriptor.TryGetNamedValue("OBJ_EVENT_GFX_MAY_NORMAL", out long may) ? (uint)may : 0;
            if (gfx == 0) gfx = 5;
            var scripts = game.Scripts;
            scripts.Define("talk", s => s.Lock().SetVar("VAR_TEMP_1", 0x1234).Release().End());
            scripts.Define("create", s => s.CreateFollowerNpc((int)gfx, (int)CompanionAbilities.AllLand, "talk").End());
            scripts.Define("assign", s => s.SetFollowerNpc(6, (int)(CompanionAbilities.AllLand | CompanionAbilities.Surf), "talk").SetVar("VAR_TEMP_3", 1).End());
            scripts.Define("assign-no-flag", s => s.SetFollowerNpc(1, (int)CompanionAbilities.AllLand).SetVar("VAR_TEMP_3", 2).End());
            scripts.Define("hide", s => s.HideFollowerNpc(2).End());
            scripts.Define("check", s => s.CheckFollowerNpc().CopyVar("VAR_TEMP_2", "VAR_RESULT").End());
            scripts.Define("face", s => s.FaceFollowerNpc().End());
            int follower = game.Layout.Descriptor.TryGetNamedValue("OBJ_EVENT_ID_NPC_FOLLOWER", out long f) ? (int)f : throw new InvalidDataException();
            int walkLeft = game.Layout.Descriptor.TryGetNamedValue("MOVEMENT_ACTION_WALK_NORMAL_LEFT", out long l) ? (int)l : throw new InvalidDataException();
            scripts.Define("walk-left", s => s.ApplyMovement(follower, [walkLeft]).WaitMovement(follower).End());
            scripts.Define("partner", s => s.ChangeFollowerBattler(1).End());
            scripts.Define("destroy", s => s.DestroyFollowerNpc().End());
        });
        var h = w.H;
        uint Var(string name) => h.Call("VarGet", h.Named(name));
        var objects = game.Layout.Struct("ObjectEvent");
        uint Obj(uint id) => h.Address("gObjectEvents") + id * (uint)objects.Size;
        (int X, int Y) Coords(uint id) => ((short)Memory.Read16(Obj(id) + (uint)objects["currentCoords"].Offset), (short)Memory.Read16(Obj(id) + (uint)objects["currentCoords"].Offset + 2));
        uint Player() => Memory.Read8(h.Address("gPlayerAvatar") + (uint)game.Layout.Struct("PlayerAvatar")["objectEventId"].Offset);
        uint Facing(uint id) => objects.Access("facingDirection").ReadUInt(Obj(id));
        void Run(string script, string what) { game.Scripts.Run(context, script); h.PlayUntilIdle(what, 3000); }
        // One step: the key held only until the player starts moving (held longer, a second step begins), then played to the end
        void Step(ushort key, string what)
        {
            var before = Coords(Player());
            for (int i = 0; i < 30 && Coords(Player()) == before; i++) h.Frame(key);
            for (int i = 0; i < 16; i++) h.Frame(); // the step and the companion's step behind it finish
            h.PlayUntilIdle(what, 600);
        }
        try
        {
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_PSYCHIC");
            h.Warp("MAP_ROUTE101", 8, 12);
            Assert.True(companion.IsAvailable(context));
            Assert.Null(companion.Current(context));
            Run("create", "createfollowernpc");
            var created = companion.Current(context)!;
            Assert.Equal(gfx, created.GraphicsId);
            Assert.Equal(CompanionAbilities.AllLand, created.Abilities & CompanionAbilities.All);
            Assert.Equal(h.Named("OBJ_EVENT_ID_NPC_FOLLOWER"), objects.Access("localId").ReadUInt(Obj(created.ObjectEventId)));
            Assert.Equal(game.Scripts.AddressOf("talk"), created.Dialogue);
            switch (feature)
            {
                case "npc-followers/assign-hide-or-dismiss-a-companion":
                {
                    Run("check", "checkfollowernpc");
                    uint checkWith = Var("VAR_TEMP_2");
                    Assert.Equal(1u, checkWith);
                    // Hide: the companion walks into the player and is hidden; it comes back on the player's next step
                    Run("hide", "hidefollowernpc");
                    bool hidden = companion.Current(context)!.Hidden;
                    Assert.True(hidden);
                    Step(FrameHarness.Down, "a step");
                    bool backAfterStep = !companion.Current(context)!.Hidden;
                    // Dismiss
                    Run("destroy", "destroyfollowernpc");
                    Assert.Null(companion.Current(context));
                    Assert.Equal(0u, objects.Access("active").ReadUInt(Obj(created.ObjectEventId)) != 0 && objects.Access("localId").ReadUInt(Obj(created.ObjectEventId)) == h.Named("OBJ_EVENT_ID_NPC_FOLLOWER") ? 1u : 0u);
                    Run("check", "checkfollowernpc");
                    uint checkWithout = Var("VAR_TEMP_2");
                    Assert.Equal(0u, checkWithout);
                    // Assign a map NPC with an event flag (Route 101's boy): he leaves the map and follows from his tile
                    h.Call("FlagClear", h.Named("FLAG_HIDE_ROUTE_101_BOY"));
                    h.Warp("MAP_ROUTE101", 3, 13);
                    uint boy = h.Call("GetObjectEventIdByLocalId", 6);
                    var boyAt = Coords(boy);
                    Run("assign", "setfollowernpc");
                    var assigned = companion.Current(context)!;
                    Assert.Equal(1u, Var("VAR_TEMP_3"));
                    Assert.Equal(h.Named("FLAG_HIDE_ROUTE_101_BOY"), assigned.EventFlag);
                    Assert.Equal(1u, h.Call("FlagGet", h.Named("FLAG_HIDE_ROUTE_101_BOY")) & 0xFF);
                    Assert.Equal(CompanionAbilities.AllLand | CompanionAbilities.Surf, assigned.Abilities & CompanionAbilities.All);
                    Assert.Equal(boyAt, Coords(assigned.ObjectEventId));
                    // An NPC without an event flag cannot become a companion: setfollowernpc stops the script at the command (its
                    // SetVar never runs) and nothing follows
                    companion.Dismiss(context);
                    Run("assign-no-flag", "setfollowernpc without a flag");
                    var noFlag = companion.Current(context);
                    uint afterNoFlag = Var("VAR_TEMP_3");
                    Assert.Equal(1u, afterNoFlag);
                    Assert.Null(noFlag);
                    return new { created, checkWith, hidden, backAfterStep, checkWithout, assigned, boyAt, noFlagCompanion = noFlag is null ? "none" : "created" };
                }
                case "npc-followers/follow-across-movement-and-map-changes":
                {
                    var steps = new List<object>();
                    for (int s = 0; s < 3; s++)
                    {
                        var playerBefore = Coords(Player());
                        Step(FrameHarness.Left, "a step");
                        var follower = companion.Current(context)!;
                        var at = Coords(follower.ObjectEventId);
                        steps.Add(new { playerBefore, player = Coords(Player()), follower = at });
                        Assert.Equal(playerBefore, at); // the companion takes the player's last tile
                    }
                    // A warp: the companion is created again on the new map, next to the player
                    h.Warp("MAP_OLDALE_TOWN", 10, 10);
                    Step(FrameHarness.Down, "a step in Oldale");
                    var afterWarp = companion.Current(context)!;
                    Assert.Equal(h.Named("OBJ_EVENT_ID_NPC_FOLLOWER"), objects.Access("localId").ReadUInt(Obj(afterWarp.ObjectEventId)));
                    var p = Coords(Player()); var f = Coords(afterWarp.ObjectEventId);
                    Assert.True(Math.Abs(p.X - f.X) + Math.Abs(p.Y - f.Y) <= 1, $"after the warp: player {p}, companion {f}");
                    // Abilities gate the player's field moves: without Surf the Surf prompt is refused, with it allowed
                    uint surfFlag = h.Named("FOLLOWER_NPC_FLAG_CAN_SURF");
                    uint canSurfWithout = h.Call("CheckFollowerNPCFlag", surfFlag);
                    h.Call("SetFollowerNPCData", h.Named("FNPC_DATA_FOLLOWER_FLAGS"), (uint)(CompanionAbilities.AllLand | CompanionAbilities.Surf));
                    uint canSurfWith = h.Call("CheckFollowerNPCFlag", surfFlag);
                    Assert.Equal((0u, 1u), (canSurfWithout, canSurfWith));
                    // Saved with the game and restored: the record persists through the native save transaction
                    var descriptor = game.Layout.Descriptor;
                    uint regions = h.Allocate(12, "regions");
                    Memory.Write32(regions, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
                    Memory.Write32(regions + 4, h.Save1);
                    Memory.Write32(regions + 8, (uint)descriptor.Struct("SaveBlock1").Size);
                    Assert.Equal(1u, h.Call("ADMG_NativeSaveWrite", regions, 1, 0));
                    h.Call("SetFollowerNPCData", h.Named("FNPC_DATA_GFX_ID"), 1);
                    Assert.Equal(1u, h.Call("ADMG_NativeSaveRead", regions, 1));
                    h.Warp("MAP_ROUTE101", 8, 12);
                    var restored = companion.Current(context)!;
                    Assert.Equal(gfx, restored.GraphicsId);
                    return new { steps, afterWarp, canSurfWithout, canSurfWith, restored };
                }
                case "npc-followers/follower-dialogue-and-scripts":
                {
                    // Talking to the companion runs its stored script (field_control_avatar.c GetInteractedObjectEventScript). A created
                    // companion starts on the player's tile; one step brings it out behind the player.
                    Step(FrameHarness.Left, "a step");
                    var player = Coords(Player()); var follower = Coords(created.ObjectEventId);
                    Assert.NotEqual(player, follower);
                    uint toward = follower.X < player.X ? 3u : follower.X > player.X ? 4u : follower.Y < player.Y ? 2u : 1u; // DIR_WEST/EAST/NORTH/SOUTH
                    // The player passes through the companion (FollowerNPC_IsCollisionExempt), so a held key walks onto it: turn in place
                    h.Call("ObjectEventTurn", Obj(Player()), toward);
                    for (int i = 0; i < 4; i++) h.Frame();
                    h.Until(h.Idle, "facing the companion", 120);
                    h.Frame(FrameHarness.A);
                    h.PlayUntilIdle("talking to the companion", 1200);
                    uint talked = Var("VAR_TEMP_1");
                    Assert.Equal(0x1234u, talked);
                    // facefollowernpc: the player and the companion face each other
                    Step(FrameHarness.Up, "a step");
                    Run("face", "facefollowernpc");
                    uint playerFacing = Facing(Player()), followerFacing = Facing(companion.Current(context)!.ObjectEventId);
                    var pc = Coords(Player()); var fc = Coords(companion.Current(context)!.ObjectEventId);
                    uint expected = fc.X < pc.X ? 3u : fc.X > pc.X ? 4u : fc.Y < pc.Y ? 2u : 1u;
                    uint opposite = expected switch { 1 => 2u, 2 => 1u, 3 => 4u, _ => 3u };
                    Assert.Equal((expected, opposite), (playerFacing, followerFacing));
                    // A script moves the companion by its object ID (OBJ_EVENT_ID_NPC_FOLLOWER)
                    var beforeWalk = Coords(companion.Current(context)!.ObjectEventId);
                    Run("walk-left", "applymovement to the companion");
                    var afterWalk = Coords(companion.Current(context)!.ObjectEventId);
                    Assert.Equal((beforeWalk.X - 1, beforeWalk.Y), afterWalk);
                    Run("check", "checkfollowernpc");
                    Assert.Equal(1u, Var("VAR_TEMP_2"));
                    return new { talked, playerFacing, followerFacing, beforeWalk, afterWalk, dialogue = created.Dialogue };
                }
                case "npc-followers/companion-as-a-battle-partner":
                {
                    Run("partner", "changefollowerbattler");
                    var partnered = companion.Current(context)!;
                    Assert.Equal(1u, partnered.BattlePartner);
                    Assert.True(companion.IsBattlePartner(1));
                    Assert.False(companion.IsBattlePartner(h.Named("PARTNER_COUNT")));
                    Assert.Equal(1u, h.Call("FollowerNPCIsBattlePartner"));
                    // A trainer battle with the companion: the game makes it a multi battle with the partner's team beside the player's
                    h.GiveMon("SPECIES_PIKACHU", 30, "MOVE_TACKLE");
                    h.GiveMon("SPECIES_ZIGZAGOON", 30, "MOVE_TACKLE");
                    h.GiveMon("SPECIES_WURMPLE", 30, "MOVE_TACKLE");
                    // The battle type the game's own follower trainer battle sets (battle_setup.c) before it prepares the parties
                    uint battleType = h.Address("gBattleTypeFlags"), typeBefore = Memory.Read32(battleType);
                    Memory.Write32(battleType, h.Named("BATTLE_TYPE_MULTI") | h.Named("BATTLE_TYPE_INGAME_PARTNER") | h.Named("BATTLE_TYPE_DOUBLE") | h.Named("BATTLE_TYPE_TRAINER"));
                    uint halfTeams = h.Call("AreMultiPartiesHalfTeams");
                    h.Call("PrepareForFollowerNPCBattle");
                    uint prepared = Memory.Read16(h.Address("gPartnerTrainerId"));
                    uint playerCount = h.Call("CalculatePlayerPartyCount");
                    h.Call("RestorePartyAfterFollowerNPCBattle");
                    Memory.Write32(battleType, typeBefore);
                    uint restoredCount = h.Call("CalculatePlayerPartyCount");
                    Assert.Equal(h.Named("MAX_TRAINERS_COUNT") + 1, prepared); // TRAINER_PARTNER(PARTNER_STEVEN)
                    // Half teams (the first three eligible) unless the game allows full multi teams (B_MULTI_HALF_TEAMS off and neither
                    // opponent row asks for half), as AreMultiPartiesHalfTeams decides for this battle type
                    Assert.Equal(halfTeams != 0 ? 3u : 4u, playerCount);
                    Assert.Equal(4u, restoredCount);
                    // A wild battle with the partner-wild-battle flag: a double multi battle with the partner
                    ushort wildSlot = game.Config.SlotOf("FNPC_FLAG_PARTNER_WILD_BATTLES");
                    game.Flags.Set(context, wildSlot);
                    uint wildPartner = h.Call("IsNPCFollowerWildBattle");
                    game.Flags.Clear(context, wildSlot);
                    uint wildWithout = h.Call("IsNPCFollowerWildBattle");
                    Assert.Equal((1u, 0u), (wildPartner, wildWithout));
                    // A partner ID past the table: the record keeps it full-width (follower_npc.c NPCFollowerDataValueValid), the SDK reports
                    // it is no battle partner, and the field battle start refuses it before any party is prepared
                    // (battle_setup.c ADMG_TrySelectFieldBattlePartner, static: not called here)
                    h.Call("SetFollowerNPCData", h.Named("FNPC_DATA_BATTLE_PARTNER"), h.Named("PARTNER_COUNT"));
                    uint stored = companion.Current(context)!.BattlePartner;
                    Assert.Equal(h.Named("PARTNER_COUNT"), stored);
                    Assert.False(companion.IsBattlePartner(stored));
                    return new { partnered, prepared, halfTeams, playerCount, restoredCount, wildPartner, wildWithout, pastTablePartner = stored,
                        boundary = "party preparation and restore through the game's own functions; the battle itself is not fought" };
                }
            }
            throw new InvalidOperationException(feature);
        }
        finally { h.FreeAll(); ScriptRegistry.Reset(); }
    }
}
