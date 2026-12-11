using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class MapPreviewTests
{
    private static readonly string[] FixtureFunctions = ["ADMG_GetRegisteredMapPreview", "ADMG_GetRetainedMapPreview", "ADMG_RequestMapPreview",
        "ADMG_IsMapPreviewActive", "SetMainCallback2", "CB2_ReturnToField", "UnlockPlayerFieldControls", "CB2_Overworld",
        "Overworld_SendKeysToLinkIsRunning", "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked"];
    private static SdkLayout Layout(string fixture) => SdkLayout.From(TestDescriptors.Edited(root =>
    {
        foreach (var (name, value) in new[] { ("TIME_MORNING", 51), ("TIME_DAY", 52), ("TIME_EVENING", 53), ("TIME_NIGHT", 54),
            ("MPS_TYPE_FADE_IN", 1), ("MPS_VIRIDIAN_FOREST", 12), ("ADMG_MAP_PREVIEW_STARTED", 101), ("ADMG_MAP_PREVIEW_BUSY", 102),
            ("ADMG_MAP_PREVIEW_MISSING", 103), ("ADMG_MAP_PREVIEW_FIELD_NOT_IDLE", 104), ("ADMG_MAP_PREVIEW_TASK_CAPACITY", 105) })
            root["constants"]![name] = value;
        root["ids"]!["mapPreviewAssets"] = new JsonObject { ["names"] = new JsonObject { ["MPS_VIRIDIAN_FOREST"] = 12 } };
        foreach (var (name, prototype) in new[] { ("ADMG_GetRegisteredMapPreview", "(u32,u32)->ptr"),
            ("ADMG_GetRetainedMapPreview", "(u32)->ptr"), ("ADMG_RequestMapPreview", "(u32,ptr)->u32"), ("ADMG_IsMapPreviewActive", "()->u32"),
            ("SetMainCallback2", "(ptr)->void"), ("CB2_ReturnToField", "()->void"), ("UnlockPlayerFieldControls", "()->void"),
            ("CB2_Overworld", "()->void"), ("Overworld_SendKeysToLinkIsRunning", "()->void"),
            ("ScriptContext_IsEnabled", "()->u8"), ("ArePlayerFieldControlsLocked", "()->u8") })
            root["functions"]![name] = TestDescriptors.Prototype(prototype);
        // MapPreviewScreen is build 46's own (24 bytes; type, usesAllPalettes and nameDisabled are bit fields of byte 4)
        FixtureFunctionAliases.Add(root, fixture, FixtureFunctions);
    }));
    private static SyntheticGame Native(string name) => SyntheticGame.Load(new GameLoadContext(name), SyntheticGame.Source([("gMain", 0x03001000u)], new (string Name, uint Address, string Body)[] {
        ("ADMG_GetRegisteredMapPreview", 0x08196000u, "ctx.R0 = 0;"),
        ("ADMG_GetRetainedMapPreview", 0x08196010u, "Seen[0] = ctx.R0; ctx.R0 = 0x0200A000;"),
        ("ADMG_RequestMapPreview", 0x08196020u, "Seen[1]++; Seen[2] = ctx.R0; Seen[3] = ctx.R1; ctx.R0 = Seen[4];"),
        ("ADMG_IsMapPreviewActive", 0x08196030u, "ctx.R0 = 0;"),
        ("SetMainCallback2", 0x08196040u, "Seen[5] = ctx.R0;"), ("CB2_ReturnToField", 0x08196050u, ""),
        ("UnlockPlayerFieldControls", 0x08196060u, "Seen[6]++;"), ("CB2_Overworld", 0x08196070u, ""),
        ("Overworld_SendKeysToLinkIsRunning", 0x08196080u, ""),
        ("ScriptContext_IsEnabled", 0x08196090u, "ctx.R0 = 0;"), ("ArePlayerFieldControlsLocked", 0x081960A0u, "ctx.R0 = 0;"),
    }.Select(function => (FixtureFunctionAliases.Prefix(name) + function.Name, function.Address, function.Body))));

    [Fact]
    public void LoadedOwnersSelectExactTimesBeforeFallbackAndUseMeasuredRecordFields()
    {
        Relocations.Reset();
        const string fixture = "preview-owned-selection";
        var native = Native(fixture); var layout = Layout(fixture);
        ExpansionGame? first = null, second = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        for (uint i = 0; i < 24; i++) Memory.Write8(0x0200A000 + i, 0);
        Memory.Write32(0x0200A008, 0x08000100); Memory.Write32(0x0200A00C, 0x08000200); Memory.Write32(0x0200A010, 0x08000300);
        first!.MapPreviews.Register(777, new() { RetainedAsset = "MPS_VIRIDIAN_FOREST", ShowMapName = false, DurationFrames = 60 });
        second!.MapPreviews.Register(777, new() { RetainedAsset = "MPS_VIRIDIAN_FOREST", ShowMapName = true, DurationFrames = 8 }, MapPreviewTime.Night);
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
        {
            uint day = first.Functions.Call(context, "ADMG_GetRegisteredMapPreview", 777, 52);
            uint night = first.Functions.Call(context, "ADMG_GetRegisteredMapPreview", 777, 54);
            Assert.NotEqual(0u, day); Assert.NotEqual(day, night);
            var record = layout.Struct("MapPreviewScreen");
            Assert.Equal(60u, record.Access("duration").ReadUInt(day));
            Assert.Equal(8u, record.Access("duration").ReadUInt(night));
            Assert.Equal(1u, record.Access("nameDisabled").ReadUInt(day));
            Assert.Equal(0u, record.Access("nameDisabled").ReadUInt(night));
            Assert.Equal(777u, record.Access("mapsec").ReadUInt(night));
            Assert.Equal(0x08000100u, record.Access("tilesptr").ReadUInt(night));
            Assert.Equal(0u, first.Functions.Call(context, "ADMG_GetRegisteredMapPreview", 778, 54).Value);
        });
    }

    [Fact]
    public void AResetKeepsTheRegisteredRecordTheGameWasGivenAndCancelsRequestsFromAnyThread()
    {
        Relocations.Reset();
        const string fixture = "preview-reset";
        var native = Native(fixture); var layout = Layout(fixture); ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        for (uint i = 0; i < 24; i++) Memory.Write8(0x0200A000 + i, 0);
        game!.MapPreviews.Register(777, new() { RetainedAsset = "MPS_VIRIDIAN_FOREST", DurationFrames = 60 });
        uint before = 0;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => before = game.Functions.Call(context, "ADMG_GetRegisteredMapPreview", 777, 52));
        Assert.NotEqual(0u, before);

        // Requests made from many threads at once are all tracked, so the reset cancels every one of them
        var requests = new MapPreviewRequest[2000];
        Parallel.For(0, requests.Length, i => requests[i] = game.MapPreviews.Request(777));
        typeof(Mod).GetMethod("OnResetting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(game.Mod), null);
        Assert.All(requests, request => Assert.Equal(MapPreviewRequestState.Cancelled, request.State));

        // The game keeps the pointer it was given: the record is still allocated, unchanged, and handed out again
        Assert.NotNull(NativeMemory.OwnerOf(before));
        Assert.Equal(60u, layout.Struct("MapPreviewScreen").Access("duration").ReadUInt(before));
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            Assert.Equal(before, game.Functions.Call(context, "ADMG_GetRegisteredMapPreview", 777, 52).Value));
    }

    [Fact]
    public void RequestRemainsActiveUntilItsOwnedNativeReturnCallbackAndQueuedCancellationDoesNotOpen()
    {
        Relocations.Reset();
        const string fixture = "preview-owned-request";
        var native = Native(fixture); var layout = Layout(fixture); ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        for (uint i = 0; i < layout.Struct("Main").Size; i++) Memory.Write8(0x03001000 + i, 0);
        Memory.Write32(layout.Access("Main", "callback2").AddressIn(0x03001000), 0x08196071);
        var cancelled = game!.MapPreviews.Request(777); Assert.True(cancelled.Cancel());
        var request = game.MapPreviews.Request(777); Assert.Equal(MapPreviewRequestState.Queued, request.State);
        native.Seen[4] = 101;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
        {
            game.Functions.Call(context, "Overworld_SendKeysToLinkIsRunning");
            Assert.Equal(1u, native.Seen[1]); Assert.Equal(MapPreviewRequestState.Active, request.State);
            Assert.False(request.Cancel());
            GuestCall.Invoke(context, "owned preview return", Recomp.LookupFunc(native.Seen[3]), []);
            Assert.Equal(MapPreviewRequestState.Completed, request.State);
            Assert.Equal(0x08196051u, native.Seen[5]); Assert.Equal(1u, native.Seen[6]);
        });
    }
}
