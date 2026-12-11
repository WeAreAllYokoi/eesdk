using System.Text.Json;
using System.Reflection;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using LibRecomp.Mods;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyDexNavFieldSearch(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        Assert.Contains(ModApiMod.RuntimeOf(game.Mod), ModManager.Loaded);
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "dexnav-field-proof-" + name);
        uint main = game.Symbols.Address("gMain");
        uint Member(string name) => main + checked((uint)game.Layout.Struct("Main")[name].Offset);
        void IdleBoundary()
        {
            // Seed the same documented idle-field precondition for each isolated scene invocation.
            // The fixture does not run the complete world loader or claim a post-GUI encounter spawn.
            Call("ScriptContext_Init");
            Call("UnlockPlayerFieldControls");
            Call("ResetPaletteFade");
            Call("SetMainCallback2", game.Symbols.Address("CB2_Overworld") | 1u);
            Assert.True(game.IsFieldIdle(context));
        }
        uint heap = NativeMemory.Allocate(0x40000, "dexnav-field-proof-heap");
        Call("InitHeap", heap, 0x40000);
        Call("SetDefaultFontsPointer");
        typeof(Video).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [false]);
        typeof(APU).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
        Call("m4aSoundInit");
        Call("InitIntrHandlers");
        Call("ResetTasks");
        Call("ClearDma3Requests");
        uint block1 = Allocate("SaveBlock1");
        Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), block1);
        uint block2 = Allocate("SaveBlock2");
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), block2);
        uint playerName = block2 + checked((uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset);
        Memory.Write8(playerName, 0xBB);
        Memory.Write8(playerName + 1, 0xFF);
        // Durable-region reachable layouts are compiler measured too.
        Memory.Write32(game.Symbols.Address("gSaveBlock3Ptr"), Allocate("SaveBlock3"));
        uint location = block1 + checked((uint)game.Layout.Struct("SaveBlock1")["location"].Offset);
        uint route = game.Ids.Maps["MAP_ROUTE101"].Value;
        Memory.Write32(location + checked((uint)game.Layout.Struct("WarpData")["mapId"].Offset), route);
        uint header = Call("GetMapHeader", route);
        Assert.NotEqual(0u, header);
        int headerSize = game.Layout.Struct("MapHeader").Size;
        for (uint offset = 0; offset < headerSize; offset++) Memory.Write8(game.Symbols.Address("gMapHeader") + offset, Memory.Read8(header + offset));
        // All base seen flags are valid seeded fixture data. Native DexNav still reads and checks them itself.
        var seen = game.Layout.Struct("SaveBlock1")["dexSeen"];
        for (uint i = 0; i < seen.Size; i++) Memory.Write8(block1 + checked((uint)seen.Offset) + i, 0xFF);
        var routeHeader = game.WildEncounters.Find(game.Ids.Maps["MAP_ROUTE101"]);
        Assert.NotNull(routeHeader);
        var landSpecies = Enumerable.Range(0, routeHeader.Value.TimesOfDay)
            .SelectMany(time => routeHeader.Value.Encounters(time).Land?.Slots.Select(slot => slot.Species) ?? [])
            .Where(species => species != 0).Select(species => checked((uint)species)).ToHashSet();
        Assert.NotEmpty(landSpecies);


        uint Named(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        foreach (var field in new[] { "DN_FLAG_SEARCHING", "DN_FLAG_DETECTOR_MODE", "DN_VAR_SPECIES", "DN_VAR_STEP_COUNTER" })
            game.FeatureBindings.Configure(field, true);
        game.Config.Configure("DEXNAV_ENABLED", 1u);
        var save = NativeSaveGateway.Open(Path.Combine(work, "dexnav-field-" + Guid.NewGuid().ToString("N") + ".sav"), game.Layout.Identity.GameId,
            game.Layout.Identity.RomSha1, game.Layout.Descriptor, owner => owner != "platform:native-section");
        save.AttachFeatureState(binding);
        Relocations.Freeze();
        Call("ResetSpriteData");
        Call("FreeAllSpritePalettes");
        Call("ResetObjectEvents");
        Call("FieldEffectActiveListClear");
        // The compiler inlines the combined NoResetHeap wrapper. Execute its retained
        // native constituents so this fixture uses the same real initialization.
        Call("ResetBgsAndClearDma3BusyFlags", 0);
        Call("InitOverworldBgs");
        Call("InitTextBoxGfxAndPrinters");
        Call("InitFieldMessageBox");
        Call("InitMap");
        uint mapLayout = game.Layout.Access("MapHeader", "mapLayout").ReadUInt(game.Symbols.Address("gMapHeader"));
        int width = game.Layout.Access("MapLayout", "width").ReadInt(mapLayout);
        int height = game.Layout.Access("MapLayout", "height").ReadInt(mapLayout);
        var grass = new List<(int X, int Y)>();
        int mapOffset = checked((int)Named("MAP_OFFSET"));
        for (int y = mapOffset; y < height + mapOffset; y++)
            for (int x = mapOffset; x < width + mapOffset; x++)
                if (Call("MetatileBehavior_IsLandWildEncounter", Call("MapGridGetMetatileBehaviorAt", (uint)x, (uint)y)) != 0
                    && Call("MapGridGetCollisionAt", (uint)x, (uint)y) == 0) grass.Add((x, y));
        Assert.NotEmpty(grass);
        // Real source coordinates, map behavior and avatar creation, not fabricated search records or field effects.
        var origin = grass[grass.Count / 2];
        uint pos = block1 + checked((uint)game.Layout.Struct("SaveBlock1")["pos"].Offset);
        void Position(int x, int y)
        {
            Memory.Write16(pos + checked((uint)game.Layout.Struct("Coords16")["x"].Offset), unchecked((ushort)(x - mapOffset)));
            Memory.Write16(pos + checked((uint)game.Layout.Struct("Coords16")["y"].Offset), unchecked((ushort)(y - mapOffset)));
        }
        Position(origin.X, origin.Y);
        Call("InitPlayerAvatar", (uint)origin.X, (uint)origin.Y, Named("DIR_SOUTH"), Named("MALE"));
        uint avatar = game.Symbols.Address("gPlayerAvatar");
        Assert.True(game.Layout.Access("ObjectEvent", "active").ReadBool(game.Symbols.Address("gObjectEvents")
            + game.Layout.Access("PlayerAvatar", "objectEventId").ReadUInt(avatar) * (uint)game.Layout.Struct("ObjectEvent").Size));
        Assert.False(game.DexNav.DetectorEnabled(context));
        game.DexNav.SetDetectorEnabled(context, true);
        Assert.True(game.DexNav.DetectorEnabled(context));
        IdleBoundary();
        uint beforeSteps = game.DexNav.DetectorSteps(context);
        game.DexNav.AdvanceDetectorStep(context);
        Assert.Equal((beforeSteps + 1) % game.Config.Current(context, "HIDDEN_MON_STEP_COUNT"), game.DexNav.DetectorSteps(context));
        game.DexNav.SetDetectorEnabled(context, false);
        uint species = landSpecies.First();
        game.DexNav.Select(context, species, DexNavEnvironment.Land);
        DexNavSearchRequest Start()
        {
            for (int attempt = 0; attempt < 32; attempt++)
            {
                IdleBoundary();
                var request = game.DexNav.RequestRegisteredSearch();
                Call("Overworld_SendKeysToLinkIsRunning");
                if (request.State == DexNavSearchRequestState.Active)
                {
                    Assert.Equal(DexNavSearchStartStatus.Started, request.StartStatus);
                    Assert.Equal(species, request.Snapshot!.Species);
                    Assert.Equal(DexNavSearchState.Tracking, request.Snapshot.State);
                    Assert.NotEqual(0u, Memory.Read32(game.Symbols.Address("sDexNavSearchDataPtr")));
                    return request;
                }
                Assert.Equal(DexNavSearchRequestState.Rejected, request.State);
                Assert.Equal(DexNavSearchStartStatus.NotFound, request.StartStatus);
                // The source tile picker is random. Retry on the real map, without changing its result or search record.
            }
            throw new InvalidOperationException("The real DexNav picker found no eligible tile in 32 attempts on Route101.");
        }
        void Observe() => Call("Overworld_SendKeysToLinkIsRunning");
        void AssertClean()
        {
            Assert.Equal(0u, Memory.Read32(game.Symbols.Address("sDexNavSearchDataPtr")));
            Assert.False(game.Flags.Get(context, game.Config.SlotOf("DN_FLAG_SEARCHING")));
        }
        var cancelled = Start();
        Assert.True(cancelled.Cancel());
        Observe();
        Assert.Equal(DexNavSearchRequestState.Cancelled, cancelled.State);
        Assert.Equal(DexNavSearchState.Cancelled, cancelled.Snapshot!.State);
        AssertClean();

        var timeout = Start();
        var active = game.DexNav.SearchSnapshot(context);
        // Keep legitimate position and creeping state while advancing the actual source timeout counter.
        Memory.Write32(Member("vblankCounter1"), Memory.Read32(Member("vblankCounter1")) + game.DexNav.SearchTimeoutSeconds(context) * 60 + 1);
        Assert.True(game.DexNav.AdvanceSearchStep(context));
        Observe();
        Assert.Equal(DexNavSearchRequestState.Finished, timeout.State);
        Assert.Equal(DexNavSearchState.TimedOut, timeout.Snapshot!.State);
        AssertClean();

        var encounter = Start();
        active = game.DexNav.SearchSnapshot(context);
        Position(active.TileX, active.TileY);
        Assert.True(game.DexNav.AdvanceSearchStep(context));
        Observe();
        Assert.Equal(DexNavSearchRequestState.Finished, encounter.State);
        Assert.Equal(DexNavSearchState.EncounterReady, encounter.Snapshot!.State);
        Assert.Equal(species, Memory.Read32(game.Symbols.Address("gDexNavSpecies")));
        Assert.Equal(species, Call("GetMonData2", game.EnemyParty.Address, Named("MON_DATA_SPECIES")));
        AssertClean();
        string reportPath = Environment.GetEnvironmentVariable("EE_R38_DEXNAV_FIELD_REPORT") ?? Path.Combine(work, "worker-output", "dexnav-field-search-native.json");
        Assert.False(File.Exists(reportPath), "Use a fresh report path.");
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new { status = "PASS", realMapAndFieldEffect = true, realSearchWindowAndSprites = true,
            detectorCounter = true, cancellationCleanup = true, nativeTimeoutConsumer = true, generatedEncounter = true, battleExecutionVerified = false,
            limitation = "Fixture seeds an idle field and player position; actual native picker/effects/resources/step consumers and enemy generation run. It stops before executing the scheduled battle script.",
            species, tile = active, states = new[] { cancelled.State.ToString(), timeout.State.ToString(), encounter.State.ToString() } }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
