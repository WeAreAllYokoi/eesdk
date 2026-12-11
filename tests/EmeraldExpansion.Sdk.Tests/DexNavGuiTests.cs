using System.Text.Json.Nodes;
using System.Reflection;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>SDK lifecycle coverage with a synthetic adapter; this does not qualify native graphics or field-search execution.</summary>
public sealed class DexNavGuiTests
{
    [Fact]
    public void RequestWaitsForAcceptanceAndActualOwnedReturnAndKeepsSearchSelectionDistinct()
    {
        string[] statuses = ["STARTED", "DISABLED", "MISSING_BINDINGS", "MISSING_STATE", "FIELD_BUSY", "ALLOCATION_FAILED", "INVALID_CALLBACK"];
        string[] results = ["PENDING", "CLOSED", "SEARCH_SELECTED", "SETUP_FAILED"];
        const string fixture = "dexnav_gui_fixture";
        string[] fixtureFunctions = ["Overworld_SendKeysToLinkIsRunning", "CB2_Overworld", "CB2_ReturnToField", "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked", "SetMainCallback2", "ADMG_TryOpenDexNavGui", "ADMG_GetDexNavGuiResult", "ADMG_GetDexNavGuiExitSpecies", "ADMG_GetDexNavGuiExitEnvironment", "ADMG_DexNavSearchLevelsAvailable", "ADMG_GetDexNavSearchLevel", "ADMG_SetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel", "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["ids"]!["dexnavGuiOpenStatuses"] = new JsonObject { ["source"] = "enum:ADMG_DexNavGuiOpenStatus", ["names"] = new JsonObject() };
            root["ids"]!["dexnavGuiResults"] = new JsonObject { ["source"] = "enum:ADMG_DexNavGuiResult", ["names"] = new JsonObject() };
            for (int i = 0; i < statuses.Length; i++) root["ids"]!["dexnavGuiOpenStatuses"]!["names"]!["ADMG_DEXNAV_GUI_" + statuses[i]] = 10 + i;
            for (int i = 0; i < results.Length; i++) root["ids"]!["dexnavGuiResults"]!["names"]!["ADMG_DEXNAV_GUI_" + results[i]] = 30 + i;
            root["constants"]!["ENCOUNTER_TYPE_LAND"] = 40;
            root["constants"]!["ENCOUNTER_TYPE_WATER"] = 41;
            root["constants"]!["ENCOUNTER_TYPE_HIDDEN"] = 42;
            root["constants"]!["ADMG_FEATURE_STATE_DEXNAV_SEARCH_LEVELS"] = 37;
            foreach (string name in new[] { "ADMG_DexNavSearchLevelsAvailable", "ADMG_GetDexNavGuiResult", "ADMG_GetDexNavGuiExitSpecies", "ADMG_GetDexNavGuiExitEnvironment" }) root["functions"]![name] = TestDescriptors.Prototype("()->u32");
            foreach (string name in new[] { "ADMG_GetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel", "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState" }) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            root["functions"]!["ADMG_SetDexNavSearchLevel"] = TestDescriptors.Prototype("(u32,u32)->u32");
            root["functions"]!["ADMG_TryOpenDexNavGui"] = TestDescriptors.Prototype("(ptr)->u32");
            root["functions"]!["SetMainCallback2"] = TestDescriptors.Prototype("(ptr)->void");
            root["functions"]!["CB2_ReturnToField"] = TestDescriptors.Prototype("()->void");
            FixtureFunctionAliases.Add(root, fixture, fixtureFunctions);
        }));
        var functions = new List<(string Name, uint Address, string Body)> {
            ("Overworld_SendKeysToLinkIsRunning", 0x081E0000, "ctx.R0 = 0;"),
            ("CB2_Overworld", 0x081E0010, ""),
            ("CB2_ReturnToField", 0x081E0020, ""),
            ("ScriptContext_IsEnabled", 0x081E0030, "ctx.R0 = 0;"),
            ("ArePlayerFieldControlsLocked", 0x081E0040, "ctx.R0 = 0;"),
            ("SetMainCallback2", 0x081E0050, "Seen[5] = ctx.R0; Memory.Write32(0x03001004, ctx.R0);"),
            ("ADMG_TryOpenDexNavGui", 0x081E0060, "Seen[1]++; Seen[2] = ctx.R0; if (Seen[0] == 10) Memory.Write32(0x03001004, 0x08F00001); ctx.R0 = Seen[0];"),
            ("ADMG_GetDexNavGuiResult", 0x081E0070, "ctx.R0 = Seen[3];"),
            ("ADMG_GetDexNavGuiExitSpecies", 0x081E0080, "ctx.R0 = 70000;"),
            ("ADMG_GetDexNavGuiExitEnvironment", 0x081E0090, "ctx.R0 = 41;") };
        uint address = 0x081E0100;
        foreach (string name in new[] { "ADMG_DexNavSearchLevelsAvailable", "ADMG_GetDexNavSearchLevel", "ADMG_SetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel", "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState" })
        { functions.Add((name, address, "ctx.R0 = 1;")); address += 0x10; }
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-dexnav-gui-tests"), SyntheticGame.Source([("gMain", 0x03001000)], functions.Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => { attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false); });
        Assert.Empty(session.Errors);
        var game = attached!;
        void Field(bool idle = true) { Memory.Write32(0x03001004, idle ? 0x081E0011u : 0x08F00001u); Memory.Write8(0x03001439, 0); }
        void Boundary() => Threads.Run(() => native.Function(FixtureFunctionAliases.Prefix(fixture) + "Overworld_SendKeysToLinkIsRunning")(new RecompContext { R13 = 0x03007E00 }));
        void Return(uint result) { native.Seen[3] = result; Threads.Run(() => Recomp.LookupFunc(native.Seen[2])(new RecompContext { R13 = 0x03007E00 })); }
        void Reset() => typeof(Mod).GetMethod("OnResetting", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(game.Mod), null);
        try
        {
            Field(false);
            var cancelled = game.DexNav.RequestGui();
            var request = game.DexNav.RequestGui();
            Assert.True(cancelled.Cancel());
            Boundary();
            Assert.Equal(DexNavGuiRequestState.Queued, request.State);
            Assert.Equal(0u, native.Seen[1]);
            Field();
            native.Seen[0] = 14; // Measured FIELD_BUSY, not the C enum ordinal.
            Boundary();
            Assert.Equal(DexNavGuiRequestState.Queued, request.State);
            Assert.Equal(DexNavGuiOpenStatus.FieldBusy, request.OpenStatus);
            Assert.Equal(1u, native.Seen[1]); // Retry waits for the next frame.
            native.Seen[0] = 10;
            Boundary();
            Assert.Equal(DexNavGuiRequestState.Active, request.State);
            Assert.Null(request.Result);
            Assert.False(request.Cancel());
            var waiting = game.DexNav.RequestGui();
            Boundary();
            Assert.Equal(DexNavGuiRequestState.Queued, waiting.State);
            Return(32);
            Assert.Equal(DexNavGuiRequestState.Completed, request.State);
            Assert.Equal(DexNavGuiResult.SearchSelected, request.Result);
            Assert.Equal(new DexNavSelection(70000, DexNavEnvironment.Water), request.SearchSelection);
            Assert.Equal(0x081E0021u, native.Seen[5]);
            Assert.Equal(DexNavGuiRequestState.Queued, waiting.State);
            Field(); Boundary(); Return(31);
            Assert.Equal(DexNavGuiResult.Closed, waiting.Result);
            Assert.Null(waiting.SearchSelection);
            Field(); var setup = game.DexNav.RequestGui(); Boundary(); Return(33);
            Assert.Equal(DexNavGuiRequestState.Rejected, setup.State);
            Assert.Equal(DexNavGuiResult.SetupFailed, setup.Result);
            foreach (uint status in new uint[] { 11, 12, 13, 15, 16 })
            {
                Field(); native.Seen[0] = status;
                var rejected = game.DexNav.RequestGui(); Boundary();
                Assert.Equal(DexNavGuiRequestState.Rejected, rejected.State);
                Assert.NotNull(rejected.Failure);
            }
            Field(); native.Seen[0] = 10;
            var active = game.DexNav.RequestGui(); Boundary();
            var queued = game.DexNav.RequestGui(); Reset();
            Assert.Equal(DexNavGuiRequestState.Cancelled, active.State);
            Assert.Equal(DexNavGuiRequestState.Cancelled, queued.State);
        }
        finally { Reset(); Field(); }
    }
}
