using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class SummaryIvSettingTests
{
    [Fact]
    public void TypedPresentationUsesMeasuredValuesAndIndependentOwnedPriorityClaims()
    {
        const string fixture = "summary_iv_setting_fixture";
        string[] names = ["ADMG_GetFeatureSetting", "ADMG_GetFeatureSettingDefault", "ADMG_IsFeatureSettingKnown"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["constants"]!["ADMG_SETTING_SUMMARY_IV_PRESENTATION"] = 9033;
            root["constants"]!["FALSE"] = 41;
            root["constants"]!["TRUE"] = 82;
            foreach (string name in names) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            root["featureSettings"] = JsonNode.Parse("""
                {"formatVersion":1,"functions":{"current":"ADMG_GetFeatureSetting","default":"ADMG_GetFeatureSettingDefault","known":"ADMG_IsFeatureSettingKnown"},
                 "settings":[{"key":"summary-iv-presentation","idConstant":"ADMG_SETTING_SUMMARY_IV_PRESENTATION","id":9033,
                   "sourceSwitch":"P_SUMMARY_SCREEN_IV_EV_VALUES","displayName":"Summary IV grades or numbers",
                   "description":"Choose letter grades or numeric individual values on the independent Summary Skills IV view.",
                   "values":[{"constant":"FALSE","value":41,"displayName":"Letter grades"},
                             {"constant":"TRUE","value":82,"displayName":"Numeric IV values"}]}]}
                """);
            FixtureFunctionAliases.Add(root, fixture, names);
        }));
        var functions = new (string Name, uint Address, string Body)[] {
            (names[0], 0x081D8000, "ctx.R0 = 41;"),
            (names[1], 0x081D8010, "ctx.R0 = 41;"),
            (names[2], 0x081D8020, "ctx.R0 = ctx.R0 == 9033 ? 1u : 0u;") };
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], functions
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
                const string option = "P_SUMMARY_SCREEN_IV_EV_VALUES";
                Assert.Equal(41u, first!.Config.Default(context, option));
                first.Config.ConfigureNamed(option, "TRUE");
                Assert.Equal(82u, second!.Config.Current(context, option));
                ModManager.SetIndex(session[1].Manifest.Id, 0); // the second mod above the first: its selection is used
                second.Config.ConfigureNamed(option, "FALSE");
                Assert.Equal(41u, first.Config.Current(context, option));
                ModManager.SetIndex(session[0].Manifest.Id, 0); // and the first above the second again
                first.Config.ConfigureNamed(option, "TRUE");
                Assert.Equal(82u, second.Config.Current(context, option));
                Assert.Equal(41u, first.Config.Default(context, option));
                Assert.Throws<ArgumentOutOfRangeException>(() => first.Config.ConfigureNamed(option, "NUMERIC"));
                Relocations.Freeze();
                Assert.Throws<InvalidOperationException>(() => first.Config.ConfigureNamed(option, "FALSE"));
            });
        }
        finally { Relocations.Reset(); }
    }
}
