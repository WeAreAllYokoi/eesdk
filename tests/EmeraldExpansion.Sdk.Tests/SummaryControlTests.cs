using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class SummaryControlTests
{
    [Fact]
    public void PresentationAndActionPoliciesKeepDefaultsAndIndependentOwnedClaims()
    {
        const string fixture = "summary_control_fixture";
        // Defaults are the source options' values: contest information is shown natively, so C_HIDE_CONTEST_DATA is FALSE.
        (string Source, string Name, uint Id, bool Default)[] policies = [
            ("P_SUMMARY_SCREEN_MOVE_RELEARNER", "ADMG_POLICY_SUMMARY_MOVE_RELEARNER", 311, true),
            ("P_SUMMARY_SCREEN_NATURE_COLORS", "ADMG_POLICY_SUMMARY_NATURE_COLORS", 337, true),
            ("P_SUMMARY_SCREEN_RENAME", "ADMG_POLICY_SUMMARY_RENAME", 359, true),
            ("C_HIDE_CONTEST_DATA", "ADMG_POLICY_CONTEST_INFORMATION", 383, false),
            ("P_SHOW_DYNAMIC_TYPES", "ADMG_POLICY_DYNAMIC_MOVE_TYPES", 401, false) ];
        string[] functions = ["ADMG_GetFeaturePolicy", "ADMG_GetFeaturePolicyDefault", "ADMG_IsFeaturePolicyKnown"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            foreach (var policy in policies) root["constants"]![policy.Name] = policy.Id;
            foreach (string function in functions) root["functions"]![function] = TestDescriptors.Prototype("(u32)->u32");
            FixtureFunctionAliases.Add(root, fixture, functions);
        }));
        var bodies = new (string Name, uint Address, string Body)[] {
            (functions[0], 0x081D9000, "ctx.R0 = ctx.R0 == 401 ? 0u : 1u;"),
            (functions[1], 0x081D9010, "ctx.R0 = ctx.R0 == 401 ? 0u : 1u;"),
            (functions[2], 0x081D9020, "ctx.R0 = ctx.R0 is 311 or 337 or 359 or 383 or 401 ? 1u : 0u;") };
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], bodies
            .Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));
        ExpansionGame? first = null, second = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.All(session.Mods, mod => Assert.True(ModSession.IsLoaded(mod)));
        Relocations.Reset();
        try
        {
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                foreach (var policy in policies)
                {
                    uint value = policy.Default ? 1u : 0u, flipped = policy.Default ? 0u : 1u;
                    Assert.Equal(value, first!.Config.Default(context, policy.Source));
                    Assert.Equal(value, second!.Config.Current(context, policy.Source));
                    first.Config.Configure(policy.Source, flipped);
                    Assert.Equal(flipped, second.Config.Current(context, policy.Source));
                    foreach (var other in policies.Where(other => other.Source != policy.Source))
                        Assert.Equal(other.Default ? 1u : 0u, second.Config.Current(context, other.Source));
                    ModManager.SetIndex(session[1].Manifest.Id, 0); // the second mod above the first: its selection is used
                    second.Config.Configure(policy.Source, value);
                    Assert.Equal(value, first.Config.Current(context, policy.Source));
                    Assert.Equal(value, first.Config.Default(context, policy.Source));
                }
            });
        }
        finally { Relocations.Reset(); }
    }
}
