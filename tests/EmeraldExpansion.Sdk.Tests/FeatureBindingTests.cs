using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

// Flag and variable options of include/config (B_FLAG_*, B_VAR_*, ...), selected through game.Config by their source names.
public sealed class FeatureBindingTests
{
    [Fact]
    public void MissingBindingsAndWrongStorageRegionsFailBeforeAnyClaim()
    {
        var game = SdkTestHost.Game(TestMods.Get("sdk-test-binding-a"), FakeGame.Layout, FakeGame.Game.Binding, false);
        Assert.Contains("ADMG_GetFeatureBinding", Assert.Throws<InvalidOperationException>(() => game.Config.Configure("B_FLAG_AI_VS_AI_BATTLE", 1)).Message);
        Assert.Equal(55, GameFeatureBindings.All.Distinct().Count()); // 46, plus the nine of the 2026-10-23 reservation extension
        Assert.Throws<NotSupportedException>(() => game.Config.Describe("B_FLAG_NOT_AN_OPTION"));
        var bad = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            TestDescriptors.RemoveConstants(root, "ADMG_BINDING_");
            root["constants"]!["ADMG_BINDING_KIND_FLAG"] = 7;
            root["constants"]!["ADMG_BINDING_KIND_VAR"] = 13;
            root["constants"]!["ADMG_BINDING_B_FLAG_AI_VS_AI_BATTLE"] = 1;
            foreach (string name in Functions) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
        }));
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-binding-bad-storage"), SyntheticGame.Source([],
            Functions.Select((name, i) => (name, 0x081C0000u + (uint)i * 16, "ctx.R0 = 0;")).ToArray()));
        var error = Assert.Throws<InvalidDataException>(() => SdkTestHost.Game(TestMods.Get("sdk-test-binding-a"), bad, native.Binding, false).Config.Describe("B_FLAG_AI_VS_AI_BATTLE"));
        Assert.Contains("storage region", error.Message);
    }

    private static readonly string[] Functions = ["ADMG_GetFeatureBinding", "ADMG_GetFeatureBindingDefault", "ADMG_GetFeatureBindingSlot", "ADMG_GetFeatureBindingKind"];

    [Fact]
    public void BindingsSelectIndependentSlotsWithDefaultsThePlayersOrderAndNativeMismatchChecks()
    {
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            TestDescriptors.RemoveConstants(root, "ADMG_BINDING_");
            root["constants"]!["ADMG_BINDING_KIND_FLAG"] = 7;
            root["constants"]!["ADMG_BINDING_KIND_VAR"] = 13;
            // Exact identities are target facts. Keep this partial target independent of other bindings.
            root["constants"]!["ADMG_BINDING_B_FLAG_AI_VS_AI_BATTLE"] = 0x1260;
            root["constants"]!["ADMG_BINDING_B_LEVEL_CAP_VARIABLE"] = 0x41E0;
            foreach (string name in Functions) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
        }));
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-binding-tests"), SyntheticGame.Source([], [
            (Functions[0], 0x081D0000u, "ctx.R0 = Seen[2] == 0 ? 0u : 0x10000u;"),
            (Functions[1], 0x081D0010u, "ctx.R0 = 0;"),
            (Functions[2], 0x081D0020u, "ctx.R0 = Seen[0] == 0 ? ctx.R0 : 0u;"),
            (Functions[3], 0x081D0030u, "ctx.R0 = Seen[1] != 0 ? 13u : ctx.R0 == 0x1260 ? 7u : 13u;"),
        ]));
        var first = SdkTestHost.Attach(TestMods.Get("sdk-test-binding-a"), layout, native.Binding, false).Config;
        var second = SdkTestHost.Attach(TestMods.Get("sdk-test-binding-b"), layout, native.Binding, false).Config;
        var third = SdkTestHost.Attach(TestMods.Get("sdk-test-binding-c"), layout, native.Binding, false).Config;
        Assert.Contains("B_FLAG_AI_VS_AI_BATTLE", first.Options);
        Assert.Contains("B_LEVEL_CAP_VARIABLE", first.Options);
        Assert.Equal(ConfigOptionKind.Binding, first.Describe("B_LEVEL_CAP_VARIABLE").Kind);
        Assert.Equal((ushort)0x1260, first.SlotOf("B_FLAG_AI_VS_AI_BATTLE"));
        Assert.False(first.IsSelectable("DN_FLAG_SEARCHING")); // this target reserves no storage for it
        Assert.Throws<NotSupportedException>(() => first.Configure("DN_FLAG_SEARCHING", 1));
        void WithContext(Action<GuestContext> action) => Threads.InContext(new RecompContext { R13 = 0x03007E00 }, action);
        Relocations.Reset();
        try
        {
            WithContext(context =>
            {
                Assert.Equal(0u, first.Current(context, "B_FLAG_AI_VS_AI_BATTLE"));
                Assert.Equal(0u, first.Default(context, "B_LEVEL_CAP_VARIABLE"));
                native.Seen[0] = 1;
                Assert.Throws<NotSupportedException>(() => first.Current(context, "B_FLAG_AI_VS_AI_BATTLE"));
                native.Seen[0] = 0;
                native.Seen[1] = 1;
                Assert.Throws<InvalidDataException>(() => first.Current(context, "B_FLAG_AI_VS_AI_BATTLE"));
                native.Seen[1] = 0;
                native.Seen[2] = 1;
                Assert.Throws<InvalidDataException>(() => first.Current(context, "B_FLAG_AI_VS_AI_BATTLE"));
                native.Seen[2] = 0;
            });
            first.ConfigureNamed("B_FLAG_AI_VS_AI_BATTLE", "TRUE");
            second.Configure("B_LEVEL_CAP_VARIABLE", 1);
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Configure("B_LEVEL_CAP_VARIABLE", 0x41E0)); // TRUE binds the reserved slot
            WithContext(context =>
            {
                Assert.Equal(0x1260u, second.Current(context, "B_FLAG_AI_VS_AI_BATTLE"));
                Assert.Equal(0x41E0u, first.Current(context, "B_LEVEL_CAP_VARIABLE"));
                Assert.Equal(0u, first.Default(context, "B_LEVEL_CAP_VARIABLE"));
            });
            // binding-a is above binding-b: a's binding stays, though b selected later; with b on top, b's is used
            TestMods.InTheList();
            second.Configure("B_FLAG_AI_VS_AI_BATTLE", 0);
            WithContext(context => Assert.Equal(0x1260u, first.Current(context, "B_FLAG_AI_VS_AI_BATTLE")));
            ModManager.SetIndex("sdk-test-binding-b", 0);
            WithContext(context => Assert.Equal(0u, first.Current(context, "B_FLAG_AI_VS_AI_BATTLE")));
            third.Configure("B_FLAG_AI_VS_AI_BATTLE", 1);
            Assert.Contains(GameConfig.Conflicts, conflict => conflict.Key.ToString().Contains("b_flag_ai_vs_ai_battle", StringComparison.OrdinalIgnoreCase)
                && conflict.Winner == "sdk-test-binding-b");
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.Configure("B_LEVEL_CAP_VARIABLE", 0));
        }
        finally { Relocations.Reset(); }
    }
}
