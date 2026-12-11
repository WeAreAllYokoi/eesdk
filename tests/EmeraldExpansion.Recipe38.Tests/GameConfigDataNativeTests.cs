using System.Text.Json;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string ConfigDataFeature = "config/data-variants";

    // A GetConfig option whose value is also baked into move data (B_BINDING_TURNS: binding moves' descriptions and data) and
    // an option read only in item data (I_GEM_BOOST_POWER: the gems' boost), selected through game.Config: the composed
    // gMovesInfo and gItemsInfo rows carry each selected generation's measured fields and text, and the GetConfig code path
    // reads the same value. Isolated private save and registry; nothing is installed.
    private static void VerifyConfigDataVariants(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        const string option = "B_BINDING_TURNS";
        var descriptor = game.Layout.Descriptor;
        uint Named(string name) => descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        uint gen4 = Named("GEN_4");

        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "config-data-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor).Where(kind => kind.Name is ExpansionContent.Moves or ExpansionContent.Items or ExpansionContent.TrainerClasses or ExpansionContent.Species or ExpansionContent.Types),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);

        // The build's measured writes for each selection
        Assert.True(descriptor.TryGetSection("configVariants", out var variants));
        JsonElement[] Writes(string name, uint value) =>
            variants.GetProperty("options").GetProperty(name).GetProperty("values").GetProperty(value.ToString()).EnumerateArray().ToArray();
        var writes = Writes(option, gen4);
        Assert.NotEmpty(writes);
        Assert.Contains(writes, w => w.TryGetProperty("data", out _)); // the descriptions change with the turn count
        const string gems = "I_GEM_BOOST_POWER";
        uint gen5 = Named("GEN_5");
        var gemWrites = Writes(gems, gen5);
        Assert.NotEmpty(gemWrites);
        Assert.All(gemWrites, w => Assert.Equal(("gItemsInfo", "holdEffectParam", 50L),
            (w.GetProperty("table").GetString(), w.GetProperty("field").GetString(), w.GetProperty("value").GetInt64()))); // Gen 5 gems: 1.5x
        Assert.True(descriptor.TryGetSection("structs", out var structs));

        var config = game.Config;
        Assert.Contains(option, config.FixedOptions); // compiled data reads it ...
        Assert.True(config.IsSelectable(option));     // ... and the build measured that data per value
        Assert.Throws<ArgumentOutOfRangeException>(() => config.Configure(option, 250));
        config.ConfigureNamed(option, "GEN_4");
        Assert.Equal(ConfigOptionKind.Data, config.Describe(gems).Kind);
        Assert.True(config.IsSelectable(gems));
        config.ConfigureNamed(gems, "GEN_5");
        // A table without a content registry (the battle environments, read by Nature Power): the selected value's scalar
        // fields are written into the loaded image before game code runs
        const string naturePower = "B_NATURE_POWER_MOVES";
        uint environmentValue = variants.GetProperty("options").GetProperty(naturePower).GetProperty("values").EnumerateObject()
            .Where(v => v.Value.GetArrayLength() > 0).Select(v => uint.Parse(v.Name)).First();
        var environmentWrites = Writes(naturePower, environmentValue);
        Assert.All(environmentWrites, w => Assert.Equal("gBattleEnvironmentInfo", w.GetProperty("table").GetString()));
        Assert.True(config.IsSelectable(naturePower));
        config.Configure(naturePower, environmentValue);
        // Trainer classes' Poké Balls, set per generation in gTrainerClasses (a registry table); the source
        // default changes nothing
        const string classBalls = "B_TRAINER_CLASS_POKE_BALLS";
        uint gen7 = Named("GEN_7");
        var ballWrites = Writes(classBalls, gen7);
        Assert.NotEmpty(ballWrites);
        Assert.All(ballWrites, w => Assert.Equal(("gTrainerClasses", "ball"), (w.GetProperty("table").GetString(), w.GetProperty("field").GetString())));
        Assert.Empty(Writes(classBalls, config.Default(context, classBalls)));
        Assert.True(config.IsSelectable(classBalls));
        config.ConfigureNamed(classBalls, "GEN_7");
        // Pointer changes: Secret Power's environment animations point at other existing battle animations (a table without a
        // registry, written in the image), Rapid Spin before Gen 8 has no additional effect (NULL), and Castform's and
        // Cherrim's form-change tables before Gen 5 are placed copies reached through the species rows
        const string secretPower = "B_SECRET_POWER_ANIMATION", rapidSpin = "B_SPEED_BUFFING_RAPID_SPIN", weatherForms = "B_WEATHER_FORMS";
        uint gen1 = Named("GEN_1");
        var animationWrites = Writes(secretPower, gen1);
        Assert.NotEmpty(animationWrites);
        Assert.All(animationWrites, w => Assert.Equal(("gBattleEnvironmentInfo", "secretPowerAnimation"),
            (w.GetProperty("table").GetString(), w.GetProperty("field").GetString())));
        Assert.All(animationWrites, w => Assert.StartsWith("gBattleAnimMove_", w.GetProperty("symbol").GetString()));
        var spinWrites = Writes(rapidSpin, gen1);
        Assert.Contains(spinWrites, w => w.GetProperty("field").GetString() == "additionalEffects" && w.GetProperty("pointer").GetUInt32() == 0);
        var formWrites = Writes(weatherForms, gen1);
        Assert.Contains(formWrites, w => (w.GetProperty("table").GetString(), w.GetProperty("field").GetString()) == ("gSpeciesInfo", "formChangeTable")
            && w.TryGetProperty("data", out _));
        foreach (string pointerOption in (string[])[secretPower, rapidSpin, weatherForms])
        {
            Assert.True(config.IsSelectable(pointerOption), pointerOption);
            config.ConfigureNamed(pointerOption, "GEN_1");
        }
        // The data backlog's options read only in item, move and species data: each takes its first measured value that
        // changes data; the others stay unselected and keep the source data
        var dataOnly = new (string Option, string Table, string Struct)[] { ("I_PRICE", "gItemsInfo", "ItemInfo"),
            ("C_UPDATED_MOVE_CATEGORIES", "gMovesInfo", "MoveInfo"), ("P_UPDATED_STATS", "gSpeciesInfo", "SpeciesInfo"),
            ("P_UPDATED_TYPES", "gSpeciesInfo", "SpeciesInfo"), ("P_UPDATED_ABILITIES", "gSpeciesInfo", "SpeciesInfo"),
            // Power item boost, evolution items from the bag
            ("I_POWER_ITEM_BOOST", "gItemsInfo", "ItemInfo"), ("I_USE_EVO_HELD_ITEMS_FROM_BAG", "gItemsInfo", "ItemInfo"),
            // form-change tables (placed copies through gSpeciesInfo.formChangeTable), measurable since relocated words are
            // compared by target: Giratina's Griseous Orb (OW_FOLLOWERS_WEATHER_FORMS writes the same Castform/Cherrim rows as
            // B_WEATHER_FORMS below, so it has its own run, config/follower-weather-forms)
            ("I_GRISEOUS_ORB_FORM_CHANGE", "gSpeciesInfo", "SpeciesInfo"),
            // Healing amounts (.effect points at the other built gItemEffect_* array), species friendship and
            // legendary perfect IVs (STANDARD_FRIENDSHIP and LEGENDARY_PERFECT_IV_COUNT now live in species_info.h)
            ("I_HEALTH_RECOVERY", "gItemsInfo", "ItemInfo"), ("I_SITRUS_BERRY_HEAL", "gItemsInfo", "ItemInfo"),
            ("P_UPDATED_FRIENDSHIP", "gSpeciesInfo", "SpeciesInfo"), ("P_LEGENDARY_PERFECT_IVS", "gSpeciesInfo", "SpeciesInfo") };
        var dataSelections = new Dictionary<string, (uint Value, JsonElement[] Writes)>();
        foreach (var (name, table, _) in dataOnly)
        {
            Assert.Equal(ConfigOptionKind.Data, config.Describe(name).Kind);
            Assert.True(config.IsSelectable(name), name);
            Assert.Empty(Writes(name, config.Default(context, name))); // the source value is the compiled data
            uint value = variants.GetProperty("options").GetProperty(name).GetProperty("values").EnumerateObject()
                .Where(v => v.Value.GetArrayLength() > 0).Select(v => uint.Parse(v.Name)).First();
            var measured = Writes(name, value);
            Assert.All(measured, w => Assert.Equal(table, w.GetProperty("table").GetString()));
            config.Configure(name, value);
            dataSelections[name] = (value, measured);
        }
        // The sell fraction is read by the sale code and by item data (treasure prices); selecting Gen 8 halves
        // instead of quartering the sale price, and the item rows take that generation's measured treasure prices
        const string sellFraction = "I_SELL_VALUE_FRACTION";
        Assert.True(config.IsSelectable(sellFraction));
        var sellWrites = Writes(sellFraction, Named("GEN_8"));
        Assert.All(sellWrites, w => Assert.Equal("gItemsInfo", w.GetProperty("table").GetString()));
        config.ConfigureNamed(sellFraction, "GEN_8");
        // Using Escape Rope reads I_KEY_ESCAPE_ROPE in C (before Gen 8 it is used up), and its item row takes the
        // source value (a Gen 8 key item) and is measured per value: Gen 7 writes only Escape Rope's row (price, pocket ...)
        const string escapeRope = "I_KEY_ESCAPE_ROPE";
        Assert.True(config.IsSelectable(escapeRope));
        Assert.Empty(Writes(escapeRope, config.Default(context, escapeRope)));
        var ropeWrites = Writes(escapeRope, Named("GEN_7"));
        Assert.NotEmpty(ropeWrites);
        Assert.All(ropeWrites, w => Assert.Equal(("gItemsInfo", Named("ITEM_ESCAPE_ROPE")),
            (w.GetProperty("table").GetString(), w.GetProperty("row").GetUInt32())));
        config.ConfigureNamed(escapeRope, "GEN_7");
        // Reusable TMs: the TM rows take I_REUSABLE_TMS's source value (FALSE); TRUE writes importance 1 on each TM row only
        const string reusableTms = "I_REUSABLE_TMS";
        Assert.True(config.IsSelectable(reusableTms));
        Assert.Empty(Writes(reusableTms, config.Default(context, reusableTms)));
        var tmWrites = Writes(reusableTms, 1);
        Assert.True(tmWrites.Length >= 50, $"{tmWrites.Length} TM rows");
        Assert.All(tmWrites, w => Assert.Equal(("gItemsInfo", "importance", 1L),
            (w.GetProperty("table").GetString(), w.GetProperty("field").GetString(), w.GetProperty("value").GetInt64())));
        Assert.Contains(tmWrites, w => w.GetProperty("row").GetUInt32() == Named("ITEM_TM_FOCUS_PUNCH"));
        config.Configure(reusableTms, 1);
        // The six trainer-pool rules set bit-fields of defaultPoolRules and every gPoolRulesetsList entry (tables
        // without a registry, written into the loaded image); all are FALSE in the source, TRUE turns each on
        string[] poolRules = ["B_POOL_RULE_SPECIES_CLAUSE", "B_POOL_RULE_EXCLUDE_FORMS", "B_POOL_RULE_ITEM_CLAUSE",
            "B_POOL_RULES_USE_ITEM_EXCLUSIONS", "B_POOL_RULE_MEGA_STONE_CLAUSE", "B_POOL_RULE_Z_CRYSTAL_CLAUSE"];
        var poolWrites = new Dictionary<string, JsonElement[]>();
        foreach (string rule in poolRules)
        {
            Assert.True(config.IsSelectable(rule), rule);
            Assert.Empty(Writes(rule, config.Default(context, rule)));
            poolWrites[rule] = Writes(rule, 1);
            Assert.Contains(poolWrites[rule], w => w.GetProperty("table").GetString() == "defaultPoolRules");
            Assert.All(poolWrites[rule], w => Assert.Contains(w.GetProperty("table").GetString(), (string[])["defaultPoolRules", "gPoolRulesetsList"]));
            config.Configure(rule, 1);
        }
        // C_UPDATED_MOVE_EFFECTS: moves' contest effects (gMovesInfo) and the effect descriptions (gContestEffects, placed text)
        const string contestEffects = "C_UPDATED_MOVE_EFFECTS";
        Assert.True(config.IsSelectable(contestEffects));
        var contestWrites = Writes(contestEffects, Named("GEN_5"));
        Assert.Contains(contestWrites, w => w.GetProperty("table").GetString() == "gMovesInfo" && w.GetProperty("field").GetString() == "contestEffect");
        Assert.Contains(contestWrites, w => w.GetProperty("table").GetString() == "gContestEffects");
        config.ConfigureNamed(contestEffects, "GEN_5");
        // P_LVL_UP_LEARNSETS: a generation's learnsets are placed per species through gSpeciesInfo.levelUpLearnset (lists
        // without pointers of their own); only species whose list differs from the source generation's are written
        const string learnsets = "P_LVL_UP_LEARNSETS";
        Assert.True(config.IsSelectable(learnsets));
        Assert.Empty(Writes(learnsets, config.Default(context, learnsets)));
        var learnsetWrites = Writes(learnsets, Named("GEN_3"));
        Assert.NotEmpty(learnsetWrites);
        Assert.All(learnsetWrites, w => Assert.Equal(("gSpeciesInfo", "levelUpLearnset"), (w.GetProperty("table").GetString(), w.GetProperty("field").GetString())));
        Assert.All(learnsetWrites, w => Assert.True(w.TryGetProperty("data", out _)));
        config.ConfigureNamed(learnsets, "GEN_3");
        // P_ARCEUS_UNIQUE_FORM_ICONS: before Gen 9 every Arceus form shows the Normal icon (a pointer to an icon the game has)
        const string arceusIcons = "P_ARCEUS_UNIQUE_FORM_ICONS";
        Assert.True(config.IsSelectable(arceusIcons));
        var arceusWrites = Writes(arceusIcons, Named("GEN_8"));
        Assert.Contains(arceusWrites, w => w.GetProperty("field").GetString() == "iconSprite" && w.GetProperty("symbol").GetString() == "gMonIcon_ArceusNormal");
        config.ConfigureNamed(arceusIcons, "GEN_8");
        // GBA-style graphics (both sets built): the species rows point at the <name>_Gba graphics when an option is selected;
        // Mega Evolution cries (always built): FALSE gives Mega forms their base form's cry
        uint bulbasaurRow = (uint)game.Ids.Species["SPECIES_BULBASAUR"], megaVenusaurRow = (uint)game.Ids.Species["SPECIES_VENUSAUR_MEGA"];
        var gbaWrites = Writes("P_GBA_STYLE_SPECIES_GFX", 1);
        Assert.Contains(gbaWrites, w => w.GetProperty("row").GetUInt32() == bulbasaurRow && w.GetProperty("field").GetString() == "frontPic"
            && w.GetProperty("symbol").GetString() == "gMonFrontPic_Bulbasaur_Gba");
        var gbaIconWrites = Writes("P_GBA_STYLE_SPECIES_ICONS", 1);
        Assert.Contains(gbaIconWrites, w => w.GetProperty("row").GetUInt32() == bulbasaurRow && w.GetProperty("symbol").GetString() == "gMonIcon_Bulbasaur_Gba");
        var megaCryWrites = Writes("P_MODIFIED_MEGA_CRIES", 0);
        Assert.Contains(megaCryWrites, w => w.GetProperty("row").GetUInt32() == megaVenusaurRow && w.GetProperty("field").GetString() == "cryId"
            && w.GetProperty("value").GetInt64() == Named("CRY_VENUSAUR"));
        foreach (string gbaOption in (string[])["P_GBA_STYLE_SPECIES_GFX", "P_GBA_STYLE_SPECIES_ICONS", "P_GBA_STYLE_SPECIES_FOOTPRINTS", "P_MODIFIED_MEGA_CRIES"])
            Assert.True(config.IsSelectable(gbaOption), gbaOption);
        config.Configure("P_GBA_STYLE_SPECIES_GFX", 1);
        config.Configure("P_GBA_STYLE_SPECIES_ICONS", 1);
        config.Configure("P_MODIFIED_MEGA_CRIES", 0);
        // P_SHEDINJA_BALL: the evolution scene reads it in C (a Gen 4+ Shedinja takes a Poke Ball from the bag), and Nincada's
        // evolution list takes the source value and is measured per value: Gen 3 places a list whose Shedinja split has no
        // Poke Ball condition (no pointers of its own, so it is placed data through gSpeciesInfo.evolutions)
        const string shedinjaBall = "P_SHEDINJA_BALL";
        Assert.True(config.IsSelectable(shedinjaBall));
        Assert.Empty(Writes(shedinjaBall, config.Default(context, shedinjaBall)));
        var shedinjaWrites = Writes(shedinjaBall, Named("GEN_3"));
        var shedinjaWrite = Assert.Single(shedinjaWrites);
        Assert.Equal(("gSpeciesInfo", "evolutions", (uint)game.Ids.Species["SPECIES_NINCADA"]),
            (shedinjaWrite.GetProperty("table").GetString(), shedinjaWrite.GetProperty("field").GetString(), shedinjaWrite.GetProperty("row").GetUInt32()));
        Assert.True(shedinjaWrite.TryGetProperty("data", out _));
        config.ConfigureNamed(shedinjaBall, "GEN_3");
        // Unselected: a species stat option nobody selects writes nothing, so its rows keep the source values
        const string evYields = "P_UPDATED_EVS";
        Assert.Equal(ConfigOptionKind.Data, config.Describe(evYields).Kind);
        // The type chart (a square table of values): Generation 1 matchups, with another mod's own pair taking precedence
        const string matchups = "B_UPDATED_TYPE_MATCHUPS";
        Assert.Equal(ConfigOptionKind.Table, config.Describe(matchups).Kind); // a GetConfig option, selectable through its measured cells
        Assert.True(config.IsSelectable(matchups));
        config.ConfigureNamed(matchups, "GEN_1");
        registry.For("native-proof-b").SetPair(ExpansionContent.Types, ContentRef.Base("TYPE_GHOST"), ContentRef.Base("TYPE_PSYCHIC"), 2 * ExpansionContent.NormalEffectiveness);
        Relocations.Freeze();

        uint Chart(string attacker, string defender) => game.Functions.Call(context, "ADMG_TypeChartEntry", Named(attacker), Named(defender)).Value;
        const uint Normal = ExpansionContent.NormalEffectiveness;
        Assert.Equal(Normal / 2, Chart("TYPE_GHOST", "TYPE_STEEL"));   // STL_RS before Generation 6
        Assert.Equal(Normal / 2, Chart("TYPE_DARK", "TYPE_STEEL"));
        Assert.Equal(Normal * 2, Chart("TYPE_BUG", "TYPE_POISON"));    // PSN_RS in Generation 1
        Assert.Equal(Normal * 2, Chart("TYPE_POISON", "TYPE_BUG"));    // BUG_RS
        Assert.Equal(Normal, Chart("TYPE_ICE", "TYPE_FIRE"));          // FIR_RS
        Assert.Equal(Normal * 2, Chart("TYPE_GHOST", "TYPE_PSYCHIC")); // the mod's pair, over Generation 1's immunity
        Assert.Equal(Named("GEN_1"), config.Current(context, matchups));

        var sellRows = sellWrites.Select(w => (w.GetProperty("row").GetUInt32(), w.GetProperty("field").GetString())).ToHashSet();
        foreach (var (name, table, structName) in dataOnly)
        {
            // Rows the sell fraction (selected later) also writes hold its value; see below
            AssertComposed(dataSelections[name].Writes.Where(w => name != "I_PRICE"
                || !sellRows.Contains((w.GetProperty("row").GetUInt32(), w.GetProperty("field").GetString()))).ToArray(), table, structName);
            Assert.Equal(dataSelections[name].Value, config.Current(context, name));
        }
        // I_PRICE (selected above) also writes item prices: each option is measured with the other at its source value, so
        // where both write a row the composed price is the last selection's, not the combined value (a known limit of
        // measuring options one at a time). Check the sell fraction on the rows I_PRICE leaves alone.
        var priceRows = dataSelections["I_PRICE"].Writes.Select(w => (w.GetProperty("row").GetUInt32(), w.GetProperty("field").GetString())).ToHashSet();
        AssertComposed(sellWrites.Where(w => !priceRows.Contains((w.GetProperty("row").GetUInt32(), w.GetProperty("field").GetString()))).ToArray(), "gItemsInfo", "ItemInfo");
        uint potion = Named("ITEM_POTION");
        Assert.Equal(game.Functions.Call(context, "GetItemPrice", potion).Value / 2, game.Functions.Call(context, "GetItemSellPrice", potion).Value);
        // Through the consumers: GetItemPrice reads the composed price
        foreach (var write in dataSelections["I_PRICE"].Writes.Where(w => w.GetProperty("field").GetString() == "price"
            && !sellRows.Contains((w.GetProperty("row").GetUInt32(), "price"))).Take(5))
            Assert.Equal((uint)write.GetProperty("value").GetInt64(), game.Functions.Call(context, "GetItemPrice", write.GetProperty("row").GetUInt32()).Value);
        Assert.Equal(config.Default(context, evYields), config.Current(context, evYields));

        AssertComposed(writes, "gMovesInfo", "MoveInfo");
        AssertComposed(gemWrites, "gItemsInfo", "ItemInfo");
        AssertComposed(environmentWrites, "gBattleEnvironmentInfo", "BattleEnvironment");
        AssertComposed(ballWrites, "gTrainerClasses", "TrainerClass");
        AssertComposed(animationWrites, "gBattleEnvironmentInfo", "BattleEnvironment");
        AssertComposed(spinWrites, "gMovesInfo", "MoveInfo");
        AssertComposed(formWrites, "gSpeciesInfo", "SpeciesInfo");
        AssertComposed(shedinjaWrites, "gSpeciesInfo", "SpeciesInfo");
        AssertComposed(ropeWrites, "gItemsInfo", "ItemInfo");
        AssertComposed(tmWrites, "gItemsInfo", "ItemInfo");
        foreach (string rule in poolRules)
            foreach (string table in (string[])["defaultPoolRules", "gPoolRulesetsList"])
                AssertComposed(poolWrites[rule].Where(w => w.GetProperty("table").GetString() == table).ToArray(), table, "PoolRules");
        AssertComposed(contestWrites.Where(w => w.GetProperty("table").GetString() == "gContestEffects").ToArray(), "gContestEffects", "ContestEffect");
        AssertComposed(contestWrites.Where(w => w.GetProperty("table").GetString() == "gMovesInfo").ToArray(), "gMovesInfo", "MoveInfo");
        AssertComposed(learnsetWrites, "gSpeciesInfo", "SpeciesInfo");
        AssertComposed(arceusWrites, "gSpeciesInfo", "SpeciesInfo");
        AssertComposed(megaCryWrites, "gSpeciesInfo", "SpeciesInfo");
        AssertComposed(gbaWrites, "gSpeciesInfo", "SpeciesInfo");
        AssertComposed(gbaIconWrites, "gSpeciesInfo", "SpeciesInfo");
        // Through the consumer: Bulbasaur's Gen 3 list learns Growl at level 4 (Gen 9: level 1). struct LevelUpMove is a 32-bit
        // move and a 16-bit level, 8 bytes per entry
        uint bulbasaurMoves = game.Functions.Call(context, "GetSpeciesLevelUpLearnset", Named("SPECIES_BULBASAUR")).Value;
        Assert.Equal((Named("MOVE_GROWL"), 4u), (Memory.Read32(bulbasaurMoves + 8), (uint)Memory.Read16(bulbasaurMoves + 12)));
        Assert.Equal(1u, game.Functions.Call(context, "GetItemImportance", Named("ITEM_TM_FOCUS_PUNCH")).Value);
        // The relearner's TM menu reads the same selection: with TMs reusable, teaching no longer uses the TM up
        uint relearnerState = game.Symbols.Address("gMoveRelearnerState");
        Memory.Write32(relearnerState, Named("MOVE_RELEARNER_TM_MOVES"));
        Memory.Write32(game.Symbols.Address("gRelearnMode"), 0); // not RELEARN_MODE_SCRIPT
        Assert.Equal(0u, game.Functions.Call(context, "ShouldConsumeTmItem", Named("MOVE_FOCUS_PUNCH")).Value);
        Memory.Write32(relearnerState, 0);
        Assert.Equal(Named("GEN_7"), config.Current(context, escapeRope));
        // Through the consumer: GetItemEffect returns the Gen 1-6 Super Potion array, which heals 50 (60 from Gen 7)
        Assert.Equal(Named("GEN_1"), dataSelections["I_HEALTH_RECOVERY"].Value);
        uint superPotionEffect = game.Functions.Call(context, "GetItemEffect", Named("ITEM_SUPER_POTION")).Value;
        Assert.Equal(50, Memory.Read8(superPotionEffect + 6));
        Assert.Equal(Named("GEN_3"), config.Current(context, shedinjaBall));
        foreach (string pointerOption in (string[])[secretPower, rapidSpin, weatherForms])
            Assert.Equal(gen1, config.Current(context, pointerOption)); // the GetConfig code path reads the same generation
        Assert.Equal(gen7, config.Current(context, classBalls));
        Assert.Equal(environmentValue, config.Current(context, naturePower));
        Assert.Equal(gen5, config.Current(context, gems));
        Assert.NotEqual(gen5, config.Default(context, gems));

        Assert.Equal(gen4, config.Current(context, option)); // the GetConfig code path reads the same generation
        Assert.NotEqual(gen4, config.Default(context, option));

        void AssertComposed(JsonElement[] measured, string symbol, string structName) => AssertConfigWrites(game, structs, measured, symbol, structName);
    }

    // Each measured write of a config option, read back from the composed table (a relocated registry table or the loaded
    // image): scalar fields and bit-fields, placed data, pointers to existing game symbols and constant pointers.
    private static void AssertConfigWrites(ExpansionGame game, JsonElement structs, JsonElement[] measured, string symbol, string structName)
    {
        var layout = structs.GetProperty(structName);
        uint stride = layout.GetProperty("size").GetUInt32();
        JsonElement Field(string name) => layout.GetProperty("fields").EnumerateArray().First(f => f.GetProperty("name").GetString() == name);
        uint table = Relocations.Symbols.Any(s => s.Name == symbol) ? Relocations.AddressOf(symbol) : game.Symbols.Address(symbol);
        foreach (var write in measured)
        {
            uint row = write.GetProperty("row").GetUInt32();
            var field = Field(write.GetProperty("field").GetString()!);
            uint at = table + row * stride + field.GetProperty("offset").GetUInt32();
            if (write.TryGetProperty("symbol", out var target)) // existing game data, by its address in this build
            {
                Assert.Equal(game.Symbols.Address(target.GetString()!) + write.GetProperty("addend").GetUInt32(), Memory.Read32(at));
                continue;
            }
            if (write.TryGetProperty("pointer", out var constant)) // NULL
            {
                Assert.Equal(constant.GetUInt32(), Memory.Read32(at));
                continue;
            }
            if (write.TryGetProperty("data", out var data))
            {
                byte[] expected = Convert.FromHexString(data.GetString()!);
                uint pointer = Memory.Read32(at);
                Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(i => Memory.Read8(pointer + (uint)i)).ToArray());
                continue;
            }

            // The field's bytes as one little-endian integer, as measured (an array field, such as a species' types, whole)
            int size = field.GetProperty("size").GetInt32();
            var raw = System.Numerics.BigInteger.Zero;
            for (int i = 0; i < size; i++) raw |= (System.Numerics.BigInteger)Memory.Read8(at + (uint)i) << (8 * i);
            if (field.TryGetProperty("bitfield", out var bits))
                raw = (raw >> bits.GetProperty("shift").GetInt32()) & ((System.Numerics.BigInteger.One << bits.GetProperty("bits").GetInt32()) - 1);
            Assert.Equal(System.Numerics.BigInteger.Parse(write.GetProperty("value").GetRawText(), System.Globalization.CultureInfo.InvariantCulture), raw);
        }
    }
}
