using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

// Value options of include/config (feature settings), selected through game.Config by their source names.
public sealed class FeatureSettingTests
{
    private static SdkLayout Layout(Action<JsonObject>? edit = null) => SdkLayout.From(TestDescriptors.Edited(root =>
    {
        root["constants"]!["ADMG_SETTING_ITEM_DESCRIPTION_MODE"] = 17;
        root["constants"]!["OW_ITEM_DESCRIPTIONS_OFF"] = 88;
        root["constants"]!["OW_ITEM_DESCRIPTIONS_FIRST_TIME"] = 99;
        root["constants"]!["OW_ITEM_DESCRIPTIONS_ALWAYS"] = 777;
        foreach (string name in new[] { "ADMG_GetFeatureSetting", "ADMG_GetFeatureSettingDefault", "ADMG_IsFeatureSettingKnown" })
            root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
        root["featureSettings"] = JsonNode.Parse("""
            {"formatVersion":1,"functions":{"current":"ADMG_GetFeatureSetting","default":"ADMG_GetFeatureSettingDefault","known":"ADMG_IsFeatureSettingKnown"},
             "settings":[{"key":"item-description-mode","idConstant":"ADMG_SETTING_ITEM_DESCRIPTION_MODE","id":17,
               "sourceSwitch":"OW_SHOW_ITEM_DESCRIPTIONS","displayName":"Item pickup descriptions",
               "description":"Choose whether picking up an item explains its purpose never, once, or every time.",
               "values":[{"constant":"OW_ITEM_DESCRIPTIONS_OFF","value":88,"displayName":"Never show descriptions"},
                         {"constant":"OW_ITEM_DESCRIPTIONS_FIRST_TIME","value":99,"displayName":"Explain the first pickup"},
                         {"constant":"OW_ITEM_DESCRIPTIONS_ALWAYS","value":777,"displayName":"Explain every pickup"}]}]}
            """);
        edit?.Invoke(root);
    }));

    private static SyntheticGame Native(string name) => SyntheticGame.Load(new GameLoadContext(name), SyntheticGame.Source([], [
        ("ADMG_GetFeatureSetting", 0x081B0000u, "ctx.R0 = Seen[0] == 0 ? 88u : 123456u;"),
        ("ADMG_GetFeatureSettingDefault", 0x081B0010u, "ctx.R0 = 88;"),
        ("ADMG_IsFeatureSettingKnown", 0x081B0020u, "ctx.R0 = Seen[1] == 0 && ctx.R0 == 17 ? 1u : 0u;"),
    ]));

    [Fact]
    public void MissingAndInconsistentSettingDefinitionsFailBeforeClaims()
    {
        var mod = TestMods.Get("sdk-test-setting-a");
        // Build 46 lists feature settings; a game without their natives refuses them
        var empty = SyntheticGame.Load(new GameLoadContext("recipe38-setting-absent"), SyntheticGame.Source([], []));
        var absent = SdkTestHost.Game(mod, FakeGame.Layout, empty.Binding, false);
        Assert.Contains("ADMG_GetFeatureSetting", Assert.Throws<InvalidOperationException>(() => absent.FeatureSettings).Message);
        var native = Native("recipe38-setting-invalid");
        var wrongId = Layout(root => root["featureSettings"]!["settings"]![0]!["id"] = 18);
        Assert.Throws<InvalidDataException>(() => SdkTestHost.Game(mod, wrongId, native.Binding, false).Config.Describe("OW_SHOW_ITEM_DESCRIPTIONS"));
        var wrongValue = Layout(root => root["featureSettings"]!["settings"]![0]!["values"]![0]!["value"] = 1);
        Assert.Throws<InvalidDataException>(() => SdkTestHost.Game(mod, wrongValue, native.Binding, false).Config.Describe("OW_SHOW_ITEM_DESCRIPTIONS"));
    }

    [Fact]
    public void SourceNamedValuesHaveIndependentOwnedClaimsInThePlayersOrderAndStartupBounds()
    {
        var native = Native("recipe38-setting-tests");
        var layout = Layout();
        var first = SdkTestHost.Attach(TestMods.Get("sdk-test-setting-a"), layout, native.Binding, false).Config;
        var second = SdkTestHost.Attach(TestMods.Get("sdk-test-setting-b"), layout, native.Binding, false).Config;
        const string option = "OW_SHOW_ITEM_DESCRIPTIONS";
        Assert.Contains(option, first.Options);
        var described = first.Describe(option);
        Assert.Equal((ConfigOptionKind.Setting, "Item pickup descriptions"), (described.Kind, described.DisplayName));
        Assert.Equal(99u, described.Values.Single(v => v.Constant == "OW_ITEM_DESCRIPTIONS_FIRST_TIME").Value);
        Relocations.Reset();
        try
        {
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(88u, first.Default(context, option));
                Assert.Equal(88u, second.Current(context, option));
                native.Seen[0] = 1;
                Assert.Throws<InvalidDataException>(() => first.Current(context, option));
                native.Seen[0] = 0;
                native.Seen[1] = 1;
                Assert.Throws<NotSupportedException>(() => first.Current(context, option));
                native.Seen[1] = 0;
            });
            first.ConfigureNamed(option, "OW_ITEM_DESCRIPTIONS_FIRST_TIME");
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(99u, second.Current(context, option)));
            // setting-a is above setting-b: b's selection waits; with b on top, it is used, and b selecting again replaces it
            TestMods.InTheList();
            second.ConfigureNamed(option, "OW_ITEM_DESCRIPTIONS_ALWAYS");
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(99u, second.Current(context, option)));
            ModManager.SetIndex("sdk-test-setting-b", 0);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(777u, first.Current(context, option));
                Assert.Equal(88u, first.Default(context, option));
            });
            second.ConfigureNamed(option, "OW_ITEM_DESCRIPTIONS_OFF");
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Configure(option, uint.MaxValue));
            Assert.Throws<ArgumentOutOfRangeException>(() => first.ConfigureNamed(option, "UNKNOWN_VALUE"));
            Assert.Throws<NotSupportedException>(() => first.Describe("OW_NOT_AN_OPTION"));
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(88u, first.Current(context, option)));
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.ConfigureNamed(option, "OW_ITEM_DESCRIPTIONS_ALWAYS"));
        }
        finally { Relocations.Reset(); }
    }
}
