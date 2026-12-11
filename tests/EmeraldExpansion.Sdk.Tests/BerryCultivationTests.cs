using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class BerryCultivationTests
{
    // Deliberately unrelated to SDK enum ordinals: only measured names and values may cross the ABI.
    private static readonly (string Name, uint Value)[] Presets =
        [("GEN_3", 302), ("GEN_4", 303), ("GEN_5", 304), ("GEN_6_XY", 305), ("GEN_6_ORAS", 399), ("GEN_7", 306)];

    private static string Values(params string[] names) => string.Join(",", names.Select(name =>
        $$"""{"constant":"{{name}}","value":{{Presets.Single(p => p.Name == name).Value}},"displayName":"{{name}} preset"}"""));

    private static readonly string[] SettingFunctions = ["ADMG_GetFeatureSetting", "ADMG_GetFeatureSettingDefault", "ADMG_IsFeatureSettingKnown"];

    // Each synthetic game is its own fixture: its functions reach the SDK through measured aliases, never a shared hook slot.
    private static SdkLayout Layout(string fixture, Action<JsonObject>? edit = null) => SdkLayout.From(TestDescriptors.Edited(root =>
    {
        foreach (var (name, value) in Presets) root["constants"]![name] = value;
        root["constants"]!["ADMG_BERRY_MUTATION_CHANCE_MIN"] = 0;
        root["constants"]!["ADMG_BERRY_MUTATION_CHANCE_MAX"] = 100;
        foreach (var (name, id) in new[] { ("GROWTH_RATE", 28), ("YIELD_RATE", 29), ("DRAIN_RATE", 30), ("MUTATION_CHANCE", 31), ("COLORS", 32) })
            root["constants"]!["ADMG_SETTING_BERRY_" + name] = id;
        foreach (string name in SettingFunctions)
            root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
        FixtureFunctionAliases.Add(root, fixture, SettingFunctions);
        const string about = "A berry cultivation setting with a real behavioral description for the test.";
        root["featureSettings"] = JsonNode.Parse($$"""
            {"formatVersion":1,"functions":{"current":"ADMG_GetFeatureSetting","default":"ADMG_GetFeatureSettingDefault","known":"ADMG_IsFeatureSettingKnown"},
             "settings":[
              {"key":"berry-growth-rate","idConstant":"ADMG_SETTING_BERRY_GROWTH_RATE","id":28,"sourceSwitch":"OW_BERRY_GROWTH_RATE",
               "displayName":"Berry growth time","description":"{{about}}","values":[{{Values("GEN_3", "GEN_4", "GEN_5", "GEN_6_XY", "GEN_6_ORAS", "GEN_7")}}]},
              {"key":"berry-yield-rate","idConstant":"ADMG_SETTING_BERRY_YIELD_RATE","id":29,"sourceSwitch":"OW_BERRY_YIELD_RATE",
               "displayName":"Berry harvest size","description":"{{about}}","values":[{{Values("GEN_3", "GEN_4", "GEN_6_XY", "GEN_6_ORAS")}}]},
              {"key":"berry-drain-rate","idConstant":"ADMG_SETTING_BERRY_DRAIN_RATE","id":30,"sourceSwitch":"OW_BERRY_DRAIN_RATE",
               "displayName":"Berry soil drying speed","description":"{{about}}","values":[{{Values("GEN_4", "GEN_6_XY", "GEN_6_ORAS")}}]},
              {"key":"berry-mutation-chance","idConstant":"ADMG_SETTING_BERRY_MUTATION_CHANCE","id":31,"sourceSwitch":"OW_BERRY_MUTATION_CHANCE",
               "displayName":"Berry mutation chance","description":"{{about}}","values":[],
               "range":{"minimumConstant":"ADMG_BERRY_MUTATION_CHANCE_MIN","minimum":0,"maximumConstant":"ADMG_BERRY_MUTATION_CHANCE_MAX","maximum":100} },
              {"key":"berry-colors","idConstant":"ADMG_SETTING_BERRY_COLORS","id":32,"sourceSwitch":"OW_BERRY_COLORS",
               "displayName":"Berry colors","description":"{{about}}","values":[{{Values("GEN_6_XY", "GEN_6_ORAS")}}]}]}
            """);
        edit?.Invoke(root);
    }));

    // Native defaults follow the source configuration: Generation 3 growth and harvests, ORAS drying and colors, 25% mutations.
    // Seen[0] makes the mutation chance read 101, outside its measured range.
    private static SyntheticGame Native(string fixture) => SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], new[]
    {
        ("ADMG_GetFeatureSetting", 0x081C0000u, "ctx.R0 = ctx.R0 == 31 ? (Seen[0] == 0 ? 25u : 101u) : ctx.R0 == 28 || ctx.R0 == 29 ? 302u : 399u;"),
        ("ADMG_GetFeatureSettingDefault", 0x081C0010u, "ctx.R0 = ctx.R0 == 31 ? 25u : ctx.R0 == 28 || ctx.R0 == 29 ? 302u : 399u;"),
        ("ADMG_IsFeatureSettingKnown", 0x081C0020u, "ctx.R0 = ctx.R0 >= 28 && ctx.R0 <= 32 ? 1u : 0u;"),
    }.Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Item1, f.Item2, f.Item3))));

    [Fact]
    public void ANumericSettingIsBoundedByItsMeasuredRangeWhileDiscreteSettingsKeepTheirValues()
    {
        const string fixture = "recipe38-berry-range";
        var native = Native(fixture);
        var layout = Layout(fixture);
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        var game = attached!;
        var chance = game.Config.Describe("OW_BERRY_MUTATION_CHANCE");
        Assert.Empty(chance.Values);
        Assert.Equal((0u, 100u), (chance.Minimum, chance.Maximum));
        Assert.Null(game.Config.Describe("OW_BERRY_COLORS").Maximum);
        Assert.Contains("ADMG_BERRY_MUTATION_CHANCE_MAX", game.Config.RequirementsFor("OW_BERRY_MUTATION_CHANCE").Constants);
        Relocations.Reset();
        try
        {
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(25u, game.Config.Default(context, "OW_BERRY_MUTATION_CHANCE"));
                Assert.Equal(25u, game.Config.Current(context, "OW_BERRY_MUTATION_CHANCE"));
                native.Seen[0] = 1;
                Assert.Throws<InvalidDataException>(() => game.Config.Current(context, "OW_BERRY_MUTATION_CHANCE"));
                native.Seen[0] = 0;
            });
            Assert.Throws<ArgumentOutOfRangeException>(() => game.Config.Configure("OW_BERRY_MUTATION_CHANCE", 101));
            Assert.Throws<ArgumentOutOfRangeException>(() => game.Config.Configure("OW_BERRY_COLORS", 50)); // a range is not borrowed
            game.Config.Configure("OW_BERRY_MUTATION_CHANCE", 100);
            game.Config.Configure("OW_BERRY_MUTATION_CHANCE", 0); // one mod selecting again replaces its own choice
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(0u, game.Config.Current(context, "OW_BERRY_MUTATION_CHANCE"));
                Assert.Equal(25u, game.Config.Default(context, "OW_BERRY_MUTATION_CHANCE"));
            });
        }
        finally { Relocations.Reset(); }
    }

    [Fact]
    public void RangeDefinitionsMustAgreeWithTheirMeasuredBounds()
    {
        var mod = TestMods.Get("sdk-test-berry-a");
        const string fixture = "recipe38-berry-range-invalid";
        var native = Native(fixture);
        var wrongBound = Layout(fixture, root => root["featureSettings"]!["settings"]![3]!["range"]!["maximum"] = 99);
        Assert.Throws<InvalidDataException>(() => SdkTestHost.Game(mod, wrongBound, native.Binding, false).FeatureSettings);
        var noValues = Layout(fixture, root => root["featureSettings"]!["settings"]![3]!.AsObject().Remove("range"));
        Assert.Throws<InvalidDataException>(() => SdkTestHost.Game(mod, noValues, native.Binding, false).FeatureSettings);
        var empty = Layout(fixture, root =>
        {
            root["featureSettings"]!["settings"]![3]!["range"]!["minimum"] = 100;
            root["constants"]!["ADMG_BERRY_MUTATION_CHANCE_MIN"] = 100;
            root["constants"]!["ADMG_BERRY_MUTATION_CHANCE_MAX"] = 0;
            root["featureSettings"]!["settings"]![3]!["range"]!["maximum"] = 0;
        });
        Assert.Throws<InvalidDataException>(() => SdkTestHost.Game(mod, empty, native.Binding, false).FeatureSettings);
    }

    [Fact]
    public void BerryPresetsSelectTheirMeasuredSourceValues()
    {
        const string fixture = "recipe38-berry-presets";
        var native = Native(fixture);
        var layout = Layout(fixture);
        ExpansionGame? attachedFirst = null, attachedSecond = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attachedFirst = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => attachedSecond = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        var first = attachedFirst!;
        var second = attachedSecond!;
        Relocations.Reset();
        try
        {
            first.Config.ConfigureNamed("OW_BERRY_GROWTH_RATE", "GEN_6_ORAS");
            first.Config.ConfigureNamed("OW_BERRY_YIELD_RATE", "GEN_6_XY");
            first.Config.ConfigureNamed("OW_BERRY_DRAIN_RATE", "GEN_4");
            first.Config.ConfigureNamed("OW_BERRY_COLORS", "GEN_6_XY");
            ModManager.SetIndex(session[1].Manifest.Id, 0); // the second mod above the first: its growth rate is the one used
            second.Config.ConfigureNamed("OW_BERRY_GROWTH_RATE", "GEN_5");
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(304u, second.Config.Current(context, "OW_BERRY_GROWTH_RATE"));
                Assert.Equal(305u, second.Config.Current(context, "OW_BERRY_YIELD_RATE"));
                Assert.Equal(303u, second.Config.Current(context, "OW_BERRY_DRAIN_RATE"));
                Assert.Equal(305u, second.Config.Current(context, "OW_BERRY_COLORS"));
                Assert.Equal(302u, second.Config.Default(context, "OW_BERRY_GROWTH_RATE"));
                Assert.Equal(399u, second.Config.Default(context, "OW_BERRY_COLORS"));
            });
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Config.ConfigureNamed("OW_BERRY_GROWTH_RATE", "GEN_99"));
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Config.ConfigureNamed("OW_BERRY_DRAIN_RATE", "GEN_3")); // not a drain preset
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.Config.ConfigureNamed("OW_BERRY_COLORS", "GEN_6_ORAS"));
        }
        finally { Relocations.Reset(); }
    }

    [Fact]
    public void EachBerryControlIsItsOwnMeasuredPolicy()
    {
        (string Source, string Name, uint Id)[] policies =
        [
            ("OW_BERRY_MUTATIONS", "ADMG_POLICY_BERRY_MUTATIONS", 5), ("OW_BERRY_MOISTURE", "ADMG_POLICY_BERRY_MOISTURE", 12),
            ("OW_BERRY_ALWAYS_WATERABLE", "ADMG_POLICY_BERRY_ALWAYS_WATERABLE", 13), ("OW_BERRY_MULCH_USAGE", "ADMG_POLICY_BERRY_MULCH", 14),
            ("OW_BERRY_WEEDS", "ADMG_POLICY_BERRY_WEEDS", 15), ("OW_BERRY_PESTS", "ADMG_POLICY_BERRY_PESTS", 16),
            ("OW_BERRY_SIX_STAGES", "ADMG_POLICY_BERRY_SIX_STAGES", 17), ("OW_BERRY_IMMORTAL", "ADMG_POLICY_BERRY_IMMORTAL", 18),
        ];
        const string fixture = "recipe38-berry-policies";
        string[] names = ["ADMG_GetFeaturePolicy", "ADMG_GetFeaturePolicyDefault", "ADMG_IsFeaturePolicyKnown"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            foreach (var entry in policies) root["constants"]![entry.Name] = entry.Id;
            foreach (string name in names)
                root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            FixtureFunctionAliases.Add(root, fixture, names);
        }));
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], new[]
        {
            (names[0], 0x081C1000u, "ctx.R0 = 0;"),
            (names[1], 0x081C1010u, "ctx.R0 = 0;"),
            (names[2], 0x081C1020u, "ctx.R0 = ctx.R0 == 5 || (ctx.R0 >= 12 && ctx.R0 <= 18) ? 1u : 0u;"),
        }.Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Item1, f.Item2, f.Item3))));
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        var game = attached!;
        foreach (var entry in policies)
        {
            Assert.True(game.Config.IsSelectable(entry.Source), entry.Source);
            Assert.Contains(entry.Name, game.Config.RequirementsFor(entry.Source).Constants);
        }
        Relocations.Reset();
        try
        {
            // Pests on with weeds off: the controls are independent (the source tied pests to the weeds switch).
            game.Config.Configure("OW_BERRY_PESTS", 1u);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.True((game.Config.Current(context, "OW_BERRY_PESTS") != 0));
                Assert.False((game.Config.Current(context, "OW_BERRY_WEEDS") != 0));
                foreach (var entry in policies) Assert.Equal(0u, game.Config.Default(context, entry.Source));
            });
        }
        finally { Relocations.Reset(); }
    }
}
