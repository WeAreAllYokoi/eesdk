using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

// On/off options of include/config (feature policies), selected through game.Config by their source names.
public sealed class FeaturePolicyTests
{
    [Fact]
    public void MissingNativePolicySurfaceIsReportedBeforeInstallingAClaim()
    {
        var game = SdkTestHost.Game(TestMods.Get("sdk-test-policy-a"), FakeGame.Layout, FakeGame.Game.Binding, false);
        var error = Assert.Throws<InvalidOperationException>(() => game.Config.Configure("I_FISHING_CHAIN", 1));
        Assert.Contains("ADMG_GetFeaturePolicy", error.Message);
        // Build 46 measures ADMG_POLICY_FISHING_CHAIN; this game lacks the selector functions
        var requirementError = Assert.Throws<InvalidOperationException>(() => game.Validator.Require(GameFeaturePolicies.RequirementsFor("I_FISHING_CHAIN"), "fishing policy"));
        Assert.Contains("ADMG_IsFeaturePolicyKnown", requirementError.Message);
        Assert.DoesNotContain("ADMG_POLICY_FISHING_CHAIN", requirementError.Message);
    }

    [Fact]
    public void SourceNamedOptionsKeepDefaultsAndIndependentClaimsWithNormalPriorityRules()
    {
        // Native IDs deliberately unrelated to any SDK ordering: only measured named IDs cross the ABI.
        (string Source, string Name, uint Id)[] policies =
        [
            ("I_FISHING_CHAIN", "ADMG_POLICY_FISHING_CHAIN", 11),
            ("P_CAN_FORGET_HIDDEN_MOVE", "ADMG_POLICY_FORGET_HIDDEN_MOVES", 23),
            ("POKEDEX_PLUS_HGSS", "ADMG_POLICY_HGSS_POKEDEX", 37),
            ("P_SUMMARY_SCREEN_IV_EV_INFO", "ADMG_POLICY_SUMMARY_IV_EV", 49),
            ("OW_BERRY_MUTATIONS", "ADMG_POLICY_BERRY_MUTATIONS", 61),
            ("FNPC_ENABLE_NPC_FOLLOWERS", "ADMG_POLICY_NPC_FOLLOWERS", 83),
            ("B_HP_PERCENTAGE_DISPLAY", "ADMG_POLICY_ENEMY_HP_PERCENTAGE", 97),
            ("DEXNAV_ENABLED", "ADMG_POLICY_DEXNAV", 101),
            ("USE_DEXNAV_SEARCH_LEVELS", "ADMG_POLICY_DEXNAV_SEARCH_LEVELS", 103),
            ("C_HIDE_CONTEST_DATA", "ADMG_POLICY_CONTEST_INFORMATION", 109),
        ];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            TestDescriptors.RemoveConstants(root, "ADMG_POLICY_");
            foreach (var entry in policies) root["constants"]![entry.Name] = entry.Id;
            foreach (string name in new[] { "ADMG_GetFeaturePolicy", "ADMG_GetFeaturePolicyDefault", "ADMG_IsFeaturePolicyKnown" })
                root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
        }));
        // Native defaults: HGSS Pokédex on (37); contest information not shown (109 = 0), so C_HIDE_CONTEST_DATA reads TRUE.
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-policy-tests"), SyntheticGame.Source([], [
            ("ADMG_GetFeaturePolicy", 0x081F0000u, "ctx.R0 = Seen[0] == 2 ? 2u : ctx.R0 == 37 ? 1u : 0u;"),
            ("ADMG_GetFeaturePolicyDefault", 0x081F0010u, "ctx.R0 = ctx.R0 == 37 ? 1u : 0u;"),
            ("ADMG_IsFeaturePolicyKnown", 0x081F0020u, "ctx.R0 = Seen[1] == 0 && (ctx.R0 == 11 || ctx.R0 == 23 || ctx.R0 == 37 || ctx.R0 == 49 || ctx.R0 == 61 || ctx.R0 == 83 || ctx.R0 == 97 || ctx.R0 == 101 || ctx.R0 == 103 || ctx.R0 == 109) ? 1u : 0u;"),
        ]));
        var partialLayout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            TestDescriptors.RemoveConstants(root, "ADMG_POLICY_");
            root["constants"]!["ADMG_POLICY_FISHING_CHAIN"] = 11;
            foreach (string name in new[] { "ADMG_GetFeaturePolicy", "ADMG_GetFeaturePolicyDefault", "ADMG_IsFeaturePolicyKnown" })
                root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
        }));
        GameConfig? attachedFirst = null, attachedSecond = null, attachedThird = null, attachedPartial = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attachedFirst = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false).Config,
            mod => attachedSecond = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false).Config,
            mod => attachedThird = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false).Config,
            mod => attachedPartial = SdkTestHost.Game(ModApiMod.For(mod), partialLayout, native.Binding, false).Config);
        Assert.Empty(session.Errors);
        foreach (var owner in session.Mods) Assert.True(ModSession.IsLoaded(owner));
        var first = attachedFirst!;
        var second = attachedSecond!;
        var third = attachedThird!;
        var partial = attachedPartial!;
        Assert.Contains("I_FISHING_CHAIN", partial.Options);
        Assert.DoesNotContain("POKEDEX_PLUS_HGSS", partial.Options);
        Assert.Equal(ConfigOptionKind.Switch, first.Describe("POKEDEX_PLUS_HGSS").Kind);
        Assert.Equal(["FALSE", "TRUE"], first.Describe("OW_BERRY_MUTATIONS").Values.Select(v => v.Constant));
        Assert.False(partial.Describe("POKEDEX_PLUS_HGSS").IsSelectable);
        Assert.Throws<NotSupportedException>(() => partial.Configure("POKEDEX_PLUS_HGSS", 1));
        Assert.Throws<NotSupportedException>(() => partial.ConfigureNamed("FNPC_ENABLE_NPC_FOLLOWERS", "TRUE"));
        void WithContext(Action<GuestContext> callback) => Threads.InContext(new RecompContext { R13 = 0x03007E00 }, callback);
        Relocations.Reset();
        try
        {
            WithContext(context =>
            {
                Assert.Equal(0u, partial.Current(context, "I_FISHING_CHAIN"));
                foreach (var entry in policies.Where(p => p.Source != "C_HIDE_CONTEST_DATA"))
                {
                    uint expected = entry.Source == "POKEDEX_PLUS_HGSS" ? 1u : 0u;
                    Assert.Equal(expected, first.Current(context, entry.Source));
                    Assert.Equal(expected, first.Default(context, entry.Source));
                }
                Assert.Equal(1u, first.Default(context, "C_HIDE_CONTEST_DATA")); // the source's meaning: hidden
                native.Seen[0] = 2;
                Assert.Throws<InvalidDataException>(() => first.Current(context, "I_FISHING_CHAIN"));
                native.Seen[0] = 0;
                native.Seen[1] = 1;
                Assert.Throws<NotSupportedException>(() => first.Current(context, "I_FISHING_CHAIN"));
                native.Seen[1] = 0;
            });
            first.ConfigureNamed("I_FISHING_CHAIN", "TRUE");
            first.Configure("FNPC_ENABLE_NPC_FOLLOWERS", 1);
            second.Configure("P_CAN_FORGET_HIDDEN_MOVE", 1);
            second.ConfigureNamed("OW_BERRY_MUTATIONS", "TRUE");
            first.ConfigureNamed("POKEDEX_PLUS_HGSS", "FALSE");
            first.ConfigureNamed("C_HIDE_CONTEST_DATA", "FALSE"); // show contest information
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Configure("DEXNAV_ENABLED", 2));
            WithContext(context =>
            {
                Assert.Equal(1u, second.Current(context, "I_FISHING_CHAIN"));
                Assert.Equal(1u, first.Current(context, "P_CAN_FORGET_HIDDEN_MOVE"));
                Assert.Equal(0u, second.Current(context, "POKEDEX_PLUS_HGSS"));
                Assert.Equal(1u, first.Default(context, "POKEDEX_PLUS_HGSS"));
                Assert.Equal(0u, first.Current(context, "P_SUMMARY_SCREEN_IV_EV_INFO"));
                Assert.Equal(1u, first.Current(context, "OW_BERRY_MUTATIONS"));
                Assert.Equal(1u, second.Current(context, "FNPC_ENABLE_NPC_FOLLOWERS"));
                Assert.Equal(0u, second.Default(context, "FNPC_ENABLE_NPC_FOLLOWERS"));
                Assert.Equal(0u, second.Current(context, "C_HIDE_CONTEST_DATA"));
            });
            // The first session mod is above the second: its selection stays, though the second selected later; with the
            // second on top, the second's is used
            second.Configure("I_FISHING_CHAIN", 0);
            WithContext(context => Assert.Equal(1u, first.Current(context, "I_FISHING_CHAIN")));
            ModManager.SetIndex(session[1].Manifest.Id, 0);
            WithContext(context => Assert.Equal(0u, first.Current(context, "I_FISHING_CHAIN")));
            third.Configure("I_FISHING_CHAIN", 1);
            Assert.NotEmpty(GameConfig.Conflicts);
            Assert.Throws<NotSupportedException>(() => first.Configure("I_NOT_AN_OPTION", 1));
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.Configure("P_SUMMARY_SCREEN_IV_EV_INFO", 1));
        }
        finally
        {
            Relocations.Reset();
        }
    }
}
