using System.Text.Json;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Data;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyTimeEncounters(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        string mode = Environment.GetEnvironmentVariable("EE_R38_TIME_MODE") ?? "enabled";
        Assert.Contains(mode, new[] { "enabled", "default", "no-fallback", "fallback-night" });
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) { Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name); return checked((uint)value); }
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "time-encounter-proof-" + name);
        Assert.True(Relocations.Contains("gWildMonHeaders"));
        uint heap = NativeMemory.Allocate(0x40000, "time-encounter-proof-heap"); Call("InitHeap", heap, 0x40000);
        uint block1 = Allocate("SaveBlock1"), block2 = Allocate("SaveBlock2");
        Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), block1);
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), block2);
        Memory.Write32(game.Symbols.Address("gSaveBlock3Ptr"), Allocate("SaveBlock3"));
        uint name = block2 + checked((uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset);
        Memory.Write8(name, 0xBB); Memory.Write8(name + 1, 0xFF);
        var key = new ContentKey("native-proof-a", "time-encounter-added-species");
        const uint addedSpecies = 70000;
        var map = new RegistryMap(game.Layout.Identity.GameId); map.Set(ExpansionContent.Species, key, addedSpecies);
        string savePath = Path.Combine(work, "time-encounter-save-" + Guid.NewGuid().ToString("N") + ".sav");
        var seed = NativeSaveGateway.Open(savePath, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1, game.Layout.Descriptor, _ => false);
        seed.Store.RegisterPlatformSection(RegistryMap.Section, map.Serialize); seed.Store.Commit(new Dictionary<string, byte[]>(), _ => false);
        var save = NativeSaveGateway.Open(savePath, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1, game.Layout.Descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(game.Layout.Descriptor, new GameSymbols(binding), ExpansionContent.Kinds(game.Layout.Descriptor).Where(kind => kind.Name == ExpansionContent.Species),
            _ => throw new InvalidOperationException("This fixture copies a real species and adds no text."), _ => { });
        registry.InstallForSdk(save.Store);
        registry.For("native-proof-a").Add(ExpansionContent.Species, key.Name, row => row.CopyFrom(ContentRef.Base("SPECIES_PIKACHU")));
        save.AttachFeatureState(binding);
        game.Config.Configure("OW_USE_FAKE_RTC", 1u);
        Assert.False((game.Config.Default(context, "OW_TIME_OF_DAY_ENCOUNTERS") != 0));
        Assert.False((game.Config.Default(context, "OW_TIME_OF_DAY_DISABLE_FALLBACK") != 0));
        var timed = game.TimeEncounters;
        game.Config.ConfigureNamed("OW_TIME_OF_DAY_ENCOUNTERS", mode != "default" ? "TRUE" : "FALSE");
        game.Config.ConfigureNamed("OW_TIME_OF_DAY_DISABLE_FALLBACK", mode == "no-fallback" ? "TRUE" : "FALSE");
        if (mode == "fallback-night") game.Config.ConfigureNamed("OW_TIME_OF_DAY_FALLBACK", "TIME_NIGHT");
        uint originalHeaders = timed.HeaderCount(context);
        // Retain the existing reader across composition to prove that it follows relocation and refreshes its count.
        var reader = game.WildEncounters; Assert.Equal(originalHeaders, (uint)reader.Count);
        MapId route = game.Ids.Maps["MAP_ROUTE101"], fallbackRoute = game.Ids.Maps["MAP_ROUTE102"];
        MapId addedMap = game.Ids.Maps["MAP_LITTLEROOT_TOWN"]; // Existing valid map with no source wild header.
        string[,] speciesNames = {
            { "SPECIES_BULBASAUR", "SPECIES_CHARMANDER", "SPECIES_SQUIRTLE" },
            { "SPECIES_TREECKO", "SPECIES_TORCHIC", "SPECIES_MUDKIP" },
            { "SPECIES_RALTS", "SPECIES_ZIGZAGOON", "SPECIES_POOCHYENA" },
            { "SPECIES_LOTAD", "SPECIES_SEEDOT", "SPECIES_WURMPLE" } };
        WildArea[] areas = [WildArea.Land, WildArea.Water, WildArea.Fishing];
        uint Expected(int period, int area) => period == 0 && area == 1 ? addedSpecies : Named(speciesNames[period, area]);
        EncounterTableDefinition Table(WildArea area, ContentRef species) => new(100, Enumerable.Repeat(new EncounterSlot(species, 12, 12), timed.SlotCount(area)).ToArray());
        foreach (var period in Enum.GetValues<EncounterPeriod>())
        {
            for (int area = 0; area < areas.Length; area++)
            {
                ContentRef species = period == EncounterPeriod.Morning && area == 1 ? ContentRef.Added(key) : ContentRef.Base(speciesNames[(int)period, area]);
                timed.Define(ContentRef.Of(route.Value), period, areas[area], Table(areas[area], species));
            }
            timed.Define(ContentRef.Of(fallbackRoute.Value), period, WildArea.Water, Table(WildArea.Water, ContentRef.Base(speciesNames[(int)period, 1])));
        }
        timed.Define(ContentRef.Of(fallbackRoute.Value), EncounterPeriod.Evening, WildArea.Water, null);
        Assert.Null(reader.Find(addedMap));
        timed.Define(ContentRef.Of(addedMap.Value), EncounterPeriod.Morning, WildArea.Water, Table(WildArea.Water, ContentRef.Added(key)));
        Relocations.Freeze();
        // Symbols follow relocation too, so compare with the source table's address.
        Assert.NotEqual(Relocations.OriginalOf("gWildMonHeaders").Address, reader.Address);
        Assert.Equal(game.Symbols.Address("gWildMonHeaders"), reader.Address);
        Assert.Equal(originalHeaders + 1, timed.HeaderCount(context));
        Assert.Equal(originalHeaders + 1, (uint)reader.Count);
        Assert.NotNull(reader.Find(addedMap));
        Assert.Equal(addedSpecies, (uint)reader.Find(addedMap)!.Value.Default.Water!.Slots[0].Species);
        Assert.Equal(mode == "fallback-night" ? EncounterPeriod.Night : EncounterPeriod.Morning, timed.Fallback(context));
        uint location = block1 + checked((uint)game.Layout.Struct("SaveBlock1")["location"].Offset);
        void CurrentMap(MapId selected)
        {
            Memory.Write32(location + checked((uint)game.Layout.Struct("WarpData")["mapId"].Offset), selected.Value);
            uint header = Call("GetMapHeader", selected.Value);
            for (uint b = 0; b < game.Layout.Struct("MapHeader").Size; b++) Memory.Write8(game.Symbols.Address("gMapHeader") + b, Memory.Read8(header + b));
        }
        Call("CreateRandomMon", game.Party.Address, Named("SPECIES_PIKACHU"), 50);
        Memory.Write8(game.Party.CountAddress, 1);
        Call("ScriptContext_Init"); Call("UnlockPlayerFieldControls"); Call("SetMainCallback2", game.Symbols.Address("CB2_Overworld") | 1u);
        Assert.True(game.IsFieldIdle(context));
        int Hour(EncounterPeriod period)
        {
            string prefix = period.ToString().ToUpperInvariant();
            // the hours of the selected OW_TIMES_OF_DAY (source GEN_LATEST unless a mod selects another)
            int start = checked((int)Call("ADMG_GetTimeOfDayHour", Named("ADMG_" + prefix + "_HOUR_BEGIN")));
            int end = checked((int)Call("ADMG_GetTimeOfDayHour", Named("ADMG_" + prefix + "_HOUR_END")));
            return (start + ((end + 24 - start) % 24) / 2) % 24;
        }
        var cases = new List<object>();
        foreach (var period in Enum.GetValues<EncounterPeriod>())
        {
            game.Clock.SetTime(context, new DateTime(2024, 8, 5, Hour(period), 30, 0));
            CurrentMap(route);
            int effective = mode == "default" ? 0 : (int)period;
            foreach (var area in areas)
            {
                int category = Array.IndexOf(areas, area);
                var selected = timed.Current(context, area);
                Assert.NotNull(selected);
                Assert.Equal((EncounterPeriod)effective, selected.Period);
                Assert.Equal(Expected(effective, category), (uint)selected.Table!.Slots[0].Species);
                Assert.Equal(12, selected.Table.Slots[0].MinLevel);
                uint generated = timed.Generate(context, area);
                Assert.Equal(Expected(effective, category), generated);
                Assert.Equal(generated, Call("GetMonData2", game.EnemyParty.Address, Named("MON_DATA_SPECIES")));
                Assert.Equal(12u, Call("GetMonData2", game.EnemyParty.Address, Named("MON_DATA_LEVEL")));
                cases.Add(new { clockPeriod = period.ToString(), category = area.ToString(), effectivePeriod = selected.Period.ToString(), generated });
            }
            // Existing ordinary water consumer must also preserve the actual generated content identity.
            Assert.Equal(Expected(effective, 1), Call("GetLocalWaterMon"));
            Assert.Equal(1u, Call("DoesCurrentMapHaveFishingMons"));
        }
        game.Clock.SetTime(context, new DateTime(2024, 8, 5, Hour(EncounterPeriod.Evening), 30, 0));
        CurrentMap(fallbackRoute);
        var missing = timed.Current(context, WildArea.Water)!;
        if (mode == "no-fallback")
        {
            Assert.Equal(EncounterPeriod.Evening, missing.Period); Assert.Null(missing.Table);
            Assert.Equal(0u, Call("GetLocalWaterMon")); Assert.Equal(0u, timed.Generate(context, WildArea.Water));
        }
        else
        {
            EncounterPeriod fallback = mode == "fallback-night" ? EncounterPeriod.Night : EncounterPeriod.Morning;
            Assert.Equal(fallback, missing.Period);
            Assert.Equal(Named(speciesNames[(int)fallback, 1]), Call("GetLocalWaterMon"));
        }
        Assert.Equal(Named("HEADER_NONE"), Call("ADMG_FindWildEncounterHeader", Named("MAP_UNDEFINED")));
        string reportPath = Environment.GetEnvironmentVariable("EE_R38_TIME_REPORT") ?? Path.Combine(work, "worker-output", "time-encounters-" + mode + "-native.json");
        Assert.False(File.Exists(reportPath), "Use a fresh report path.");
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new { status = "PASS", mode, actualClockAndNativeSelectors = true,
            actualNativeGeneration = true, categories = new[] { "land", "water", "fishing" }, timePeriods = 4, preservedAddedSpecies = addedSpecies,
            appendedHeaderMap = addedMap.Value, headerCount = timed.HeaderCount(context), battlesStarted = false,
            limitation = "Creates native enemy records through the real category generators; does not execute encounter-rate checks, fishing input/animation, map entry or battle scenes.", cases }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
