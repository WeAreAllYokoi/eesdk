using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;
using Xunit;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class OverworldEncounterTests
{
    [Fact]
    public void MissingRetainedQueriesAreReportedBeforeUse()
    {
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attached = SdkTestHost.Game(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        Assert.Contains("ADMG_OverworldEncountersAvailable", Assert.Throws<InvalidOperationException>(() => attached!.OverworldEncounters).Message);
    }

    [Fact]
    public void QueriesUseMeasuredKindsAndSelectionUsesExistingOwnedPolicy()
    {
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["constants"]!["ADMG_POLICY_OVERWORLD_ENCOUNTERS"] = 67;
            root["constants"]!["OWE_ANY"] = 53;
            root["constants"]!["OWE_GENERATED"] = 71;
            root["constants"]!["OWE_MANUAL"] = 89;
            foreach (string name in new[] { "ADMG_GetFeaturePolicy", "ADMG_GetFeaturePolicyDefault", "ADMG_IsFeaturePolicyKnown", "GetNumberOfActiveOWEs" })
                root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            foreach (string name in new[] { "ADMG_OverworldEncountersAvailable", "ADMG_OverworldEncountersEnabled" })
                root["functions"]![name] = TestDescriptors.Prototype("()->u32");
            // The mod runtime owns one hook chain per canonical generated name for the process. This fixture is a
            // different synthetic assembly from FeaturePolicyTests, so give its slot a distinct identity.
            root["functionAliases"] = new JsonObject
            {
                ["formatVersion"] = 1,
                ["entries"] = new JsonObject
                {
                    ["ADMG_GetFeaturePolicy"] = new JsonObject
                    {
                        ["generatedName"] = "OweFixture_GetFeaturePolicy",
                        ["sourceName"] = "ADMG_GetFeaturePolicy",
                        ["sourceUnit"] = "tests/owe_fixture.c",
                    },
                },
            };
        }));
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-owe-sdk"), SyntheticGame.Source([], [
            ("OweFixture_GetFeaturePolicy", 0x08190000u, "ctx.R0 = 0;"),
            ("ADMG_GetFeaturePolicyDefault", 0x08190010u, "ctx.R0 = 0;"),
            ("ADMG_IsFeaturePolicyKnown", 0x08190020u, "ctx.R0 = ctx.R0 == 67 ? 1u : 0u;"),
            ("ADMG_OverworldEncountersAvailable", 0x08190030u, "ctx.R0 = Seen[0];"),
            ("ADMG_OverworldEncountersEnabled", 0x08190040u, "ctx.R0 = Seen[1];"),
            ("GetNumberOfActiveOWEs", 0x08190050u, "Seen[2] = ctx.R0; ctx.R0 = 3;"),
        ]));
        ExpansionGame? attachedFirst = null, attachedSecond = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attachedFirst = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => attachedSecond = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        Assert.True(ModSession.IsLoaded(session[1]));
        var first = attachedFirst!;
        var second = attachedSecond!;
        Relocations.Reset();
        try
        {
            first.Config.Configure("WE_OW_ENCOUNTERS", 1u);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.True((first.Config.Current(context, "WE_OW_ENCOUNTERS") != 0));
                Assert.False(first.OverworldEncounters.IsAvailable(context));
                native.Seen[0] = 1;
                Assert.True(first.OverworldEncounters.IsAvailable(context));
                Assert.False(first.OverworldEncounters.IsAutomaticSelected(context));
                native.Seen[1] = 1;
                Assert.True(first.OverworldEncounters.IsAutomaticSelected(context));
                foreach (var (kind, value) in new[] { (OverworldEncounterKind.All, 53u), (OverworldEncounterKind.Generated, 71u), (OverworldEncounterKind.Manual, 89u) })
                {
                    Assert.Equal(3u, first.OverworldEncounters.Count(context, kind));
                    Assert.Equal(value, native.Seen[2]);
                }
            });
            ModManager.SetIndex(session[1].Manifest.Id, 0); // the second mod above the first: its selection is used
            second.Config.Configure("WE_OW_ENCOUNTERS", 0u);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.False((first.Config.Current(context, "WE_OW_ENCOUNTERS") != 0)));
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.Config.Configure("WE_OW_ENCOUNTERS", 1u));
        }
        finally { Relocations.Reset(); }
    }
}
