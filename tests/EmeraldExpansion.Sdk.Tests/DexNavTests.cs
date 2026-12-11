using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class DexNavTests
{
    [Fact]
    public void SearchHistoryUsesMeasuredStateAndKeepsDormantValuesIndependentOfGameplay()
    {
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            // A different ID from the current C enum proves the SDK does not embed guest identity numbers.
            root["constants"]!["ADMG_FEATURE_STATE_DEXNAV_SEARCH_LEVELS"] = 37;
            root["constants"]!["ADMG_FEATURE_STATE_DEXNAV_SELECTION"] = 39;
            root["constants"]!["ENCOUNTER_TYPE_LAND"] = 10;
            root["constants"]!["ENCOUNTER_TYPE_WATER"] = 20;
            root["constants"]!["ENCOUNTER_TYPE_HIDDEN"] = 30;
            foreach (string name in new[] { "ADMG_DexNavSearchLevelsAvailable", "ADMG_DexNavEnabled", "ADMG_DexNavSelectionAvailable", "ADMG_GetDexNavRegisteredSpecies", "ADMG_GetDexNavRegisteredEnvironment" }) root["functions"]![name] = TestDescriptors.Prototype("()->u32");
            foreach (string name in new[] { "ADMG_GetDexNavSearchLevel", "ADMG_IncrementDexNavSearchLevel", "ADMG_GetEffectiveDexNavSearchLevel", "ADMG_GetFeatureStateCount", "ADMG_ResetFeatureState" })
                root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            root["functions"]!["ADMG_SetDexNavSearchLevel"] = TestDescriptors.Prototype("(u32,u32)->u32");
            root["functions"]!["ADMG_SetDexNavSelection"] = TestDescriptors.Prototype("(u32,u32)->u32");
        }));
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-dexnav-tests"), SyntheticGame.Source([], [
            ("ADMG_DexNavSelectionAvailable", 0x081D0080u, "ctx.R0 = Seen[8];"),
            ("ADMG_GetDexNavRegisteredSpecies", 0x081D0090u, "ctx.R0 = Seen[9];"),
            ("ADMG_GetDexNavRegisteredEnvironment", 0x081D00A0u, "ctx.R0 = Seen[10];"),
            ("ADMG_SetDexNavSelection", 0x081D00B0u, "if (Seen[8] == 1) { Seen[9] = ctx.R0; Seen[10] = ctx.R1; } ctx.R0 = Seen[8];"),
            ("ADMG_DexNavEnabled", 0x081D0070u, "ctx.R0 = Seen[7];"),
            ("ADMG_DexNavSearchLevelsAvailable", 0x081D0000u, "ctx.R0 = Seen[0];"),
            ("ADMG_GetDexNavSearchLevel", 0x081D0010u, "Seen[2] = ctx.R0; ctx.R0 = Seen[0] == 1 ? Seen[3] : uint.MaxValue;"),
            ("ADMG_SetDexNavSearchLevel", 0x081D0020u, "Seen[2] = ctx.R0; if (Seen[0] == 1) Seen[3] = ctx.R1; ctx.R0 = Seen[0];"),
            ("ADMG_IncrementDexNavSearchLevel", 0x081D0030u, "Seen[2] = ctx.R0; if (Seen[0] == 1) Seen[3]++; ctx.R0 = Seen[0];"),
            ("ADMG_GetEffectiveDexNavSearchLevel", 0x081D0040u, "Seen[2] = ctx.R0; ctx.R0 = Seen[4] == 1 ? Seen[3] : 0;"),
            ("ADMG_GetFeatureStateCount", 0x081D0050u, "Seen[5] = ctx.R0; ctx.R0 = 70001;"),
            ("ADMG_ResetFeatureState", 0x081D0060u, "Seen[5] = ctx.R0; Seen[3] = 0; ctx.R0 = 1;"),
        ]));
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        var history = attached!.DexNav;
        Relocations.Reset();
        try
        {
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.False(history.IsEnabled(context));
                Assert.False(history.SearchLevelsAvailable(context));
                Assert.Throws<InvalidOperationException>(() => history.GetSearchLevel(context, 25));
                Assert.Throws<InvalidOperationException>(() => history.SetSearchLevel(context, 25, 7));
                native.Seen[0] = 1;
                Assert.True(history.SearchLevelsAvailable(context));
                Assert.False(history.IsEnabled(context)); // A data provider does not activate the GUI.
                native.Seen[7] = 1;
                Assert.True(history.IsEnabled(context));
                native.Seen[7] = 0;
                Assert.Equal(70001u, history.SearchLevelCapacity(context));
                Assert.Equal(37u, native.Seen[5]);
                history.SetSearchLevel(context, 70000, 7);
                Assert.Equal(70000u, native.Seen[2]);
                Assert.Equal((byte)7, history.GetSearchLevel(context, 70000));
                Assert.Equal((byte)0, history.EffectiveSearchLevel(context, 70000));
                native.Seen[4] = 1;
                Assert.Equal((byte)7, history.EffectiveSearchLevel(context, 70000));
                history.IncrementSearchLevel(context, 70000);
                Assert.Equal((byte)8, history.GetSearchLevel(context, 70000));
                native.Seen[4] = 0;
                Assert.Equal((byte)0, history.EffectiveSearchLevel(context, 70000));
                Assert.Equal((byte)8, history.GetSearchLevel(context, 70000));
                history.ResetSearchLevels(context);
                Assert.Equal(37u, native.Seen[5]);
                Assert.Equal((byte)0, history.GetSearchLevel(context, 70000));
                Assert.Throws<ArgumentOutOfRangeException>(() => history.GetSearchLevel(context, 0));
                Assert.False(history.SelectionAvailable(context));
                Assert.Throws<InvalidOperationException>(() => history.GetSelection(context));
                Assert.Throws<InvalidOperationException>(() => history.Select(context, 25, DexNavEnvironment.Land));
                native.Seen[8] = 1;
                native.Seen[10] = 10;
                Assert.Null(history.GetSelection(context));
                history.Select(context, 70000, DexNavEnvironment.Water);
                Assert.Equal(70000u, native.Seen[9]);
                Assert.Equal(20u, native.Seen[10]);
                Assert.Equal(new DexNavSelection(70000, DexNavEnvironment.Water), history.GetSelection(context));
                history.Select(context, 25, DexNavEnvironment.Hidden);
                Assert.Equal(30u, native.Seen[10]);
                Assert.Equal(new DexNavSelection(25, DexNavEnvironment.Hidden), history.GetSelection(context));
                Assert.False(history.IsEnabled(context)); // Selection does not enable the scene.
                history.ClearSelection(context);
                Assert.Equal(0u, native.Seen[9]);
                Assert.Equal(10u, native.Seen[10]);
                Assert.Null(history.GetSelection(context));
            });
        }
        finally { Relocations.Reset(); }
    }
}
