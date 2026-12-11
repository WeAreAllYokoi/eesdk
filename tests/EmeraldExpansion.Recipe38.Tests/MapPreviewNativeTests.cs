using System.Reflection;
using System.Text.Json;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyMapPreviewScene(ExpansionGame game, GuestContext context, string work)
    {
        Assert.Contains(ModApiMod.RuntimeOf(game.Mod), ModManager.Loaded);
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value)
            ? checked((uint)value) : throw new InvalidOperationException("Missing measured name " + name);
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "map-preview-proof-" + name);
        uint heap = NativeMemory.Allocate(0x40000, "map-preview-proof-heap"); Call("InitHeap", heap, 0x40000);
        typeof(Video).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [false]);
        typeof(APU).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
        Call("m4aSoundInit"); Call("InitIntrHandlers"); Call("SetDefaultFontsPointer");
        Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), Allocate("SaveBlock1"));
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), Allocate("SaveBlock2"));
        Memory.Write32(game.Symbols.Address("gSaveBlock3Ptr"), Allocate("SaveBlock3"));
        Call("ResetTasks"); Call("ResetSpriteData"); Call("ResetPaletteFade"); Call("ClearDma3Requests");
        Call("ResetBgsAndClearDma3BusyFlags", 0); Call("FreeAllWindowBuffers");
        Call("MapPreview_InitBgs"); Call("InitStandardTextBoxWindows");
        uint fieldTilemap = Call("GetBgTilemapBuffer", 0);
        Assert.NotEqual(0u, fieldTilemap);
        Call("SetWarpDestination", game.Ids.Maps["MAP_ROUTE101"].Value, 0xFFFFFFFF, 10, 10);
        Call("WarpIntoMap"); Call("LoadObjEventTemplatesFromHeader"); Call("InitMap");
        Call("StartWeather"); Call("ScriptContext_Init"); Call("UnlockPlayerFieldControls");
        Call("SetVBlankCallback", game.Symbols.Address("VBlankCB_Field") | 1u);
        uint section = game.Layout.Access("MapHeader", "regionMapSectionId").ReadUInt(game.Symbols.Address("gMapHeader"));
        uint townHeader = Call("GetMapHeader", game.Ids.Maps["MAP_LITTLEROOT_TOWN"].Value);
        uint townSection = game.Layout.Access("MapHeader", "regionMapSectionId").ReadUInt(townHeader);
        var service = game.MapPreviews;
        Assert.Contains("MPS_VIRIDIAN_FOREST", service.RetainedAssets);
        Assert.False((game.Config.Default(context, "MPS_ENABLE_MAP_PREVIEWS") != 0));
        Assert.Equal(0u, Call("ShouldRunMapPreview"));
        service.Register(section, new() { RetainedAsset = "MPS_VIRIDIAN_FOREST", DurationFrames = 12 });
        foreach (var time in new[] { MapPreviewTime.Morning, MapPreviewTime.Day, MapPreviewTime.Evening, MapPreviewTime.Night })
            service.Register(section, new() { RetainedAsset = "MPS_VIRIDIAN_FOREST", DurationFrames = (ushort)(12 + (int)time) }, time);
        byte[] tiles = Enumerable.Repeat((byte)0x11, 32).ToArray(), tilemap = new byte[2048], palette = new byte[96];
        for (int i = 0; i < tilemap.Length; i += 2) { tilemap[i] = 0; tilemap[i + 1] = 0xD0; }
        palette[2] = 0x1F; // One red RGB555 tile, consumed by the real decompressor and palette loader.
        service.Register(townSection, new() { Graphics = new(tiles, tilemap, palette), ShowMapName = false, DurationFrames = 2 });
        game.Config.ConfigureNamed("MPS_ENABLE_MAP_PREVIEWS", "TRUE");
        Relocations.Freeze();
        Assert.Equal(1u, Call("ShouldRunMapPreview"));
        var record = game.Layout.Struct("MapPreviewScreen");
        var selections = new List<object>();
        foreach (var (time, duration) in new[] { ("TIME_MORNING", 13u), ("TIME_DAY", 14u), ("TIME_EVENING", 15u), ("TIME_NIGHT", 16u) })
        {
            uint pointer = Call("ADMG_GetRegisteredMapPreview", section, Named(time));
            Assert.NotEqual(0u, pointer);
            Assert.Equal(duration, record.Access("duration").ReadUInt(pointer));
            selections.Add(new { time, duration, pointer });
        }
        uint currentTime = Call("GetTimeOfDay");
        uint selected = Call("ADMG_GetRegisteredMapPreview", section, currentTime);
        uint selectedDuration = record.Access("duration").ReadUInt(selected);
        Assert.Equal(selectedDuration, Call("MapPreview_GetDuration", section));

        var names = new List<string>(); var removed = new List<uint>(); var loaded = new List<uint>();
        game.Functions.Wrap("AddTextPrinterParameterized4", (call, next) => { names.Add(ReadSummaryPrinterText(call.Argument(8))); next(); });
        game.Functions.Hook("RemoveWindow", call => removed.Add(call.Argument(0)));
        game.Functions.Wrap("DecompressAndCopyTileDataToVram", (call, next) => { loaded.Add(call.Argument(1)); next(); });
        uint main = game.Symbols.Address("gMain"), callback = main + (uint)game.Layout.Struct("Main")["callback2"].Offset;
        uint newKeys = main + (uint)game.Layout.Struct("Main")["newKeys"].Offset;
        uint heldKeys = main + (uint)game.Layout.Struct("Main")["heldKeys"].Offset;
        uint vblank = main + (uint)game.Layout.Struct("Main")["vblankCallback"].Offset;
        void Step(bool scripted, ushort keys = 0)
        {
            Memory.Write16(newKeys, keys); Memory.Write16(heldKeys, keys);
            uint current = Memory.Read32(callback);
            if (scripted && current != 0 && (current & ~1u) != (game.Symbols.Address("CB2_Overworld") & ~1u))
                GuestCall.Invoke(context, "map preview native callback", Recomp.LookupFunc(current), []);
            else
            {
                if (scripted) Call("CB2_MapPreviewScript");
                else { Call("RunTasks"); Call("DoScheduledBgTilemapCopiesToVram"); Call("UpdatePaletteFade"); }
            }
            uint handler = Memory.Read32(vblank);
            if (handler != 0) GuestCall.Invoke(context, "map preview native VBlank", Recomp.LookupFunc(handler), []);
            Call("CopyBufferedValuesToGpuRegs"); Call("ProcessDma3Requests");
        }
        void Idle()
        {
            Call("ScriptContext_Init"); Call("UnlockPlayerFieldControls");
            Call("SetMainCallback2", game.Symbols.Address("CB2_Overworld") | 1u);
            Assert.True(game.IsFieldIdle(context));
        }
        Idle();
        // This is the exact shared native entry consumer called by LoadMapInStepsLocal's preview stage.
        Assert.Equal(1u, Call("ADMG_TryStartAutomaticMapPreview"));
        Assert.True(service.IsActive(context));
        int automaticSteps = 0;
        while (service.IsActive(context) && automaticSteps++ < 600) Step(false);
        Assert.False(service.IsActive(context));
        Assert.Contains(record.Access("tilesptr").ReadUInt(selected), loaded);
        Assert.Contains(names, name => name.Contains("101", StringComparison.Ordinal));
        Assert.Single(removed);
        Assert.Equal(fieldTilemap, Call("GetBgTilemapBuffer", 0));
        Assert.Equal(0u, Call("ArePlayerFieldControlsLocked"));
        var results = new List<object> { new { scene = "automatic-native-transition", automaticSteps, selectedDuration, names = names.ToArray() } };

        // Explicit preview: wait for the actual scene's input state, then close with B.
        Idle(); names.Clear(); removed.Clear();
        MapPreviewRequest request = service.Request(section);
        Assert.Equal(MapPreviewRequestState.Queued, request.State);
        Call("Overworld_SendKeysToLinkIsRunning"); Assert.Equal(MapPreviewRequestState.Active, request.State);
        uint task = Call("FindTaskIdByFunc", game.Symbols.Address("Task_MapPreviewScreen_Script") | 1u);
        uint taskState = game.Symbols.Address("gTasks") + task * (uint)game.Layout.Struct("Task").Size + (uint)game.Layout.Struct("Task")["data"].Offset;
        int startSteps = 0;
        while (Memory.Read16(taskState) != 3 && request.State == MapPreviewRequestState.Active && startSteps++ < 300) Step(true);
        Assert.Equal((ushort)3, Memory.Read16(taskState));
        Assert.False(request.Cancel()); Step(true, 2);
        int closeSteps = 0;
        while (request.State == MapPreviewRequestState.Active && closeSteps++ < 300) Step(true);
        Assert.Equal(MapPreviewRequestState.Completed, request.State); Assert.Null(request.Failure);
        Assert.False(service.IsActive(context)); Assert.Single(removed);
        Assert.Equal(fieldTilemap, Call("GetBgTilemapBuffer", 0));
        Assert.Equal(game.Symbols.Address("CB2_ReturnToField") & ~1u, Memory.Read32(callback) & ~1u);
        results.Add(new { scene = "scripted-B-button", startSteps, closeSteps, state = request.State.ToString(), names = names.ToArray() });

        // Custom assets, hidden name and configured short duration: let native timing finish naturally.
        Idle(); names.Clear(); removed.Clear(); loaded.Clear();
        request = service.Request(townSection); Call("Overworld_SendKeysToLinkIsRunning");
        Assert.Equal(MapPreviewRequestState.Active, request.State);
        int durationSteps = 0;
        while (request.State == MapPreviewRequestState.Active && durationSteps++ < 300) Step(true);
        Assert.Equal(MapPreviewRequestState.Completed, request.State); Assert.Null(request.Failure);
        Assert.Empty(names); Assert.Empty(removed); Assert.Single(loaded);
        Assert.Equal((byte)0x10, Memory.Read8(loaded[0])); // Custom tiles were placed as native LZ77 data.
        Assert.False(service.IsActive(context)); Assert.Equal(fieldTilemap, Call("GetBgTilemapBuffer", 0));
        results.Add(new { scene = "custom-assets-hidden-name-duration", durationSteps, duration = 2, state = request.State.ToString() });
        string path = Environment.GetEnvironmentVariable("EE_R38_MAP_PREVIEW_REPORT") ?? Path.Combine(work, "worker-output", "map-preview-native.json");
        Assert.False(File.Exists(path), "Use a fresh map-preview report path.");
        File.WriteAllText(path, JsonSerializer.Serialize(new { status = "PASS", selections, results,
            realSceneLifecycle = true, ownedReturnCallback = true, nativeConsumersReplaced = false,
            limitation = "Native resource, input, printer and callback results; no screenshots or pixel/host-window qualification." }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
