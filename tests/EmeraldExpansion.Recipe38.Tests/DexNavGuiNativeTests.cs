using System.Reflection;
using System.Text.Json;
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
    private static void LoadDexNavGuiNativeOwners(string romSha1)
    {
        ModManager.Enable("native-proof-a", true);
        ModManager.Enable("native-proof-b", true);
        var errors = (IReadOnlyList<ModError>)typeof(ModManager).GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, [new GameEntry("r38-native-dexnav-gui", "emerald-expansion", "POKEMON EMER", romSha1, default, default, _ => { })])!;
        Assert.Empty(errors);
    }

    private static void UnloadDexNavGuiNativeOwners(string romSha1) => typeof(ModManager)
        .GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, [new GameEntry("r38-native-dexnav-gui", "r38-native-no-mods", "POKEMON EMER", romSha1, default, default, _ => { })]);

    private static void VerifyDexNavGuiRequest(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        Assert.Contains(ModApiMod.RuntimeOf(game.Mod), ModManager.Loaded);
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "dexnav-gui-proof-" + name);
        uint main = game.Symbols.Address("gMain");
        uint Member(string name) => main + checked((uint)game.Layout.Struct("Main")[name].Offset);
        uint callback = Member("callback2"), vblank = Member("vblankCallback");
        uint newKeys = Member("newKeys"), heldKeys = Member("heldKeys");
        void Invoke(uint address, string label)
        {
            Assert.NotEqual(0u, address);
            GuestCall.Invoke(context, label, Recomp.LookupFunc(address), []);
        }
        void Frame(ushort keys = 0)
        {
            Memory.Write16(newKeys, keys);
            Memory.Write16(heldKeys, keys);
            Invoke(Memory.Read32(callback), "DexNav real native main callback");
            uint sceneVBlank = Memory.Read32(vblank);
            // With interrupts masked, as in the VBlank interrupt: a hardware VBlank raised during its own sprite copies would run it again nested
            const uint ime = 0x04000208; // REG_IME
            ushort enabled = Memory.Read16(ime);
            Memory.Write16(ime, 0);
            try { if (sceneVBlank != 0) Invoke(sceneVBlank, "DexNav real native VBlank"); }
            finally { Memory.Write16(ime, enabled); }
            Call("CopyBufferedValuesToGpuRegs");
            Call("ProcessDma3Requests");
            Call("m4aSoundMain"); // Task_DexNavMain waits for real sound completion before accepting keys.
        }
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
        uint heap = NativeMemory.Allocate(0x40000, "dexnav-gui-proof-heap");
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
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), Allocate("SaveBlock2"));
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

        void Reject(DexNavGuiOpenStatus expected)
        {
            IdleBoundary();
            var denied = game.DexNav.RequestGui();
            Call("Overworld_SendKeysToLinkIsRunning");
            Assert.Equal(DexNavGuiRequestState.Rejected, denied.State);
            Assert.Equal(expected, denied.OpenStatus);
            Assert.Equal(0u, Memory.Read32(game.Symbols.Address("sDexNavUiDataPtr")));
        }
        Assert.False((game.Config.Default(context, "DEXNAV_ENABLED") != 0));
        Reject(DexNavGuiOpenStatus.Disabled);
        game.Config.Configure("DEXNAV_ENABLED", 1u);
        Reject(DexNavGuiOpenStatus.MissingBindings);
        foreach (var field in new[] { "DN_FLAG_SEARCHING", "DN_FLAG_DETECTOR_MODE", "DN_VAR_SPECIES", "DN_VAR_STEP_COUNTER" })
            game.FeatureBindings.Configure(field, true);
        Reject(DexNavGuiOpenStatus.MissingState);
        string savePath = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "dexnav-gui-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(savePath, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1,
            game.Layout.Descriptor, owner => owner != "platform:native-section");
        save.AttachFeatureState(binding);
        Relocations.Freeze();
        Assert.True(game.DexNav.IsEnabled(context));
        int entries = 0;
        game.Functions.Hook("ADMG_TryOpenDexNavGui", _ => entries++); // Observe entry; do not replace native execution.
        var cases = new List<object>();
        foreach (ushort key in new ushort[] { 2, 1 }) // Pinned GBA B_BUTTON, then A_BUTTON on real native input consumers.
        {
            IdleBoundary();
            int previous = entries;
            DexNavGuiRequest request = game.DexNav.RequestGui();
            Assert.Equal(DexNavGuiRequestState.Queued, request.State);
            Call("Overworld_SendKeysToLinkIsRunning");
            Assert.Equal(previous + 1, entries);
            Assert.Equal(DexNavGuiRequestState.Active, request.State);
            Assert.Equal(DexNavGuiOpenStatus.Started, request.OpenStatus);
            Assert.False(request.Cancel());
            uint initializer = Memory.Read32(callback);
            for (int frame = 0; frame < 120; frame++) { Assert.Equal(DexNavGuiRequestState.Active, request.State); Frame(); }
            Assert.NotEqual(initializer & ~1u, Memory.Read32(callback) & ~1u);
            Assert.NotEqual(0u, Memory.Read32(game.Symbols.Address("sDexNavUiDataPtr")));
            Frame(key);
            int closeFrames = 0;
            while (request.State == DexNavGuiRequestState.Active && closeFrames < 120) { Frame(); closeFrames++; }
            Assert.Equal(DexNavGuiRequestState.Completed, request.State);
            Assert.Null(request.Failure);
            Assert.Equal(0u, Memory.Read32(game.Symbols.Address("sDexNavUiDataPtr")));
            Assert.Equal(0u, Memory.Read32(game.Symbols.Address("sBg1TilemapBuffer")));
            Assert.Equal(game.Symbols.Address("CB2_ReturnToField") & ~1u, Memory.Read32(callback) & ~1u);
            if (key == 2)
            {
                Assert.Equal(DexNavGuiResult.Closed, request.Result);
                Assert.Null(request.SearchSelection);
            }
            else
            {
                Assert.Equal(DexNavGuiResult.SearchSelected, request.Result);
                Assert.NotNull(request.SearchSelection);
                Assert.Contains(request.SearchSelection.Species, landSpecies);
                Assert.Equal(DexNavEnvironment.Land, request.SearchSelection.Environment);
                Assert.Equal(request.SearchSelection.Species, Call("ADMG_GetDexNavGuiExitSpecies"));
                Assert.NotEqual(0u, Memory.Read32(Member("callback1")));
            }
            cases.Add(new { key, initializer, closeFrames, state = request.State.ToString(), result = request.Result.ToString(), request.SearchSelection });
        }
        string reportPath = Environment.GetEnvironmentVariable("EE_R38_DEXNAV_GUI_REPORT") ?? Path.Combine(work, "worker-output", "dexnav-gui-request-native.json");
        Assert.False(File.Exists(reportPath), "Use a fresh report path; stale output must not be interpreted as this invocation's evidence.");
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new { status = "PASS", nativeSceneLifecycle = true,
            ownedReturnCallback = true, nativeInputConsumers = true, guiReopenedAfterClose = true, fullFieldRestorationVerified = false,
            fieldSearchSpawnVerified = false, limitation = "Real GUI setup/resources/B/A cleanup and owned return ran. Field readiness is seeded between scenes; subsequent world loading and search spawn are not executed.", cases }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
