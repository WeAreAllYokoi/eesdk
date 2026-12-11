using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.Modding.Registry;
using LibRecomp;
using LibRecomp.Mods;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class TimeEncounterTests
{
    // times: the TIME_* values, morning to night. Distinct numbers tell them apart; composing a table needs the build's own
    // 0-3, which index each header's encounterTypes array.
    private static (SdkLayout Layout, SyntheticGame Native) Fixture(string fixture, uint[] times)
    {
        string[] names = ["ADMG_GetWildEncounterHeaderCount", "ADMG_FindWildEncounterHeader", "GetCurrentMapWildMonHeaderId", "ADMG_GetEffectiveEncounterTime", "ADMG_GetEffectiveEncounterInfo", "ADMG_GetWildEncounterSlotCount", "ADMG_GetTimeEncounterFallback", "ADMG_GenerateEffectiveEncounter", "Overworld_SendKeysToLinkIsRunning", "CB2_Overworld", "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["ids"]!["encounterTimes"] = new JsonObject { ["source"] = "enum:TimeOfDay", ["names"] = new JsonObject {
                ["TIME_MORNING"] = times[0], ["TIME_DAY"] = times[1], ["TIME_EVENING"] = times[2], ["TIME_NIGHT"] = times[3] } };
            root["ids"]!["wildEncounterAreas"] = new JsonObject { ["source"] = "enum:WildPokemonArea", ["names"] = new JsonObject {
                ["WILD_AREA_LAND"] = 11, ["WILD_AREA_WATER"] = 22, ["WILD_AREA_ROCKS"] = 33, ["WILD_AREA_FISHING"] = 44, ["WILD_AREA_HIDDEN"] = 55 } };
            // Build 46 also measures these as constants, which named lookups read first
            foreach (var (name, value) in new[] { ("TIME_MORNING", times[0]), ("TIME_DAY", times[1]), ("TIME_EVENING", times[2]), ("TIME_NIGHT", times[3]),
                ("WILD_AREA_LAND", 11u), ("WILD_AREA_WATER", 22u), ("WILD_AREA_ROCKS", 33u), ("WILD_AREA_FISHING", 44u), ("WILD_AREA_HIDDEN", 55u) })
                root["constants"]![name] = value;
            root["constants"]!["HEADER_NONE"] = uint.MaxValue;
            root["constants"]!["MAP_UNDEFINED"] = 0xFFFF;
            root["tables"]!["gWildMonHeaders"]!["until"] = new JsonObject { ["field"] = "mapId", ["value"] = 0xFFFF };
            root["constants"]!["MAX_LEVEL"] = 100;
            root["constants"]!["TIME_OF_DAY_DEFAULT"] = times[0];
            root["constants"]!["OLD_ROD"] = 7;
            root["constants"]!["GOOD_ROD"] = 8;
            root["constants"]!["SUPER_ROD"] = 9;
            root["structs"]!["WildPokemonHeader"]!["fields"] = new JsonArray {
                new JsonObject { ["name"] = "mapId", ["type"] = "MapId", ["kind"] = "uint", ["offset"] = 0, ["size"] = 4 },
                new JsonObject { ["name"] = "encounterTypes", ["type"] = "WildEncounterTypes[4]", ["kind"] = "array", ["offset"] = 4, ["size"] = 80,
                    ["element"] = new JsonObject { ["kind"] = "struct", ["size"] = 20, ["struct"] = "WildEncounterTypes" }, ["dims"] = new JsonArray(4) } };
            root["structs"]!["WildPokemon"]!["size"] = 8;
            var species = root["structs"]!["WildPokemon"]!["fields"]!.AsArray().Single(field => (string?)field!["name"] == "species")!;
            species["offset"] = 4; species["size"] = 4;
            foreach (string name in new[] { "ADMG_GetWildEncounterHeaderCount", "GetCurrentMapWildMonHeaderId", "ADMG_GetTimeEncounterFallback" }) root["functions"]![name] = TestDescriptors.Prototype("()->u32");
            foreach (string name in new[] { "ADMG_FindWildEncounterHeader", "ADMG_GetWildEncounterSlotCount" }) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            foreach (string name in new[] { "ADMG_GetEffectiveEncounterTime", "ADMG_GenerateEffectiveEncounter" }) root["functions"]![name] = TestDescriptors.Prototype("(u32,u32)->u32");
            root["functions"]!["ADMG_GetEffectiveEncounterInfo"] = TestDescriptors.Prototype("(u32,u32)->ptr");
            FixtureFunctionAliases.Add(root, fixture, names);
        }));
        var functions = new (string Name, uint Address, string Body)[] {
            ("ADMG_GetWildEncounterHeaderCount", 0x08190000, "ctx.R0 = 70001;"),
            ("ADMG_FindWildEncounterHeader", 0x08190010, "Seen[4] = ctx.R0; ctx.R0 = Seen[3];"),
            ("GetCurrentMapWildMonHeaderId", 0x08190020, "ctx.R0 = Seen[3];"),
            ("ADMG_GetEffectiveEncounterTime", 0x08190030, "Seen[5] = ctx.R0; Seen[6] = ctx.R1; ctx.R0 = Seen[0];"),
            ("ADMG_GetEffectiveEncounterInfo", 0x08190040, "ctx.R0 = Seen[1];"),
            ("ADMG_GetWildEncounterSlotCount", 0x08190050, "ctx.R0 = 12;"),
            ("ADMG_GetTimeEncounterFallback", 0x08190060, "ctx.R0 = 40;"),
            ("ADMG_GenerateEffectiveEncounter", 0x08190070, "Seen[7] = ctx.R0; Seen[8] = ctx.R1; ctx.R0 = 70000;"),
            ("Overworld_SendKeysToLinkIsRunning", 0x08190080, "ctx.R0 = 0;"), ("CB2_Overworld", 0x08190090, ""),
            ("ScriptContext_IsEnabled", 0x081900A0, "ctx.R0 = 0;"), ("ArePlayerFieldControlsLocked", 0x081900B0, "ctx.R0 = 0;") };
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([("gWildMonHeaders", 0x02030000), ("gMain", 0x03001000),
            ("gADMG_RegistryCounts", 0x02031000)], functions.Select(function => (FixtureFunctionAliases.Prefix(fixture) + function.Name, function.Address + Offset(fixture), function.Body))));
        return (layout, native);
    }

    // Each fixture's functions at their own addresses: one test process loads both
    private static uint Offset(string fixture) => fixture == "time_encounter_fixture" ? 0u : 0x1000u;

    [Fact]
    public void ADeclarationGoesIntoEveryHeaderOfItsMap()
    {
        const string fixture = "time_encounter_headers";
        var (layout, native) = Fixture(fixture, [0, 1, 2, 3]);
        Relocations.Reset();
        // Two headers of map 7, as Altering Cave has one per encounter set, then map 9 and the terminator
        var header = layout.Struct("WildPokemonHeader");
        var types = layout.Struct("WildEncounterTypes");
        int land = types["landMonsInfo"].Offset;
        uint Row(int index) => 0x02030000u + (uint)(index * header.Size);
        uint DayLand(int index) => Row(index) + (uint)(header["encounterTypes"].Offset + 1 * types.Size + land);   // TIME_DAY is 1
        for (uint i = 0; i < 4 * header.Size; i++) Memory.Write8(0x02030000 + i, 0);
        foreach (var (index, map) in new[] { (0, 7u), (1, 7u), (2, 9u), (3, 0xFFFFu) }) Memory.Write32(Row(index), map);
        Relocations.Register([("gWildMonHeaders", 0x02030000u, (uint)(4 * header.Size))], [], (_, _) => { });
        try
        {
            ExpansionGame? game = null;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
            {
                game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
                for (int index = 0; index < 3; index++) Memory.Write32(DayLand(index), 0x08123456);
                // A null table removes the map's day land table
                game.TimeEncounters.Define(ContentRef.Of(7), EncounterPeriod.Day, WildArea.Land, null);
            });
            Assert.Empty(session.Errors);
            Relocations.Freeze();
            uint published = Relocations.AddressOf("gWildMonHeaders");
            Assert.NotEqual(0x02030000u, published);
            uint Published(int index) => Memory.Read32(published + (uint)(index * header.Size) + (uint)(header["encounterTypes"].Offset + 1 * types.Size + land));
            Assert.Equal((0u, 0u, 0x08123456u), (Published(0), Published(1), Published(2)));   // both of map 7's headers; map 9 kept
        }
        finally { Relocations.Reset(); }
    }

    [Fact]
    public void MeasuredTimeAndCategoryMappingsPreserveFullWidthArgumentsAndDistinguishMissingTables()
    {
        var (layout, native) = Fixture("time_encounter_fixture", [10, 20, 30, 40]);
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        var game = attached!;
        Memory.Write32(0x03001004, 0x08190091); Memory.Write8(0x03001439, 0);
        native.Seen[3] = 70000;
        var timed = game.TimeEncounters;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
        {
            Assert.Equal(70001u, timed.HeaderCount(context));
            foreach (var (period, nativeTime) in new[] { (EncounterPeriod.Morning, 10u), (EncounterPeriod.Day, 20u), (EncounterPeriod.Evening, 30u), (EncounterPeriod.Night, 40u) })
            {
                native.Seen[0] = nativeTime;
                var selected = timed.Effective(context, new MapId(70001), WildArea.Water)!;
                Assert.Equal(period, selected.Period);
                Assert.Null(selected.Table); // A valid header/period with an empty category is distinct from no header.
                Assert.Equal((70001u, 70000u, 22u), (native.Seen[4], native.Seen[5], native.Seen[6]));
            }
            Assert.Equal(EncounterPeriod.Night, timed.Fallback(context));
            Assert.Equal(70000u, timed.Generate(context, WildArea.Fishing, EncounterRod.Super));
            Assert.Equal((44u, 9u), (native.Seen[7], native.Seen[8]));
            Assert.Throws<NotSupportedException>(() => timed.Generate(context, WildArea.Hidden));
            native.Seen[3] = uint.MaxValue;
            Assert.Null(timed.Effective(context, new MapId(70001), WildArea.Land));
        });
        Relocations.Reset();
        Assert.Throws<NotSupportedException>(() => timed.Define(ContentRef.Of(1), EncounterPeriod.Day, WildArea.Land, null));
        Relocations.Register([("gWildMonHeaders", 0x02030000u, 168u)], [], (_, _) => { });
        try
        {
            Assert.Throws<ArgumentException>(() => timed.Define(ContentRef.Of(1), EncounterPeriod.Day, WildArea.Land, new(20, [])));
            var badLevels = Enumerable.Repeat(new EncounterSlot(ContentRef.Of(25), 12, 11), timed.SlotCount(WildArea.Land)).ToArray();
            Assert.Throws<ArgumentException>(() => timed.Define(ContentRef.Of(1), EncounterPeriod.Day, WildArea.Land, new(20, badLevels)));
            var hidden = Enumerable.Repeat(new EncounterSlot(ContentRef.Of(25), 12, 12), timed.SlotCount(WildArea.Hidden)).ToArray();
            Assert.Throws<ArgumentException>(() => timed.Define(ContentRef.Of(1), EncounterPeriod.Day, WildArea.Hidden, new(20, hidden)));
        }
        finally { Relocations.Reset(); }
    }
}
