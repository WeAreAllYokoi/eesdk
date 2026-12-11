using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed partial class ManualOverworldEncounterTests
{
    private static SdkLayout Layout(string fixture, bool includeSpawn = true, Action<JsonObject>? edit = null) => SdkLayout.From(TestDescriptors.Edited(root =>
    {
        root["constants"]!["OWE_ANY"] = 0;
        root["constants"]!["OWE_GENERATED"] = 1;
        root["constants"]!["OWE_MANUAL"] = 2;
        root["constants"]!["ADMG_OWE_REQUEST_SPAWNED"] = 101;
        root["constants"]!["ADMG_OWE_REQUEST_REMOVED"] = 102;
        root["constants"]!["ADMG_OWE_REQUEST_FIELD_NOT_IDLE"] = 103;
        root["constants"]!["ADMG_OWE_REQUEST_UNAVAILABLE"] = 104;
        root["constants"]!["ADMG_OWE_REQUEST_MISSING_TEMPLATE"] = 105;
        root["constants"]!["ADMG_OWE_REQUEST_INVALID_TEMPLATE"] = 106;
        root["constants"]!["ADMG_OWE_REQUEST_HIDDEN_BY_FLAG"] = 107;
        root["constants"]!["ADMG_OWE_REQUEST_ALREADY_PRESENT"] = 108;
        root["constants"]!["ADMG_OWE_REQUEST_POSITION_UNAVAILABLE"] = 109;
        root["constants"]!["ADMG_OWE_REQUEST_OBJECT_CAPACITY"] = 110;
        root["constants"]!["ADMG_OWE_REQUEST_SPRITE_CAPACITY"] = 111;
        root["constants"]!["ADMG_OWE_REQUEST_PALETTE_CAPACITY"] = 112;
        root["constants"]!["ADMG_OWE_REQUEST_TILE_CAPACITY"] = 113;
        root["constants"]!["ADMG_OWE_REQUEST_NO_ENCOUNTER_DATA"] = 114;
        root["constants"]!["ADMG_OWE_REQUEST_GRAPHICS_UNAVAILABLE"] = 115;
        root["constants"]!["ADMG_OWE_REQUEST_SPAWN_FAILED"] = 116;
        root["constants"]!["ADMG_OWE_REQUEST_WRONG_MAP"] = 117;
        root["constants"]!["ADMG_OWE_REQUEST_NOT_PRESENT"] = 118;
        root["constants"]!["ADMG_OWE_REQUEST_INVALID_REQUEST"] = 119;
        foreach (string name in new[] { "ADMG_OverworldEncountersAvailable", "ADMG_OverworldEncountersEnabled" })
            root["functions"]![name] = TestDescriptors.Prototype("()->u32");
        root["functions"]!["GetNumberOfActiveOWEs"] = TestDescriptors.Prototype("(u32)->u32");
        if (includeSpawn) root["functions"]!["ADMG_SpawnManualOverworldEncounter"] = TestDescriptors.Prototype("(u32,s32,s32,u32,ptr)->u32");
        else root["functions"]!.AsObject().Remove("ADMG_SpawnManualOverworldEncounter");   // build 46 has it
        root["functions"]!["ADMG_RemoveManualOverworldEncounter"] = TestDescriptors.Prototype("(u32,u32,u32)->u32");
        foreach (string name in new[] { "CB2_Overworld", "Overworld_SendKeysToLinkIsRunning" })
            root["functions"]![name] = TestDescriptors.Prototype("()->void");
        foreach (string name in new[] { "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked" })
            root["functions"]![name] = TestDescriptors.Prototype("()->u8");
        // Reordered result fields prove the SDK reads measured positions rather than the native source layout.
        root["structs"]!["ADMG_ManualEncounterResult"] = new JsonObject
        {
            ["size"] = 28, ["align"] = 4,
            ["fields"] = new JsonArray(new[] { ("status", 24), ("objectEventId", 4), ("localId", 8), ("mapId", 12), ("species", 0), ("level", 20) }
                .Select(f => (JsonNode)new JsonObject { ["name"] = f.Item1, ["type"] = "u32", ["kind"] = "uint", ["offset"] = f.Item2, ["size"] = 4 }).ToArray()),
        };
        edit?.Invoke(root);
        FixtureFunctionAliases.Add(root, fixture, ManualFixtureFunctions);
    }));
    private static readonly string[] ManualFixtureFunctions = ["ADMG_OverworldEncountersAvailable", "ADMG_OverworldEncountersEnabled", "GetNumberOfActiveOWEs", "CB2_Overworld", "Overworld_SendKeysToLinkIsRunning", "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked", "ADMG_SpawnManualOverworldEncounter", "ADMG_RemoveManualOverworldEncounter", "ADMG_ComposeMapObjectHeader"];

    private static SyntheticGame Native(string name) => SyntheticGame.Load(new GameLoadContext(name), SyntheticGame.Source([("gMain", 0x03001000u)], new (string Name, uint Address, string Body)[] {
        ("ADMG_OverworldEncountersAvailable", 0x08192000u, "ctx.R0 = 1;"),
        ("ADMG_OverworldEncountersEnabled", 0x08192010u, "ctx.R0 = 0;"),
        ("GetNumberOfActiveOWEs", 0x08192020u, "ctx.R0 = 0;"),
        ("CB2_Overworld", 0x08192030u, ""),
        ("Overworld_SendKeysToLinkIsRunning", 0x08192040u, ""),
        ("ScriptContext_IsEnabled", 0x08192050u, "ctx.R0 = 0;"),
        ("ArePlayerFieldControlsLocked", 0x08192060u, "ctx.R0 = 0;"),
        ("ADMG_SpawnManualOverworldEncounter", 0x08192070u,
            "Seen[1]++; Seen[2] = ctx.R0; Seen[3] = ctx.R1; Seen[4] = ctx.R2; Seen[5] = ctx.R3; uint output = Memory.Read32(ctx.R13); Memory.Write32(output + 24, Seen[0]); Memory.Write32(output + 4, 4); Memory.Write32(output + 8, ctx.R0); Memory.Write32(output + 12, 0x123456); Memory.Write32(output, 25); Memory.Write32(output + 20, 10); ctx.R0 = Seen[0];"),
        ("ADMG_RemoveManualOverworldEncounter", 0x08192080u, "Seen[7]++; Seen[8] = ctx.R0; Seen[9] = ctx.R1; Seen[10] = ctx.R2; ctx.R0 = Seen[6];"),
        ("ADMG_ComposeMapObjectHeader", 0x08192090u, "ctx.R0 = ctx.R1;"),
    }.Select(f => (FixtureFunctionAliases.Prefix(name) + f.Name, f.Address, f.Body))));

    [Fact]
    public void MissingManualAdapterIsRefusedBeforeARequest()
    {
        var native = Native("recipe38-manual-owe-missing");
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), Layout("recipe38-manual-owe-missing", false), native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        var game = attached!;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            Assert.Contains("ADMG_SpawnManualOverworldEncounter", Assert.Throws<InvalidOperationException>(() => game.OverworldEncounters.SpawnManual(context, new(17))).Message));
        Assert.Equal(0u, native.Seen[1]);
    }

    [Fact]
    public void ImmediateResultsDistinguishRefusalFromCreatedObjectsAndPreserveOwnerAndMapForRemoval()
    {
        var layout = Layout("recipe38-manual-owe-results");
        var native = Native("recipe38-manual-owe-results");
        // AttachCore caches per Mod; fresh loaded owners keep this positive layout independent of the missing-adapter fact.
        ExpansionGame? attachedFirst = null, attachedOther = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attachedFirst = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => attachedOther = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        Assert.True(ModSession.IsLoaded(session[1]));
        var first = attachedFirst!;
        var other = attachedOther!;
        const uint main = 0x03001000;
        int mainSize = layout.Struct("Main").Size;
        Assert.True(Memory.TryGetSpan(main, mainSize, out var before));
        byte[] saved = before.ToArray();
        Relocations.Reset();
        try
        {
            for (int i = 0; i < mainSize; i++) Memory.Write8(main + (uint)i, 0);
            uint callback = layout.Access("Main", "callback2").AddressIn(main);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                var refused = first.OverworldEncounters.SpawnManual(context, new(17));
                Assert.Equal(OverworldEncounterRequestStatus.FieldNotIdle, refused.Status);
                Assert.False(refused.Spawned);
                Assert.Null(refused.Encounter);
                Assert.Equal(0u, native.Seen[1]);
                Assert.Equal(0, first.PendingFieldWork);
                Memory.Write32(callback, 0x08192031);
                native.Seen[0] = 105; // Measured missing-template value, deliberately unrelated to SDK enum ordinal.
                refused = first.OverworldEncounters.SpawnManual(context, new(17));
                Assert.Equal(OverworldEncounterRequestStatus.MissingMapTemplate, refused.Status);
                Assert.False(refused.Spawned);
                Assert.Null(refused.Encounter);
                native.Seen[0] = 101;
                var spawned = first.OverworldEncounters.SpawnManual(context, new(17, new(4, 5)));
                Assert.True(spawned.Spawned);
                var handle = Assert.IsType<ManualOverworldEncounter>(spawned.Encounter);
                Assert.Equal(0x123456u, handle.Map.Value);
                Assert.Equal((byte)17, handle.LocalId);
                Assert.Equal(4u, handle.ObjectEventId);
                Assert.Equal(25u, handle.Species);
                Assert.Equal((byte)10, handle.Level);
                Assert.Equal((17u, 4u, 5u, 1u), (native.Seen[2], native.Seen[3], native.Seen[4], native.Seen[5]));
                Assert.Throws<InvalidOperationException>(() => other.OverworldEncounters.RemoveManual(context, handle));
                native.Seen[6] = 102;
                Assert.Equal(OverworldEncounterRequestStatus.Removed, first.OverworldEncounters.RemoveManual(context, handle));
                Assert.Equal((17u, 0x123456u, 4u), (native.Seen[8], native.Seen[9], native.Seen[10]));
                Memory.Write32(callback, 0);
                Assert.Equal(OverworldEncounterRequestStatus.FieldNotIdle, first.OverworldEncounters.RemoveManual(context, handle));
                Assert.Equal(1u, native.Seen[7]);
            });
        }
        finally
        {
            for (int i = 0; i < saved.Length; i++) Memory.Write8(main + (uint)i, saved[i]);
            Relocations.Reset();
        }
    }
}
