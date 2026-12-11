using System.Text.Json.Nodes;
using ADMG101.ModApi.Content;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class GameConfigTests
{
    // Tags and generation values deliberately differ from any ordinal the SDK could assume.
    private const uint CritChance = 40, BadgeBoost = 41, BallInheritance = 42;

    [Fact]
    public void SelectionsGoThroughTheOneNativeSelectorWithPriorityAndClamping()
    {
        const string fixture = "recipe38_game_config_fixture";
        string[] names = ["ADMG_GetConfig", "ADMG_GetConfigDefault", "ADMG_GetConfigMaximum", "ADMG_IsConfigKnown"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            // Only the GetConfig table: no data-only options. Build 46's settings stay listed; this game has no setting natives.
            root.Remove("configVariants");
            root["ids"]!["configTags"] = new JsonObject
            {
                ["source"] = "enum:ConfigTag",
                ["names"] = new JsonObject { ["CONFIG_B_CRIT_CHANCE"] = CritChance, ["CONFIG_B_BADGE_BOOST"] = BadgeBoost, ["CONFIG_BALL_INHERITANCE"] = BallInheritance },
            };
            root["ids"]!["configFixed"] = new JsonObject
            {
                ["source"] = "enum:ADMG_ConfigFixed",
                ["names"] = new JsonObject { ["ADMG_CONFIG_FIXED_B_BADGE_BOOST"] = BadgeBoost },
            };
            // BALL_INHERITANCE's source name is P_BALL_INHERITANCE; mods use that spelling.
            // B_FAST_HP_DRAIN is read directly by Expansion; the platform added it to the selector as an extra tag.
            root["ids"]!["configExtraTags"] = new JsonObject
            {
                ["source"] = "enum:ADMG_ConfigExtraTag",
                ["names"] = new JsonObject { ["CONFIG_B_FAST_HP_DRAIN"] = 0x1000 },
            };
            root["ids"]!["configSourcePrefixed"] = new JsonObject
            {
                ["source"] = "enum:ADMG_ConfigSourcePrefixed",
                ["names"] = new JsonObject { ["ADMG_CONFIG_SOURCE_P_BALL_INHERITANCE"] = BallInheritance },
            };
            root["constants"]!["FALSE"] = 0;
            root["constants"]!["TRUE"] = 1;
            root["constants"]!["GEN_3"] = 103;
            root["constants"]!["GEN_5"] = 105;
            foreach (string name in names) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            FixtureFunctionAliases.Add(root, fixture, names);
        }));
        // Source defaults: Generation 7 crits (107), badge boosts on (103), maximum 120 for every option; tags 40-42 known.
        var functions = new (string Name, uint Address, string Body)[] {
            (names[0], 0x081D9000, "ctx.R0 = ctx.R0 == 41 ? 103u : 107u;"),
            (names[1], 0x081D9010, "ctx.R0 = ctx.R0 == 41 ? 103u : 107u;"),
            (names[2], 0x081D9020, "ctx.R0 = 120u;"),
            (names[3], 0x081D9030, "ctx.R0 = (ctx.R0 >= 40 && ctx.R0 <= 42) || ctx.R0 == 0x1000 ? 1u : 0u;") };
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], functions
            .Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));
        ExpansionGame? first = null, second = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.Equal(["B_BADGE_BOOST", "B_CRIT_CHANCE", "B_FAST_HP_DRAIN", "P_BALL_INHERITANCE"], first!.Config.Options.Order(StringComparer.Ordinal));
        Assert.Equal(ConfigOptionKind.Table, first.Config.Describe("B_FAST_HP_DRAIN").Kind);
        Assert.True(first.Config.IsSelectable("B_FAST_HP_DRAIN"));
        Assert.Throws<NotSupportedException>(() => first.Config.Describe("BALL_INHERITANCE")); // only the source spelling
        Assert.Contains("CONFIG_B_CRIT_CHANCE", first.Config.RequirementsFor("B_CRIT_CHANCE").Constants);
        Assert.Throws<NotSupportedException>(() => first.Config.Configure("B_NOT_AN_OPTION", 1));
        // An option compiled data also reads is fixed: listed, reported and refused.
        Assert.Equal(["B_BADGE_BOOST"], first.Config.FixedOptions);
        Assert.False(first.Config.IsSelectable("B_BADGE_BOOST"));
        Assert.True(first.Config.IsSelectable("B_CRIT_CHANCE"));
        Assert.Contains("apply only partly", Assert.Throws<NotSupportedException>(() => first.Config.Configure("B_BADGE_BOOST", 103)).Message);
        Relocations.Reset();
        try
        {
            first.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_3");
            ModManager.SetIndex(session[1].Manifest.Id, 0); // the second mod above the first: its selection is the one used
            second!.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_5");
            first.Config.Configure("P_BALL_INHERITANCE", 500); // above the storage maximum: clamped like SetConfig
            first.Config.ConfigureNamed("B_FAST_HP_DRAIN", "FALSE");
            Assert.Throws<ArgumentOutOfRangeException>(() => first.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_99"));
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(105u, first.Config.Current(context, "B_CRIT_CHANCE"));
                Assert.Equal(107u, first.Config.Default(context, "B_CRIT_CHANCE"));
                Assert.Equal(120u, second.Config.Current(context, "P_BALL_INHERITANCE"));
                Assert.Equal(103u, first.Config.Current(context, "B_BADGE_BOOST")); // unselected: the source default
                Assert.Equal(0u, second.Config.Current(context, "B_FAST_HP_DRAIN")); // the extra option's selection
                Assert.Equal(120u, first.Config.MaximumOf(context, "B_BADGE_BOOST"));
            });
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.Config.Configure("B_CRIT_CHANCE", 103));
        }
        finally { Relocations.Reset(); }
    }

    [Fact]
    public void OptionsThatAreNotSettingsNeedNoFeatureSettingNatives()
    {
        // Build 46 lists feature settings; this game has the GetConfig and binding natives but none of the setting natives
        const string fixture = "recipe40_config_without_settings";
        string[] names = ["ADMG_GetConfig", "ADMG_GetConfigDefault", "ADMG_GetConfigMaximum", "ADMG_IsConfigKnown",
            "ADMG_GetFeatureBinding", "ADMG_GetFeatureBindingDefault", "ADMG_GetFeatureBindingSlot", "ADMG_GetFeatureBindingKind"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            foreach (string name in names) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            FixtureFunctionAliases.Add(root, fixture, names);
        }));
        // B_CRIT_CHANCE is tag 0 (compiled 8, storage maximum 10); B_FLAG_AI_VS_AI_BATTLE's reserved flag is 0x1260, unbound
        var functions = new (string Name, uint Address, string Body)[] {
            (names[0], 0x081DA000, "ctx.R0 = 8;"),
            (names[1], 0x081DA010, "ctx.R0 = 8;"),
            (names[2], 0x081DA020, "ctx.R0 = 10;"),
            (names[3], 0x081DA030, "ctx.R0 = ctx.R0 == 0 ? 1u : 0u;"),
            (names[4], 0x081DA040, "ctx.R0 = 0;"),
            (names[5], 0x081DA050, "ctx.R0 = 0;"),
            (names[6], 0x081DA060, ""),
            (names[7], 0x081DA070, "ctx.R0 = 1;") };
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], functions
            .Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));
        GameConfig? config = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => config = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false).Config);
        Assert.Empty(session.Errors);

        Assert.Contains("B_CRIT_CHANCE", config!.Options);
        Assert.Contains("B_FLAG_AI_VS_AI_BATTLE", config.Options);
        Assert.Equal(ConfigOptionKind.Table, config.Describe("B_CRIT_CHANCE").Kind);
        Assert.Equal(ConfigOptionKind.Binding, config.Describe("B_FLAG_AI_VS_AI_BATTLE").Kind);
        Assert.Throws<NotSupportedException>(() => config.Describe("B_NOT_AN_OPTION"));
        // A setting option still needs its natives, and says which
        Assert.Contains("ADMG_GetFeatureSetting", Assert.Throws<InvalidOperationException>(() => config.Describe("OW_SHOW_ITEM_DESCRIPTIONS")).Message);
        Assert.Contains("ADMG_GetFeatureSetting", Assert.Throws<InvalidOperationException>(() => config.ConfigureNamed("OW_SHOW_ITEM_DESCRIPTIONS", "OW_ITEM_DESCRIPTIONS_ALWAYS")).Message);
        Relocations.Reset();
        try
        {
            config.ConfigureNamed("B_CRIT_CHANCE", "GEN_5");
            config.ConfigureNamed("B_FLAG_AI_VS_AI_BATTLE", "TRUE");
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(4u, config.Current(context, "B_CRIT_CHANCE")); // GEN_5 in build 46
                Assert.Equal(8u, config.Default(context, "B_CRIT_CHANCE"));
                Assert.Equal(0x1260u, config.Current(context, "B_FLAG_AI_VS_AI_BATTLE"));
                Assert.Equal(0u, config.Default(context, "B_FLAG_AI_VS_AI_BATTLE"));
                Assert.Contains("ADMG_GetFeatureSetting", Assert.Throws<InvalidOperationException>(() => config.Current(context, "OW_SHOW_ITEM_DESCRIPTIONS")).Message);
            });
        }
        finally { Relocations.Reset(); }
    }

    // The build measures a fixed option's data only when every read outside GetConfig is in a measured data table, so measured
    // data covers what makes it fixed, and the option is judged by that data. Only a fixed option without measured data keeps the
    // "apply only partly" reason.
    [Fact]
    public void AFixedOptionWithMeasuredDataIsJudgedByItsDataAndOneWithoutStaysRefused()
    {
        const string fixture = "recipe38_game_config_fixed_fixture";
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["ids"]!["configTags"] = new JsonObject { ["source"] = "enum:ConfigTag", ["names"] = new JsonObject { ["CONFIG_B_CRIT_CHANCE"] = CritChance, ["CONFIG_B_BADGE_BOOST"] = BadgeBoost } };
            root["ids"]!["configFixed"] = new JsonObject
            {
                ["source"] = "enum:ADMG_ConfigFixed",
                ["names"] = new JsonObject { ["ADMG_CONFIG_FIXED_B_CRIT_CHANCE"] = CritChance, ["ADMG_CONFIG_FIXED_B_BADGE_BOOST"] = BadgeBoost },
            };
            root["ids"]!["configSourcePrefixed"] = new JsonObject { ["source"] = "enum:ADMG_ConfigSourcePrefixed", ["names"] = new JsonObject() };
            // B_CRIT_CHANCE: also read in move data, which the build measured; B_BADGE_BOOST: no measured data
            root["configVariants"] = JsonNode.Parse("""
                {"formatVersion":1,"options":{"B_CRIT_CHANCE":{"macro":"B_CRIT_CHANCE","default":"GEN_7","values":{
                  "103":[{"table":"gItemsInfo","row":300,"field":"holdEffectParam","value":2}],
                  "107":[]}}},"unsupported":{},"notInDataTables":[]}
                """);
        }));
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], []));
        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.Equal(["B_BADGE_BOOST", "B_CRIT_CHANCE"], game!.Config.FixedOptions);

        // Measured: described by its data. This build has no content registries, so the reason is the data's, not "partly"
        var measured = game.Config.Describe("B_CRIT_CHANCE");
        Assert.Equal((ConfigOptionKind.Table, 103u, 107u), (measured.Kind, measured.Minimum, measured.Maximum));
        Assert.Contains("Also changes compiled data", measured.Description);
        Assert.Contains("content registries", measured.Reason);
        Assert.DoesNotContain("apply only partly", measured.Reason);
        // Not measured: refused as fixed
        var unmeasured = game.Config.Describe("B_BADGE_BOOST");
        Assert.False(unmeasured.IsSelectable);
        Assert.Contains("apply only partly", unmeasured.Reason);
    }

    [Fact]
    public void AnOptionReadOnlyInDataIsListedByItsMeasuredValuesAndNeedsContentRegistries()
    {
        const string fixture = "recipe38_game_config_data_fixture";
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["ids"]!["configTags"] = new JsonObject { ["source"] = "enum:ConfigTag", ["names"] = new JsonObject { ["CONFIG_B_CRIT_CHANCE"] = CritChance } };
            root["ids"]!["configFixed"] = new JsonObject { ["source"] = "enum:ADMG_ConfigFixed", ["names"] = new JsonObject() };
            root["ids"]!["configSourcePrefixed"] = new JsonObject { ["source"] = "enum:ADMG_ConfigSourcePrefixed", ["names"] = new JsonObject() };
            root["constants"]!["GEN_LATEST"] = 108;
            // I_GEM_BOOST_POWER: read only in item data; the build measured two values
            root["configVariants"] = JsonNode.Parse("""
                {"formatVersion":1,"options":{"I_GEM_BOOST_POWER":{"macro":"I_GEM_BOOST_POWER","default":"GEN_LATEST","values":{
                  "104":[{"table":"gItemsInfo","row":300,"field":"holdEffectParam","value":50}],
                  "108":[]}}},"unsupported":{},"notInDataTables":[]}
                """);
        }));
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([], []));
        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);

        Assert.Contains("I_GEM_BOOST_POWER", game!.Config.Options);
        var option = game.Config.Describe("I_GEM_BOOST_POWER");
        Assert.Equal((ConfigOptionKind.Data, 104u, 108u), (option.Kind, option.Minimum, option.Maximum));
        Assert.Contains("1 table rows", option.Description);
        // This build has no content registries, so the data cannot be written: refused with the reason, never half-applied
        Assert.False(option.IsSelectable);
        Assert.Contains("content registries", Assert.Throws<NotSupportedException>(() => game.Config.ConfigureNamed("I_GEM_BOOST_POWER", "GEN_LATEST")).Message);
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
        {
            Assert.Equal(108u, game.Config.Default(context, "I_GEM_BOOST_POWER")); // the source value, GEN_LATEST
            Assert.Equal(108u, game.Config.Current(context, "I_GEM_BOOST_POWER")); // nothing selected
            Assert.Equal(108u, game.Config.MaximumOf(context, "I_GEM_BOOST_POWER"));
        });
    }

    [Fact]
    public void TrainerScopedOptionsApplyOnlyDuringThatTrainersNonLinkBattle()
    {
        const string fixture = "trainer_scoped_game_config_fixture";
        string[] names = ["ADMG_GetConfig", "ADMG_GetConfigDefault", "ADMG_GetConfigMaximum", "ADMG_IsConfigKnown"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["constants"]!["GEN_LATEST"] = 108;
            root["configVariants"] = JsonNode.Parse("""
                {"formatVersion":1,"options":{"I_GEM_BOOST_POWER":{"macro":"I_GEM_BOOST_POWER","default":"GEN_LATEST","values":{
                  "104":[],"108":[]}}},"unsupported":{},"notInDataTables":[]}
                """);
            root["ids"]!["configTags"] = new JsonObject
            {
                ["source"] = "enum:ConfigTag",
                ["names"] = new JsonObject { ["CONFIG_B_CRIT_CHANCE"] = CritChance, ["CONFIG_B_BADGE_BOOST"] = BadgeBoost },
            };
            root["ids"]!["configFixed"] = new JsonObject
            {
                ["source"] = "enum:ADMG_ConfigFixed",
                ["names"] = new JsonObject { ["ADMG_CONFIG_FIXED_B_BADGE_BOOST"] = BadgeBoost },
            };
            root["ids"]!["configSourcePrefixed"] = new JsonObject { ["source"] = "enum:ADMG_ConfigSourcePrefixed", ["names"] = new JsonObject() };
            root["constants"]!["GEN_3"] = 103;
            root["constants"]!["GEN_5"] = 105;
            root["constants"]!["GEN_6"] = 106;
            foreach (string name in names) root["functions"]![name] = TestDescriptors.Prototype("(u32)->u32");
            FixtureFunctionAliases.Add(root, fixture, names);
        }));

        const uint mainAddr = 0x03001000;
        const uint battleTypeFlagsAddr = 0x02022FEC;
        const uint battleParamsAddr = 0x02023000;
        const uint countsAddr = 0x09640000;
        const uint addedTrainersAddr = 0x09600000;
        const uint baseTrainersAddr = 0x09620000;

        var trainerKind = ExpansionContent.Kinds(layout.Descriptor).Single(k => k.Name == ExpansionContent.Trainers);
        int trainerStride = layout.Struct(trainerKind.RowStruct!).Size;
        uint tableRows = trainerKind.AddedRowsOnly ? 1 : trainerKind.FirstAdded;
        uint tableSize = tableRows * (uint)trainerKind.Copies * (uint)trainerStride;
        var relocatable = new List<(string Name, uint Address, uint Size)>
        {
            (trainerKind.Table!, addedTrainersAddr, tableSize),
        };
        if (trainerKind.BaseTable is { } baseTable)
        {
            relocatable.Add((baseTable, baseTrainersAddr, trainerKind.BaseTableRows * (uint)trainerKind.Copies * (uint)trainerStride));
        }

        var functions = new (string Name, uint Address, string Body)[]
        {
            (names[0], 0x081DB000, "ctx.R0 = 107u;"),
            (names[1], 0x081DB010, "ctx.R0 = 107u;"),
            (names[2], 0x081DB020, "ctx.R0 = 120u;"),
            (names[3], 0x081DB030, "ctx.R0 = (ctx.R0 == 40 || ctx.R0 == 41) ? 1u : 0u;"),
        };
        var symbols = new List<(string Name, uint Address)>
        {
            ("gMain", mainAddr),
            ("gBattleTypeFlags", battleTypeFlagsAddr),
            ("gTrainerBattleParameter", battleParamsAddr),
            ("gADMG_RegistryCounts", countsAddr),
        };
        symbols.AddRange(relocatable.Select(r => (r.Name, r.Address)));

        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(
            symbols,
            functions.Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));

        Relocations.Reset();
        ContentRegistry.Reset();
        try
        {
            var countsLayout = layout.Struct("ADMG_RegistryCounts");
            Guest.U32(countsAddr + (uint)countsLayout[trainerKind.CountField].Offset, trainerKind.AddedRowsOnly ? 0 : trainerKind.FirstAdded);
            Relocations.Register([.. relocatable], [], (_, _) => { });
            var text = layout.StateLayout!.Text;
            var registry = new ContentRegistry(layout.Descriptor, new GameSymbols(native.Binding, layout.Descriptor), [trainerKind],
                value => text.Encode(value, value.Length + 1, value.Length), _ => { });
            registry.Install(null);

            ExpansionGame? first = null, second = null;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
                mod => first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
                mod => second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
            Assert.Empty(session.Errors);

            var roxanne = ContentRef.Base("TRAINER_ROXANNE_1");
            uint roxanneId = (uint)layout.Ids.Trainers["TRAINER_ROXANNE_1"];
            uint otherTrainerId = roxanneId + 1;
            var brawly = ContentRef.Of(otherTrainerId);

            // Non-table and fixed options are refused.
            Assert.Contains("only selector options", Assert.Throws<NotSupportedException>(() => first!.Config.ConfigureForTrainer(roxanne, "I_GEM_BOOST_POWER", 104)).Message);
            Assert.Contains("apply only partly", Assert.Throws<NotSupportedException>(() => first!.Config.ConfigureForTrainer(roxanne, "B_BADGE_BOOST", 103)).Message);

            // Mod-wide selection = GEN_5 (105), Roxanne = GEN_3 (103), Brawly = 500 (clamped to 120).
            first!.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_5");
            first.Config.ConfigureNamedForTrainer(roxanne, "B_CRIT_CHANCE", "GEN_6");
            ModManager.SetIndex(session[1].Manifest.Id, 0);
            second!.Config.ConfigureNamedForTrainer(roxanne, "B_CRIT_CHANCE", "GEN_3");
            first.Config.ConfigureForTrainer(brawly, "B_CRIT_CHANCE", 500);

            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.Config.ConfigureForTrainer(roxanne, "B_CRIT_CHANCE", 103));

            // Main.inBattle is a one-bit field: set its bit, as the game does
            var inBattleField = layout.Access("Main", "inBattle");
            uint inBattleByte = inBattleField.AddressIn(mainAddr);
            byte inBattleMask = (byte)(1 << inBattleField.Field!.BitShift);
            uint opponentAOffset = (uint)layout.Struct("_TrainerBattleParameter")["opponentA"].Offset;
            uint opponentBOffset = (uint)layout.Struct("_TrainerBattleParameter")["opponentB"].Offset;
            uint trainerFlag = checked((uint)layout.Constant("BATTLE_TYPE_TRAINER"));
            uint linkFlag = checked((uint)layout.Constant("BATTLE_TYPE_LINK"));

            void SetBattle(byte inBattle, uint battleType, uint oppA, uint oppB)
            {
                Memory.Write8(inBattleByte, inBattle != 0 ? inBattleMask : (byte)0);
                Memory.Write32(battleTypeFlagsAddr, battleType);
                // _TrainerBattleParameter is packed: opponentA and opponentB are unaligned, so write them a byte at a time
                for (int i = 0; i < 4; i++)
                {
                    Memory.Write8(battleParamsAddr + opponentAOffset + (uint)i, (byte)(oppA >> (8 * i)));
                    Memory.Write8(battleParamsAddr + opponentBOffset + (uint)i, (byte)(oppB >> (8 * i)));
                }
            }

            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                // Before battle: mod-wide selection (105).
                SetBattle(0, 0, 0, 0);
                Assert.Equal(105u, first.Config.Current(context, "B_CRIT_CHANCE"));

                // In trainer battle with opponentA == Roxanne: second mod (higher priority) wins -> 103.
                SetBattle(1, trainerFlag, roxanneId, 0);
                Assert.Equal(103u, first.Config.Current(context, "B_CRIT_CHANCE"));

                // Link battle with same opponent: normal value (105).
                SetBattle(1, trainerFlag | linkFlag, roxanneId, 0);
                Assert.Equal(105u, first.Config.Current(context, "B_CRIT_CHANCE"));

                // Different opponent: normal value (105).
                SetBattle(1, trainerFlag, otherTrainerId + 10, 0);
                Assert.Equal(105u, first.Config.Current(context, "B_CRIT_CHANCE"));

                // OpponentB matching works and clamps to maximum (500 -> 120).
                SetBattle(1, trainerFlag, otherTrainerId + 10, otherTrainerId);
                Assert.Equal(120u, first.Config.Current(context, "B_CRIT_CHANCE"));

                // Both opponents configured: opponentA wins.
                SetBattle(1, trainerFlag, roxanneId, otherTrainerId);
                Assert.Equal(103u, first.Config.Current(context, "B_CRIT_CHANCE"));

                // Battle ended (inBattle clear): normal value again (105).
                SetBattle(0, trainerFlag, roxanneId, 0);
                Assert.Equal(105u, first.Config.Current(context, "B_CRIT_CHANCE"));
            });
        }
        finally
        {
            Relocations.Reset();
            ContentRegistry.Reset();
        }
    }
}
