using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class DexNavSearchTests
{
    [Fact]
    public void MeasuredSnapshotAndOwnedRequestObserveNativeAcceptanceCancellationAndTimeout()
    {
        string[] states = ["IDLE", "TRACKING", "HIDDEN", "CANCELLED", "TIMED_OUT", "LOST_SIGNAL", "MOVED_TOO_FAST", "ENCOUNTER_READY", "NOT_FOUND", "TOO_DARK", "ALLOCATION_FAILED", "MAP_CHANGED", "DISABLED"];
        string[] statuses = ["STARTED", "DISABLED", "MISSING_BINDINGS", "MISSING_STATE", "FIELD_BUSY", "ALREADY_SEARCHING", "INVALID_SPECIES", "INVALID_ENVIRONMENT", "ALLOCATION_FAILED", "TOO_DARK", "NOT_FOUND"];
        string[] fields = ["species", "environment", "proximity", "tileX", "tileY", "elapsedFrames", "searchLevel", "hiddenSearch", "movementCount", "state"];
        const string fixture = "dexnav_search_fixture";
        string[] fixtureFunctions = ["Overworld_SendKeysToLinkIsRunning", "CB2_Overworld", "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked",
            "ADMG_TryStartDexNavSearch", "ADMG_TryStartRegisteredDexNavSearch", "ADMG_CancelDexNavSearch", "ADMG_ReadDexNavSearch",
            "ADMG_GetDexNavDetectorEnabled", "ADMG_SetDexNavDetectorEnabled", "ADMG_GetDexNavDetectorSteps", "ADMG_AdvanceDexNavSearchStep", "ADMG_AdvanceDexNavDetectorStep",
            "ADMG_DexNavSearchLevelsAvailable", "ADMG_GetDexNavSearchLevel", "ADMG_SetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel",
            "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["ids"]!["dexnavSearchStates"] = new JsonObject { ["source"] = "enum:ADMG_DexNavSearchState", ["names"] = new JsonObject() };
            root["ids"]!["dexnavSearchStartStatuses"] = new JsonObject { ["source"] = "enum:ADMG_DexNavSearchStartStatus", ["names"] = new JsonObject() };
            for (int i = 0; i < states.Length; i++) root["ids"]!["dexnavSearchStates"]!["names"]!["ADMG_DEXNAV_SEARCH_" + states[i]] = 100 + i;
            for (int i = 0; i < statuses.Length; i++) root["ids"]!["dexnavSearchStartStatuses"]!["names"]!["ADMG_DEXNAV_START_" + statuses[i]] = 200 + i;
            root["constants"]!["ADMG_FEATURE_STATE_DEXNAV_SEARCH_LEVELS"] = 37;
            root["constants"]!["ENCOUNTER_TYPE_LAND"] = 40;
            root["constants"]!["ENCOUNTER_TYPE_WATER"] = 41;
            root["constants"]!["ENCOUNTER_TYPE_HIDDEN"] = 42;
            root["constants"]!["DEXNAV_TIMEOUT"] = 15;
            root["structs"]!["ADMG_DexNavSearchSnapshot"] = new JsonObject { ["size"] = 40, ["align"] = 4,
                ["fields"] = new JsonArray(fields.Select((field, index) => (JsonNode)new JsonObject { ["name"] = field,
                    ["type"] = field is "tileX" or "tileY" ? "s32" : "u32", ["kind"] = field is "tileX" or "tileY" ? "int" : "uint", ["offset"] = index * 4, ["size"] = 4 }).ToArray()) };
            foreach (string name in new[] { "ADMG_DexNavSearchLevelsAvailable", "ADMG_TryStartRegisteredDexNavSearch", "ADMG_CancelDexNavSearch", "ADMG_GetDexNavDetectorEnabled", "ADMG_GetDexNavDetectorSteps", "ADMG_AdvanceDexNavSearchStep", "ADMG_AdvanceDexNavDetectorStep" }) root["functions"]![name] = TestDescriptors.Prototype("()->u32");
            foreach (string name in new[] { "ADMG_GetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel", "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState", "ADMG_SetDexNavDetectorEnabled" }) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            foreach (string name in new[] { "ADMG_SetDexNavSearchLevel", "ADMG_TryStartDexNavSearch" }) root["functions"]![name] = TestDescriptors.Prototype("(u32,u32)->u32");
            root["functions"]!["ADMG_ReadDexNavSearch"] = TestDescriptors.Prototype("(ptr)->u32");
            FixtureFunctionAliases.Add(root, fixture, fixtureFunctions);
        }));
        var functions = new List<(string Name, uint Address, string Body)> {
            ("Overworld_SendKeysToLinkIsRunning", 0x081C0000, "ctx.R0 = 0;"), ("CB2_Overworld", 0x081C0010, ""),
            ("ScriptContext_IsEnabled", 0x081C0020, "ctx.R0 = 0;"), ("ArePlayerFieldControlsLocked", 0x081C0030, "ctx.R0 = 0;"),
            ("ADMG_TryStartDexNavSearch", 0x081C0040, "Seen[6] = ctx.R0; Seen[7] = ctx.R1; if (Seen[1] == 200) Seen[0] = 101; ctx.R0 = Seen[1];"),
            ("ADMG_TryStartRegisteredDexNavSearch", 0x081C0050, "Seen[8]++; if (Seen[1] == 200) Seen[0] = 101; ctx.R0 = Seen[1];"),
            ("ADMG_CancelDexNavSearch", 0x081C0060, "Seen[0] = 103; ctx.R0 = 1;"),
            ("ADMG_ReadDexNavSearch", 0x081C0070, "uint p = ctx.R0; Memory.Write32(p, 70000); Memory.Write32(p + 4, 41); Memory.Write32(p + 8, 7); Memory.Write32(p + 12, unchecked((uint)-17)); Memory.Write32(p + 16, 23); Memory.Write32(p + 20, 111); Memory.Write32(p + 24, 9); Memory.Write32(p + 28, 0); Memory.Write32(p + 32, 2); Memory.Write32(p + 36, Seen[0]); ctx.R0 = 1;"),
            ("ADMG_GetDexNavDetectorEnabled", 0x081C0080, "ctx.R0 = Seen[2];"),
            ("ADMG_SetDexNavDetectorEnabled", 0x081C0090, "Seen[2] = ctx.R0; ctx.R0 = 1;"),
            ("ADMG_GetDexNavDetectorSteps", 0x081C00A0, "ctx.R0 = Seen[3];"),
            ("ADMG_AdvanceDexNavSearchStep", 0x081C00B0, "ctx.R0 = 0;"),
            ("ADMG_AdvanceDexNavDetectorStep", 0x081C00C0, "Seen[3]++; ctx.R0 = 0;") };
        uint address = 0x081C0100;
        foreach (string name in new[] { "ADMG_DexNavSearchLevelsAvailable", "ADMG_GetDexNavSearchLevel", "ADMG_SetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel", "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState" })
        { functions.Add((name, address, "ctx.R0 = 1;")); address += 0x10; }
        var native = SyntheticGame.Load(new GameLoadContext("dexnav-search-sdk"), SyntheticGame.Source([("gMain", 0x03001000)], functions.Select(function => (FixtureFunctionAliases.Prefix(fixture) + function.Name, function.Address, function.Body))));
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        var game = attached!;
        void Boundary() => Threads.Run(() => native.Function(FixtureFunctionAliases.Prefix(fixture) + "Overworld_SendKeysToLinkIsRunning")(new RecompContext { R13 = 0x03007E00 }));
        Memory.Write32(0x03001004, 0x081C0011);
        Memory.Write8(0x03001439, 0);
        native.Seen[0] = 101;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
        {
            for (int i = 0; i < 2; i++)
            {
                var snapshot = game.DexNav.SearchSnapshot(context);
                Assert.Equal(DexNavSearchState.Tracking, snapshot.State);
                Assert.Equal((70000u, (DexNavEnvironment?)DexNavEnvironment.Water, -17, 23), (snapshot.Species, snapshot.Environment, snapshot.TileX, snapshot.TileY));
                Assert.Equal(0x03007E00u, context.Registers.R13); // Every snapshot returns its temporary stack reservation.
            }
            game.DexNav.SetDetectorEnabled(context, true);
            Assert.True(game.DexNav.DetectorEnabled(context));
            Assert.False(game.DexNav.AdvanceDetectorStep(context));
            Assert.Equal(1u, game.DexNav.DetectorSteps(context));
        });
        native.Seen[1] = 204;
        var request = game.DexNav.RequestSearch(new(70000, DexNavEnvironment.Water));
        Boundary();
        Assert.Equal(DexNavSearchRequestState.Queued, request.State);
        Assert.Equal(DexNavSearchStartStatus.FieldBusy, request.StartStatus);
        native.Seen[1] = 200;
        Boundary();
        Assert.Equal(DexNavSearchRequestState.Active, request.State);
        Assert.Equal((70000u, 41u), (native.Seen[6], native.Seen[7]));
        Assert.True(request.Cancel()); Boundary();
        Assert.Equal(DexNavSearchRequestState.Cancelled, request.State);
        Assert.Equal(DexNavSearchState.Cancelled, request.Snapshot!.State);
        var timedOut = game.DexNav.RequestRegisteredSearch(); Boundary();
        Assert.Equal(1u, native.Seen[8]);
        native.Seen[0] = 104; Boundary();
        Assert.Equal(DexNavSearchRequestState.Finished, timedOut.State);
        Assert.Equal(DexNavSearchState.TimedOut, timedOut.Snapshot!.State);
        native.Seen[1] = 201;
        var disabled = game.DexNav.RequestRegisteredSearch(); Boundary();
        Assert.Equal(DexNavSearchRequestState.Rejected, disabled.State);
        Assert.Equal(DexNavSearchStartStatus.Disabled, disabled.StartStatus);
    }
}
