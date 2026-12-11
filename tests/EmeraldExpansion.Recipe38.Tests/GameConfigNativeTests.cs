using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string RuntimeConfigFeature = "config/runtime-table";

    // Expansion's GetConfig table selected at run time through ADMG_GetConfig: an inline consumer (Pokérus in the party),
    // the GetConfigInternal path the battle script command and debug menu use, the player's order between mods and clamping.
    private static void VerifyRuntimeConfig(ExpansionGame first, ExpansionGame second, GuestContext context)
    {
        Assert.False(Relocations.IsFrozen); // options are selected while mods load
        var descriptor = first.Layout.Descriptor;
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        var config = first.Config;
        // The second mod is above the first: where both select an option, the second's selection is the one the game uses
        ModManager.SetIndex(second.Mod.Manifest.Id, 0);
        Assert.Contains("P_POKERUS_ENABLED", config.Options);
        Assert.Contains("B_CRIT_CHANCE", config.Options);
        uint pokerusTag = Named("CONFIG_POKERUS_ENABLED"), critTag = Named("CONFIG_B_CRIT_CHANCE");
        Assert.Equal(0u, Call("ADMG_IsConfigKnown", Named("CONFIG_COUNT")));
        // Options also read by compiled data are fixed and refused; directly read ones routed through GetConfig are selectable.
        Assert.Contains("B_UPDATED_MOVE_DATA", config.FixedOptions);
        Assert.Throws<NotSupportedException>(() => config.Configure("B_UPDATED_MOVE_DATA", 0));
        Assert.True(config.IsSelectable("B_RECALCULATE_STATS"));
        Assert.True(config.IsSelectable("B_METRONOME_MOVES"));

        // Source defaults pass through unchanged with no selection.
        Assert.Equal(1u, config.Default(context, "P_POKERUS_ENABLED"));
        Assert.Equal(1u, config.Current(context, "P_POKERUS_ENABLED"));
        Assert.Equal(config.Default(context, "B_CRIT_CHANCE"), Call("GetConfigInternal", critTag));
        // Every option added to the selector keeps Emerald Expansion's value while unselected: the selector's default and
        // current value equal the source value the descriptor's compiler evaluated (ADMG_DEFAULT_<name>), and the option's
        // maximum admits it.
        int extras = 0;
        foreach (string name in config.Options)
        {
            if (!descriptor.TryGetNamedValue("ADMG_DEFAULT_" + name, out long source)) continue;
            uint compiled = unchecked((uint)source);
            Assert.True(compiled == config.Default(context, name), $"{name}: default {config.Default(context, name)}, source {compiled}");
            Assert.True(compiled == config.Current(context, name), $"{name}: unselected value {config.Current(context, name)}, source {compiled}");
            Assert.True(config.MaximumOf(context, name) >= compiled, $"{name}: maximum {config.MaximumOf(context, name)} below its source value {compiled}");
            extras++;
        }
        Assert.True(extras >= 300, $"only {extras} extra options checked");

        // A party Pokémon with Pokérus: the inline GetConfig(POKERUS_ENABLED) consumers see it while enabled.
        uint mon = first.Symbols.Address("gParties"), value = NativeMemory.Allocate(4, "config-proof-value");
        Call("ZeroMonData", mon);
        void Set(string field, uint data) { Memory.Write32(value, data); Call("SetMonData", mon, Named(field), value); }
        Set("MON_DATA_SPECIES", (uint)first.Ids.Species["SPECIES_ZIGZAGOON"]);
        Set("MON_DATA_POKERUS", 0x13); // strain 1, three days left
        Assert.NotEqual(0u, Call("IsPokerusInParty"));
        Assert.NotEqual(0u, Call("CheckMonPokerus", mon));

        // Disabled through the SDK: the same compiled consumers now treat Pokérus as absent.
        config.Configure("P_POKERUS_ENABLED", 0);
        Assert.Equal(0u, Call("IsPokerusInParty"));
        Assert.Equal(0u, Call("CheckMonPokerus", mon));
        Assert.Equal(0u, Call("GetConfigInternal", pokerusTag)); // script command and debug menu path
        Assert.Equal(1u, config.Default(context, "P_POKERUS_ENABLED"));
        Assert.Equal(0u, second.Config.Current(context, "P_POKERUS_ENABLED")); // every mod reads the one selection

        // The mod higher in the list wins; a value above the option's storage maximum is clamped like SetConfig.
        uint maximum = config.MaximumOf(context, "P_POKERUS_ENABLED");
        second.Config.Configure("P_POKERUS_ENABLED", maximum + 7);
        Assert.Equal(maximum, Call("GetConfigInternal", pokerusTag));
        Assert.NotEqual(0u, Call("IsPokerusInParty"));

        // A generation option by its measured constant.
        config.ConfigureNamed("B_CRIT_CHANCE", "GEN_3");
        Assert.Equal(Named("GEN_3"), Call("GetConfigInternal", critTag));
        Assert.Equal(Named("GEN_3"), config.Current(context, "B_CRIT_CHANCE"));

        // An include/config option Expansion reads directly, added to the same selector: eggs hatch at level 1
        // from Generation 4 (the source default) and at level 5 before, read where CreateEgg builds the egg.
        Assert.Equal(ConfigOptionKind.Table, config.Describe("P_EGG_HATCH_LEVEL").Kind);
        Assert.NotEqual(0u, Call("ADMG_IsConfigKnown", Named("CONFIG_P_EGG_HATCH_LEVEL")));
        uint EggLevel()
        {
            Call("ZeroMonData", mon);
            Call("CreateEgg", mon, (uint)first.Ids.Species["SPECIES_ZIGZAGOON"], 0);
            return Call("GetMonData2", mon, Named("MON_DATA_LEVEL"));
        }
        Assert.Equal(1u, EggLevel());
        config.ConfigureNamed("P_EGG_HATCH_LEVEL", "GEN_3");
        Assert.Equal(Named("GEN_3"), config.Current(context, "P_EGG_HATCH_LEVEL"));
        Assert.Equal(5u, EggLevel());
        Assert.NotEqual(Named("GEN_3"), config.Default(context, "P_EGG_HATCH_LEVEL"));

        // An AI tuning option by its own named value; AI_ROLL_RANDOM is the largest and is not clamped.
        Assert.Equal(Named("AI_ROLL_MEDIAN"), config.Default(context, "AI_ROLL_DEFENDING"));
        Assert.Equal(Named("AI_ROLL_RANDOM"), config.MaximumOf(context, "AI_ROLL_DEFENDING"));
        config.ConfigureNamed("AI_ROLL_DEFENDING", "AI_ROLL_RANDOM");
        Assert.Equal(Named("AI_ROLL_RANDOM"), config.Current(context, "AI_ROLL_DEFENDING"));
        Assert.True(config.IsSelectable("B_EXP_CAP_TYPE"));          // its caps.h #if now checks the source value
        // Options that chose code, graphics or script paths at compile time are selector options now
        foreach (string option in (string[])["B_TRAINER_CLASS_POKE_BALLS", "B_SHOW_EFFECTIVENESS", "P_EV_CAP", "B_LAST_USED_BALL_CYCLE",
            "OW_ROCK_CLIMB_FIELD_MOVE", "OW_DEFOG_FIELD_MOVE", "P_SUMMARY_SCREEN_IV_EV_TILESET", "OW_POISON_DAMAGE", "I_REPEL_LURE_MENU"])
            Assert.NotEqual(0u, Call("ADMG_IsConfigKnown", Named("CONFIG_" + option)));
        foreach (string option in (string[])["B_SHOW_EFFECTIVENESS", "P_EV_CAP", "B_LAST_USED_BALL_CYCLE", "OW_ROCK_CLIMB_FIELD_MOVE",
            "OW_DEFOG_FIELD_MOVE", "P_SUMMARY_SCREEN_IV_EV_TILESET", "OW_POISON_DAMAGE", "I_REPEL_LURE_MENU"])
            Assert.True(config.IsSelectable(option), option);
        // The trainer-class Poké Balls also change table data, which needs content registries (none in this fixture; the
        // data-variant run selects it with them)
        Assert.False(config.IsSelectable("B_TRAINER_CLASS_POKE_BALLS"));
        Assert.Contains("content registries", config.Describe("B_TRAINER_CLASS_POKE_BALLS").Reason);
        // The PP window colours and the field-move unlocks follow the selection through the consumers' entry points
        // (BattlePutTextOnWindow and IsFieldMoveUnlocked); the window and field-move tables hold only the source values
        uint seen = 13u | (15u << 8), never = 12u | (11u << 8);
        Assert.Equal(seen, Call("ADMG_GetBattlePpWindowColors")); // SHOW_EFFECTIVENESS_SEEN in the source
        config.ConfigureNamed("B_SHOW_EFFECTIVENESS", "SHOW_EFFECTIVENESS_NEVER");
        Assert.Equal(Named("SHOW_EFFECTIVENESS_NEVER"), config.Current(context, "B_SHOW_EFFECTIVENESS"));
        Assert.Equal(never, Call("ADMG_GetBattlePpWindowColors"));
        second.Config.ConfigureNamed("B_SHOW_EFFECTIVENESS", "SHOW_EFFECTIVENESS_ALWAYS");
        Assert.Equal(seen, Call("ADMG_GetBattlePpWindowColors"));
        uint rockClimb = Named("FIELD_MOVE_ROCK_CLIMB"), defog = Named("FIELD_MOVE_DEFOG");
        Assert.Equal(0u, Call("ADMG_IsFieldMoveUnlocked", rockClimb));
        Assert.Equal(0u, Call("ADMG_IsFieldMoveUnlocked", defog));
        config.ConfigureNamed("OW_ROCK_CLIMB_FIELD_MOVE", "TRUE");
        Assert.Equal(1u, config.Current(context, "OW_ROCK_CLIMB_FIELD_MOVE"));
        Assert.Equal(0u, config.Default(context, "OW_ROCK_CLIMB_FIELD_MOVE")); // Rock Climb is off in the source
        Assert.Equal(1u, Call("ADMG_IsFieldMoveUnlocked", rockClimb));
        Assert.Equal(0u, Call("ADMG_IsFieldMoveUnlocked", defog)); // unselected: keeps the source value
        second.Config.ConfigureNamed("OW_DEFOG_FIELD_MOVE", "TRUE");
        Assert.Equal(1u, Call("ADMG_IsFieldMoveUnlocked", defog));

        // Option names right after a "(" follow the selection too. Two contrasting
        // selections each, through the real consumers.
        // B_FRIENDSHIP_BOOST in CalculateMonStats: with full friendship every stat but HP gains a tenth
        Assert.True(config.IsSelectable("B_FRIENDSHIP_BOOST"));
        Call("ZeroMonData", mon);
        Call("CreateRandomMon", mon, (uint)first.Ids.Species["SPECIES_ZIGZAGOON"], 50);
        Set("MON_DATA_FRIENDSHIP", Named("MAX_FRIENDSHIP"));
        uint Attack() { Call("CalculateMonStats", mon); return Call("GetMonData2", mon, Named("MON_DATA_ATK")); }
        Assert.Equal(0u, config.Default(context, "B_FRIENDSHIP_BOOST")); // off in the source
        config.ConfigureNamed("B_FRIENDSHIP_BOOST", "FALSE");
        uint plain = Attack();
        second.Config.ConfigureNamed("B_FRIENDSHIP_BOOST", "TRUE");
        Assert.Equal(plain + plain / 10, Attack());

        // B_OVERWORLD_SNOW in TryFieldEffects: overworld snow starts Snow from Gen 9 and Hail before, and the start message
        // (gWeatherStartsStringIds, chosen where the index is set) follows
        Assert.True(config.IsSelectable("B_OVERWORLD_SNOW"));
        uint battleWeather = first.Symbols.Address("gBattleWeather"), communication = first.Symbols.Address("gBattleCommunication");
        uint startMessages = first.Symbols.Address("gWeatherStartsStringIds");
        Memory.Write8(first.Symbols.Address("gWeather") + (uint)first.Layout.Struct("Weather")["currWeather"].Offset, (byte)Named("WEATHER_SNOW"));
        Memory.Write32(first.Symbols.Address("gBattleTypeFlags"), 0);
        config.ConfigureNamed("B_OVERWORLD_WEATHER_OVERRIDE", "GEN_8"); // this fixture has no battle structures
        uint pushed = 0;
        first.Functions.Wrap("BattleScriptPushCursorAndCallback", (call, _) => pushed = call.Argument(0)); // no battle stacks here
        (uint Weather, uint Message) Start()
        {
            Memory.Write16(battleWeather, 0);
            pushed = 0;
            Assert.NotEqual(0u, Call("TryFieldEffects", Named("FIELD_EFFECT_OVERWORLD_WEATHER")));
            Assert.Equal(first.Symbols.Address("BattleScript_OverworldWeatherStarts"), pushed);
            uint chooser = Memory.Read8(communication + Named("MULTISTRING_CHOOSER"));
            return (Memory.Read16(battleWeather), Memory.Read16(startMessages + 2 * chooser));
        }
        config.ConfigureNamed("B_OVERWORLD_SNOW", "GEN_9");
        Assert.Equal((Named("B_WEATHER_SNOW"), Named("STRINGID_ITISSNOWING")), Start());
        second.Config.ConfigureNamed("B_OVERWORLD_SNOW", "GEN_8");
        Assert.Equal((Named("B_WEATHER_HAIL"), Named("STRINGID_ITISHAILING")), Start());

        // Options read only in C code joined the selector. Representative consumers across subsystems, each with
        // its source value first and then contrasting selections.
        uint SaveBlock(string pointer, string layout)
        {
            uint at = Memory.Read32(first.Symbols.Address(pointer));
            if (at != 0) return at;
            at = NativeMemory.Allocate(first.Layout.Struct(layout).Size, "config-proof-" + layout);
            Memory.Write32(first.Symbols.Address(pointer), at);
            return at;
        }
        SaveBlock("gSaveBlock2Ptr", "SaveBlock2");
        uint save3 = SaveBlock("gSaveBlock3Ptr", "SaveBlock3");
        uint save1 = SaveBlock("gSaveBlock1Ptr", "SaveBlock1");

        // Rematches (battle_setup.c): the rematch step counter only runs once the player has enough badges (the inlined
        // HasEnoughBadgesForRematch). Three badges are not enough at the source value 5, enough at 3, not enough at 4.
        Assert.Equal(5u, config.Default(context, "OW_REMATCH_BADGE_COUNT"));
        foreach (string badge in (string[])["FLAG_BADGE01_GET", "FLAG_BADGE02_GET", "FLAG_BADGE03_GET"])
            Call("FlagSet", (uint)first.Ids.Flags[badge]);
        uint rematchSteps = save1 + (uint)first.Layout.Struct("SaveBlock1")["trainerRematchStepCounter"].Offset;
        int Step() { Memory.Write8(rematchSteps, 10); Call("IncrementRematchStepCounter"); return Memory.Read8(rematchSteps); }
        Assert.Equal(10, Step());
        config.Configure("OW_REMATCH_BADGE_COUNT", 3);
        Assert.Equal(11, Step());
        second.Config.Configure("OW_REMATCH_BADGE_COUNT", 4);
        Assert.Equal(10, Step());

        // The DexNav chain (dexnav.c) stops at the cap: 100 in the source, then 200
        uint chain = save3 + (uint)first.Layout.Struct("SaveBlock3")["dexNavChain"].Offset;
        Memory.Write8(chain, 100);
        Call("IncrementDexNavChain");
        Assert.Equal(100, Memory.Read8(chain));
        config.Configure("DEXNAV_CHAIN_MAX", 200);
        Call("IncrementDexNavChain");
        Assert.Equal(101, Memory.Read8(chain));

        // Pokérus infection (pokerus.c): odds 0 never infect the party, odds 65535 of 65536 do
        Call("ZeroMonData", mon);
        Call("CreateRandomMon", mon, (uint)first.Ids.Species["SPECIES_ZIGZAGOON"], 50);
        Memory.Write8(first.Party.CountAddress, 1);
        uint Infected()
        {
            Set("MON_DATA_POKERUS", 0);
            Call("RandomlyGivePartyPokerus");
            return Call("GetMonData2", mon, Named("MON_DATA_POKERUS"));
        }
        config.Configure("P_POKERUS_INFECTION_ODDS", 0);
        Assert.Equal(0u, Infected());
        second.Config.Configure("P_POKERUS_INFECTION_ODDS", 65535);
        Assert.NotEqual(0u, Infected());

        // Evolution (pokemon.c): from Gen 4, the source value, an Everstone does not stop Kadabra's trade evolution
        uint kadabra = (uint)first.Ids.Species["SPECIES_KADABRA"], stop = NativeMemory.Allocate(4, "config-proof-stop");
        Call("ZeroMonData", mon);
        Call("CreateRandomMon", mon, kadabra, 30);
        Set("MON_DATA_HELD_ITEM", (uint)first.Ids.Items["ITEM_EVERSTONE"]);
        uint Traded() => Call("GetEvolutionTargetSpecies", mon, Named("EVO_MODE_TRADE"), 0, 0, stop, 0);
        Assert.Equal((uint)first.Ids.Species["SPECIES_ALAKAZAM"], Traded());
        config.ConfigureNamed("P_KADABRA_EVERSTONE", "GEN_3");
        Assert.Equal(0u, Traded());

        // Text speed (text.c): the slow modifier, once a constant table entry, follows the selection; instant text overrides
        Assert.Equal(Named("OPTIONS_TEXT_SPEED_SLOW"), Call("GetPlayerTextSpeed")); // a zeroed save holds the slow option (0)
        Assert.Equal(config.Default(context, "TEXT_SPEED_SLOW_MODIFIER"), Call("GetPlayerTextSpeedModifier"));
        config.Configure("TEXT_SPEED_SLOW_MODIFIER", 7);
        Assert.Equal(7u, Call("GetPlayerTextSpeedModifier"));
        Assert.Equal(Named("OPTIONS_TEXT_SPEED_SLOW"), Call("GetPlayerTextSpeed"));
        config.ConfigureNamed("TEXT_SPEED_INSTANT", "TRUE");
        Assert.Equal(Named("OPTIONS_TEXT_SPEED_INSTANT"), Call("GetPlayerTextSpeed"));
        // The other three modifiers, once the rest of that table, follow their selections too
        Assert.Equal(config.Default(context, "TEXT_SPEED_INSTANT_MODIFIER"), Call("GetPlayerTextSpeedModifier"));
        config.Configure("TEXT_SPEED_INSTANT_MODIFIER", 20);
        Assert.Equal(20u, Call("GetPlayerTextSpeedModifier"));
        second.Config.ConfigureNamed("TEXT_SPEED_INSTANT", "FALSE");
        var textSpeed = first.Layout.Struct("SaveBlock2")["optionsTextSpeed"];
        uint textSpeedAt = Memory.Read32(first.Symbols.Address("gSaveBlock2Ptr")) + (uint)textSpeed.Offset;
        // The speeds are consecutive: OPTIONS_TEXT_SPEED_SLOW, _MID, _FAST, _INSTANT (include/constants/global.h)
        uint slow = Named("OPTIONS_TEXT_SPEED_SLOW");
        Assert.Equal(slow + 3, Named("OPTIONS_TEXT_SPEED_INSTANT"));
        void SetTextSpeed(uint speed)
        {
            uint mask = ((1u << textSpeed.BitCount) - 1) << textSpeed.BitShift;
            Memory.Write16(textSpeedAt, (ushort)((Memory.Read16(textSpeedAt) & ~mask) | (speed << textSpeed.BitShift)));
            Assert.Equal(speed, Call("GetPlayerTextSpeed"));
        }
        foreach (var (speed, modifier) in new[] { (slow + 1, "TEXT_SPEED_MEDIUM_MODIFIER"), (slow + 2, "TEXT_SPEED_FAST_MODIFIER") })
        {
            SetTextSpeed(speed);
            Assert.Equal(config.Default(context, modifier), Call("GetPlayerTextSpeedModifier"));
            config.Configure(modifier, 9);
            Assert.Equal(9u, Call("GetPlayerTextSpeedModifier"));
        }
        SetTextSpeed(slow);

        // The battle volatile timers. Each Volatiles field is declared with ADMG_VOLATILE_TIMER_MAX (15) bits of
        // range; the selector stops at 15, at 12 for Disable (which adds up to 3 random turns) and at 14 for a rampage
        // (which keeps its count plus one), so no selection can overflow the field.
        foreach (var (option, added) in new[] { ("B_DISABLE_TIMER", 3u), ("B_EMBARGO_TIMER", 0u), ("B_ENCORE_TIMER", 0u),
            ("B_HEAL_BLOCK_TIMER", 0u), ("B_LASER_FOCUS_TIMER", 0u), ("B_MAGNET_RISE_TIMER", 0u), ("B_RAMPAGE_TURNS", 1u),
            ("B_SLOW_START_TIMER", 0u), ("B_SYRUP_BOMB_TIMER", 0u), ("B_TAUNT_TIMER", 0u), ("B_TELEKINESIS_TIMER", 0u),
            ("B_THROAT_CHOP_TIMER", 0u), ("B_TORMENT_TIMER", 0u), ("B_WRAP_TURNS", 0u) })
        {
            Assert.True(config.IsSelectable(option), option);
            Assert.True(config.MaximumOf(context, option) + added <= 15, $"{option} can reach {config.MaximumOf(context, option) + added}");
        }
        // Perish Song (HandleSetEffectPerishSong) sets the selected count instead of upstream's literal 3, and its field
        // holds ADMG_VOLATILE_TIMER_MAX like the others. One battler with a fresh BattleStruct (no move result) and no Prankster
        // boost (set only when a move is used in battle); the game's own GetBattlerVolatile and SetMonVolatile read and clear it
        Assert.True(config.MaximumOf(context, "B_PERISH_SONG_TIMER") <= 15);
        uint battleStructPointer = first.Symbols.Address("gBattleStruct"), savedBattleStruct = Memory.Read32(battleStructPointer);
        Memory.Write32(battleStructPointer, NativeMemory.Allocate(first.Layout.Struct("BattleStruct").Size, "config-proof-BattleStruct"));
        Memory.Write8(first.Symbols.Address("gBattlersCount"), 1);
        uint perishSong = Named("VOLATILE_PERISH_SONG"), perishTimer = Named("VOLATILE_PERISH_SONG_TIMER");
        void ClearPerishSong() { Call("SetMonVolatile", 0, perishSong, 0); Call("SetMonVolatile", 0, perishTimer, 0); }
        // Zeroed, the calculation and effect say battler 0 and that the effect applies; the message counts as printed already
        uint perishCalculation = NativeMemory.Allocate(first.Layout.Struct("BattleCalcValues").Size, "config-proof-perish-song-calculation");
        uint perishEffect = NativeMemory.Allocate(32, "config-proof-perish-song-effect");
        var messagePrinted = first.Layout.Access("BattleStruct", "messagePrinted");
        uint printedByte = messagePrinted.AddressIn(Memory.Read32(battleStructPointer)) + (uint)messagePrinted.Field!.BitShift / 8;
        Memory.Write8(printedByte, (byte)(Memory.Read8(printedByte) | (1 << (messagePrinted.Field.BitShift % 8))));
        uint PerishCount()
        {
            ClearPerishSong();
            Call("HandleSetEffectPerishSong", perishCalculation, perishEffect);
            Assert.Equal(1u, Call("GetBattlerVolatile", 0, perishSong));
            return Call("GetBattlerVolatile", 0, perishTimer);
        }
        Assert.Equal(3u, PerishCount()); // the source value
        config.Configure("B_PERISH_SONG_TIMER", 7);
        Assert.Equal(7u, PerishCount());
        config.Configure("B_PERISH_SONG_TIMER", 15);
        Assert.Equal(15u, PerishCount()); // the largest selection fits the field
        ClearPerishSong();
        Memory.Write8(first.Symbols.Address("gBattlersCount"), 0);
        Memory.Write32(battleStructPointer, savedBattleStruct);
        // The DexNav hidden-ability chances are percentages
        foreach (int level in (int[])[0, 5, 10, 25, 50, 100])
            Assert.Equal(100u, config.MaximumOf(context, $"SEARCHLEVEL{level}_ABILITYCHANCE"));

        // Synchronize (ow_abilities.c builds every generation's rules): with a Synchronize Abra
        // leading, a roamer never takes its nature under the source rules (GEN_LATEST), takes it under GEN_8, and under GEN_7
        // a gift Pokemon takes it while a roamer does not
        Memory.Write8(first.Symbols.Address("gPartiesCount") + Named("B_TRAINER_PLAYER"), 1);
        Call("CreateRandomMon", mon, (uint)first.Ids.Species["SPECIES_ABRA"], 30);
        Set("MON_DATA_ABILITY_NUM", 0);
        Assert.Equal(Named("ABILITY_SYNCHRONIZE"), Call("GetMonAbility", mon));
        uint leadNature = Call("GetMonData2", mon, Named("MON_DATA_PERSONALITY")) % Named("NUM_NATURES");
        uint wild = (uint)first.Ids.Species["SPECIES_ZIGZAGOON"], randomNature = Named("NATURE_RANDOM");
        uint Synchronized(string origin) => Call("GetSynchronizedNature", Named(origin), wild);
        Assert.Equal(randomNature, Synchronized("ROAMER_ORIGIN"));
        config.ConfigureNamed("OW_SYNCHRONIZE_NATURE", "GEN_8");
        Assert.Equal(leadNature, Synchronized("ROAMER_ORIGIN"));
        second.Config.ConfigureNamed("OW_SYNCHRONIZE_NATURE", "GEN_7");
        Assert.Equal(leadNature, Synchronized("GIFTMON_ORIGIN"));
        Assert.Equal(randomNature, Synchronized("ROAMER_ORIGIN"));
        // The sell fraction also changes item data (treasure prices), so it needs content registries (the data-variant run
        // selects it); without them it is refused, and the sale price keeps the source quarter
        Assert.False(config.IsSelectable("I_SELL_VALUE_FRACTION"));
        Assert.Contains("content registries", config.Describe("I_SELL_VALUE_FRACTION").Reason);
        uint potion = Named("ITEM_POTION");
        Assert.Equal(Call("GetItemPrice", potion) / 4, Call("GetItemSellPrice", potion));
        foreach (string option in (string[])["SLOW_MOVEMENT_ON_STAIRS", "B_RESET_FLAGS_VARS_AFTER_WHITEOUT", "ENABLE_RECOVERY_THRESHOLD"])
            Assert.True(config.IsSelectable(option), option);

        // The lottery number (lottery_corner.c) comes from its two variables under the source rule and from the
        // daily seed once OW_USE_DAILY_SEED_FOR_VANILLA_VARIABLES is selected
        first.Vars.Set(context, checked((ushort)first.Ids.Vars["VAR_POKELOT_RND1"]), 0x1234);
        first.Vars.Set(context, checked((ushort)first.Ids.Vars["VAR_POKELOT_RND2"]), 0x0002);
        Assert.Equal(0x00021234u, Call("GetLotteryNumber"));
        config.ConfigureNamed("OW_USE_DAILY_SEED_FOR_VANILLA_VARIABLES", "TRUE");
        uint seeded = Call("GetLotteryNumber");
        Assert.NotEqual(0x00021234u, seeded);
        Assert.Equal(seeded, Call("GetLotteryNumber")); // the same day gives the same number
        // The Union Room check (link.c) runs unless OW_UNION_DISABLE_CHECK is selected
        // The check also follows OW_FLAG_MOVE_UNION_ROOM_CHECK: with that binding claimed it runs only while the bound flag is
        // set, so set it (earlier checks in this run may have claimed the binding)
        ushort unionFlag = first.FeatureBindings.Current(context, "OW_FLAG_MOVE_UNION_ROOM_CHECK");
        if (unionFlag != 0)
            first.Flags.Set(context, unionFlag);
        Assert.Equal(1u, Call("ShouldCheckForUnionRoom")); // OW_UNION_DISABLE_CHECK is FALSE in the source
        config.ConfigureNamed("OW_UNION_DISABLE_CHECK", "TRUE");
        Assert.Equal(0u, Call("ShouldCheckForUnionRoom"));
        foreach (string option in (string[])["B_MULTI_HALF_TEAMS", "P_ASK_MOVE_CONFIRMATION"])
            Assert.True(config.IsSelectable(option), option);
        // BattleScript_DynamaxBegins asks B_SHOW_DYNAMAX_MESSAGE through jumpifgenconfiglowerthan (upstream compared
        // the bytes at addresses B_SHOW_DYNAMAX_MESSAGE and FALSE, so it always skipped the message). Find that instruction in
        // the script (callnative, function, tag, value, jump target) and run it under each selection
        uint Word(uint at) => Memory.Read8(at) | (uint)Memory.Read8(at + 1) << 8 | (uint)Memory.Read8(at + 2) << 16 | (uint)Memory.Read8(at + 3) << 24;
        uint dynamaxScript = first.Symbols.Address("BattleScript_DynamaxBegins"), dynamaxTest = 0;
        uint configTest = first.Symbols.Address("BS_JumpIfGenConfigLowerThan") & ~1u, dynamaxTag = Named("CONFIG_B_SHOW_DYNAMAX_MESSAGE");
        for (uint at = dynamaxScript; at < dynamaxScript + 0x100 && dynamaxTest == 0; at++)
            if (Memory.Read8(at) == Named("B_SCR_OP_CALLNATIVE") && (Word(at + 1) & ~1u) == configTest
                && (Memory.Read8(at + 5) | (uint)Memory.Read8(at + 6) << 8) == dynamaxTag)
                dynamaxTest = at;
        Assert.NotEqual(0u, dynamaxTest);
        Assert.Equal(1u, (uint)Memory.Read8(dynamaxTest + 7)); // the jump is taken below TRUE
        uint skipMessage = Word(dynamaxTest + 8), scriptInstr = first.Symbols.Address("gBattlescriptCurrInstr");
        uint RunDynamaxTest()
        {
            Memory.Write32(scriptInstr, dynamaxTest);
            Call("BS_JumpIfGenConfigLowerThan");
            return Memory.Read32(scriptInstr);
        }
        Assert.Equal(skipMessage, RunDynamaxTest()); // FALSE in the source: the message is skipped
        config.ConfigureNamed("B_SHOW_DYNAMAX_MESSAGE", "TRUE");
        Assert.Equal(dynamaxTest + 12, RunDynamaxTest()); // the next instruction leads to the message

        // Friendship evolutions. Species data hold ADMG_FRIENDSHIP_EVO_THRESHOLD_CONFIGURED and the evolution check
        // asks P_FRIENDSHIP_EVO_THRESHOLD through ADMG_GetFriendshipEvoThreshold: a Pichu with 200 friendship evolves under the
        // source rule (Gen 8+: 160) and not under Gen 7 (220); a number written in a condition is used as it is
        uint thresholdMarker = Named("ADMG_FRIENDSHIP_EVO_THRESHOLD_CONFIGURED");
        Assert.Equal(160u, Call("ADMG_GetFriendshipEvoThreshold", thresholdMarker));
        Assert.Equal(100u, Call("ADMG_GetFriendshipEvoThreshold", 100));
        Call("CreateRandomMon", mon, (uint)first.Ids.Species["SPECIES_PICHU"], 20);
        Set("MON_DATA_FRIENDSHIP", 200);
        uint EvolvesInto() => Call("GetEvolutionTargetSpecies", mon, Named("EVO_MODE_NORMAL"), 0, 0, 0, Named("CHECK_EVO"));
        Assert.Equal((uint)first.Ids.Species["SPECIES_PIKACHU"], EvolvesInto());
        config.ConfigureNamed("P_FRIENDSHIP_EVO_THRESHOLD", "GEN_7");
        Assert.Equal(220u, Call("ADMG_GetFriendshipEvoThreshold", thresholdMarker));
        Assert.Equal(Named("SPECIES_NONE"), EvolvesInto());
        Set("MON_DATA_FRIENDSHIP", 220);
        Assert.Equal((uint)first.Ids.Species["SPECIES_PIKACHU"], EvolvesInto());

        // Reusable TMs. Teaching from the relearner's TM menu (not from a script) uses the TM up under the source
        // value. The option also changes TM rows' importance (measured data), so without content registries it is refused; the
        // data-variant run (GameConfigDataNativeTests) selects it and checks the relearner again
        uint relearnerState = first.Symbols.Address("gMoveRelearnerState"), relearnMode = first.Symbols.Address("gRelearnMode");
        Memory.Write32(relearnerState, Named("MOVE_RELEARNER_TM_MOVES"));
        Memory.Write32(relearnMode, 0); // not RELEARN_MODE_SCRIPT
        Assert.Equal(1u, Call("ShouldConsumeTmItem", Named("MOVE_FOCUS_PUNCH")));
        Assert.False(config.IsSelectable("I_REUSABLE_TMS"));
        Memory.Write32(relearnerState, 0);

        // Battle animation graphics. Every reader asks ADMG_GetBattleAnimation / ADMG_GetBattleAnimBackground, which
        // return the original graphics under the source values (FALSE) and the updated ones once an option is selected; the
        // first word of a sprite sheet or background is its data pointer
        uint LeafSheet() => Memory.Read32(Call("ADMG_GetBattleAnimation", Named("ANIM_TAG_LEAF")));
        uint ElectricImage() => Memory.Read32(Call("ADMG_GetBattleAnimBackground", Named("BG_ELECTRIC_TERRAIN")));
        Assert.Equal(first.Symbols.Address("gBattleAnimSpriteGfx_Leaf"), LeafSheet());
        Assert.Equal(first.Symbols.Address("gBattleAnimBgImage_ElectricTerrain"), ElectricImage());
        config.Configure("B_NEW_LEAF_PARTICLE", 1);
        config.Configure("B_NEW_TERRAIN_BACKGROUNDS", 1);
        Assert.Equal(first.Symbols.Address("gBattleAnimSpriteGfx_NewLeaf"), LeafSheet());
        Assert.Equal(first.Symbols.Address("gBattleAnimBgImage_ElectricTerrainNew"), ElectricImage());
        Assert.Equal(first.Symbols.Address("gBattleAnimSpriteGfx_Bone"), Memory.Read32(Call("ADMG_GetBattleAnimation", Named("ANIM_TAG_BONE"))));
        // Two-frame front sprites (HasTwoFramesAnimation) and the overworld substitute sprite (SpeciesToGraphicsInfo for a form
        // whose overworld sprite is hidden: Mega Venusaur while OW_BATTLE_ONLY_FORMS is FALSE) read their selections
        uint twoFrameSpecies = (uint)first.Ids.Species["SPECIES_PIKACHU"], megaVenusaur = (uint)first.Ids.Species["SPECIES_VENUSAUR_MEGA"];
        Assert.Equal(1u, Call("HasTwoFramesAnimation", twoFrameSpecies));
        config.Configure("P_TWO_FRAME_FRONT_SPRITES", 0);
        Assert.Equal(0u, Call("HasTwoFramesAnimation", twoFrameSpecies));
        config.ConfigureNamed("OW_BATTLE_ONLY_FORMS", "FALSE");
        uint placeholder = first.Symbols.Address("gSpeciesInfo") + (uint)first.Layout.Struct("SpeciesInfo")["overworldData"].Offset;
        Assert.Equal(placeholder, Call("SpeciesToGraphicsInfo", megaVenusaur, 0, 0));
        config.Configure("OW_SUBSTITUTE_PLACEHOLDER", 0);
        Assert.Equal(0u, Call("SpeciesToGraphicsInfo", megaVenusaur, 0, 0));
        // Back to the source values: the battle-only forms check below starts from them
        config.Configure("OW_SUBSTITUTE_PLACEHOLDER", 1);
        config.ConfigureNamed("OW_BATTLE_ONLY_FORMS", "TRUE");
        config.Configure("P_TWO_FRAME_FRONT_SPRITES", 1);
        foreach (string option in (string[])["OW_FOLLOWERS_ENABLED", "P_CRIES_ENABLED"])
            Assert.True(config.IsSelectable(option), option);
        // Overworld Pokémon graphics. A species with an overworld sprite has graphics under the source value (TRUE)
        // and none once OW_POKEMON_OBJECT_EVENTS is FALSE, as a FALSE build; footprints, follower Poké Balls and large overworld
        // sprites are read by code the same way
        Assert.NotEqual(0u, Call("SpeciesToGraphicsInfo", twoFrameSpecies, 0, 0));
        config.Configure("OW_POKEMON_OBJECT_EVENTS", 0);
        Assert.Equal(0u, Call("SpeciesToGraphicsInfo", twoFrameSpecies, 0, 0));
        config.Configure("OW_POKEMON_OBJECT_EVENTS", 1);
        foreach (string option in (string[])["P_FOOTPRINTS", "OW_FOLLOWERS_POKEBALLS", "OW_LARGE_OW_SUPPORT", "OW_PKMN_OBJECTS_SHARE_PALETTES"])
            Assert.True(config.IsSelectable(option), option);
        // Low-HP beeps. The song is built for every count 1..16 and endless; ADMG_GetLowHealthBeepSong returns
        // the one the selection plays (ADMG_PlayLowHealthBeep starts it on the low-HP sound's music player): none for 0, the
        // endless one for NUM_BEEPS_GEN_3 (-1), and 16 beeps for any larger count
        foreach (string variant in Enumerable.Range(1, 16).Select(n => $"admg_low_health_loops_{n}").Append("admg_low_health_loops_infinite"))
            Assert.NotEqual(0u, first.Symbols.Address(variant));
        Assert.Equal(0xFFFFFFFFu, config.MaximumOf(context, "B_NUM_LOW_HEALTH_BEEPS")); // NUM_BEEPS_GEN_3 (-1) is selectable
        Assert.Equal(first.Symbols.Address("admg_low_health_loops_4"), Call("ADMG_GetLowHealthBeepSong")); // NUM_BEEPS_GEN_LATEST
        config.Configure("B_NUM_LOW_HEALTH_BEEPS", 3);
        Assert.Equal(first.Symbols.Address("admg_low_health_loops_3"), Call("ADMG_GetLowHealthBeepSong"));
        config.Configure("B_NUM_LOW_HEALTH_BEEPS", 0xFFFFFFFF);
        Assert.Equal(first.Symbols.Address("admg_low_health_loops_infinite"), Call("ADMG_GetLowHealthBeepSong"));
        config.Configure("B_NUM_LOW_HEALTH_BEEPS", 40);
        Assert.Equal(first.Symbols.Address("admg_low_health_loops_16"), Call("ADMG_GetLowHealthBeepSong"));
        config.Configure("B_NUM_LOW_HEALTH_BEEPS", 0);
        Assert.Equal(0u, Call("ADMG_GetLowHealthBeepSong"));
        config.Configure("B_NUM_LOW_HEALTH_BEEPS", 4); // back to the source value

        // Battle text pauses. B_WAIT_TIME_* assemble as units marked with B_WAIT_TIME_UNITS (0x8000 | 4, 3, 2, 1);
        // waitmessage, pause and Wally's controller turn them into units times the selected multiplier; a plain number stays frames
        Assert.Equal(16u, config.Default(context, "B_WAIT_TIME_MULTIPLIER"));
        Assert.Equal(255u, config.MaximumOf(context, "B_WAIT_TIME_MULTIPLIER"));
        Assert.Equal((64u, 48u, 32u, 16u, 5u), (Call("ADMG_BattleWaitFrames", 0x8004), Call("ADMG_BattleWaitFrames", 0x8003), Call("ADMG_BattleWaitFrames", 0x8002), Call("ADMG_BattleWaitFrames", 0x8001), Call("ADMG_BattleWaitFrames", 5)));
        config.Configure("B_WAIT_TIME_MULTIPLIER", 4);
        Assert.Equal((16u, 4u, 5u), (Call("ADMG_BattleWaitFrames", 0x8004), Call("ADMG_BattleWaitFrames", 0x8001), Call("ADMG_BattleWaitFrames", 5)));
        config.Configure("B_WAIT_TIME_MULTIPLIER", 255);
        Assert.Equal(1020u, Call("ADMG_BattleWaitFrames", 0x8004)); // longer than a u8: wallyWaitFrames is u16 now
        config.Configure("B_WAIT_TIME_MULTIPLIER", 16); // back to the source value

        // The times of day (rtc.c keeps every generation's hours): Gen 9 days begin at 10, Gen 3 days at 12
        // with no morning (a morning reads as day), Gen 7 days end at 17, Gen 2 has no evening
        uint Hour(string which) => Call("ADMG_GetTimeOfDayHour", Named("ADMG_" + which));
        uint morning = Named("TIME_MORNING"), day = Named("TIME_DAY");
        Assert.Equal(Named("GEN_LATEST"), config.Default(context, "OW_TIMES_OF_DAY"));
        Assert.Equal(10u, Hour("DAY_HOUR_BEGIN"));
        Assert.Equal(morning, Call("GenConfigTimeOfDay", morning));
        config.ConfigureNamed("OW_TIMES_OF_DAY", "GEN_3");
        Assert.Equal(12u, Hour("DAY_HOUR_BEGIN"));
        Assert.Equal(0u, Hour("MORNING_HOUR_END"));
        Assert.Equal(day, Call("GenConfigTimeOfDay", morning));
        config.ConfigureNamed("OW_TIMES_OF_DAY", "GEN_7");
        Assert.Equal(17u, Hour("DAY_HOUR_END"));
        config.ConfigureNamed("OW_TIMES_OF_DAY", "GEN_2");
        Assert.Equal(0u, Hour("EVENING_HOUR_BEGIN"));
        Assert.Equal(18u, Hour("NIGHT_HOUR_BEGIN"));
        config.ConfigureNamed("OW_TIMES_OF_DAY", "GEN_LATEST");
        Assert.Equal(10u, Hour("DAY_HOUR_BEGIN"));
        // The PC menu order: options are 0 withdraw, 1 deposit, 2 move Pokemon, 3 move items, 4 exit
        uint[] Menu() => [.. Enumerable.Range(0, 5).Select(position => Call("ADMG_GetPcMenuOptionAt", (uint)position))];
        Assert.Equal([2u, 1, 0, 3, 4], Menu()); // GEN_LATEST: Move Pokemon first
        config.ConfigureNamed("OW_PC_MOVE_ORDER", "GEN_3");
        Assert.Equal([0u, 1, 2, 3, 4], Menu());
        config.ConfigureNamed("OW_PC_MOVE_ORDER", "GEN_5");
        Assert.Equal([1u, 0, 2, 3, 4], Menu());
        Assert.Equal(5u, Call("ADMG_GetPcMenuOptionAt", 5)); // not a menu position: passed through
        config.ConfigureNamed("OW_PC_MOVE_ORDER", "GEN_LATEST");
        // Walda's wallpaper icons: the Japan release's Cross, Bolt and Plusle (ids 7, 16, 26) unless the option is FALSE,
        // which gives the US release's blank ones; the other 27 icons do not change
        uint[] Icons() => [.. Enumerable.Range(0, 30).Select(id => Call("ADMG_GetWaldaWallpaperIconGfx", (uint)id))];
        uint[] us = [first.Symbols.Address("gWallpaperIcon_Cross"), first.Symbols.Address("gWallpaperIcon_Bolt"), first.Symbols.Address("gWallpaperIcon_Plusle")];
        var japan = Icons();
        Assert.Empty(japan.Intersect(us));
        config.ConfigureNamed("OW_PC_JAPAN_WALDA_ICONS", "FALSE");
        var blank = Icons();
        Assert.Equal(us, (uint[])[blank[7], blank[16], blank[26]]);
        Assert.Equal(27, japan.Zip(blank).Count(pair => pair.First == pair.Second));
        config.ConfigureNamed("OW_PC_JAPAN_WALDA_ICONS", "TRUE");
        Assert.Equal(japan, Icons());
        // Battle-only forms' overworld sprites (always built, species entries marked overworldBattleOnly): with
        // OW_BATTLE_ONLY_FORMS TRUE (the source) Mega Venusaur has its own overworld graphics; FALSE gives what a FALSE build
        // compiles, no overworld data (the placeholder, SPECIES_NONE's entry, or none). Venusaur itself never changes.
        uint venusaur = (uint)first.Ids.Species["SPECIES_VENUSAUR"], mega = (uint)first.Ids.Species["SPECIES_VENUSAUR_MEGA"];
        uint speciesSize = (uint)first.Layout.Struct("SpeciesInfo").Size;
        uint Graphics(uint species) => Call("SpeciesToGraphicsInfo", species, 0, 0);
        Assert.Equal(1u, config.Default(context, "OW_BATTLE_ONLY_FORMS"));
        uint megaGraphics = Graphics(mega), baseGraphics = Graphics(venusaur);
        Assert.NotEqual(0u, megaGraphics);
        Assert.Equal(baseGraphics + (mega - venusaur) * speciesSize, megaGraphics); // its own entry's overworld data
        Assert.Equal(0u, Call("ADMG_IsSpeciesOverworldDataHidden", mega));
        config.ConfigureNamed("OW_BATTLE_ONLY_FORMS", "FALSE");
        Assert.Equal(1u, Call("ADMG_IsSpeciesOverworldDataHidden", mega));
        Assert.Equal(0u, Call("ADMG_IsSpeciesOverworldDataHidden", venusaur));
        uint hidden = Graphics(mega);
        Assert.True(hidden == 0 || hidden == megaGraphics - mega * speciesSize, $"Mega Venusaur graphics {hidden:X8} while hidden");
        Assert.Equal(baseGraphics, Graphics(venusaur));
        config.ConfigureNamed("OW_BATTLE_ONLY_FORMS", "TRUE");
        Assert.Equal(megaGraphics, Graphics(mega));

        // Female sprites, palettes and icons (always built; the readers test the options). Hippopotas has a female palette and
        // one of P_CUSTOM_GENDER_DIFF_ICONS' female icons, Unfezant a standard female icon. With both options TRUE (the source)
        // all are used; custom icons off drops only the custom one; gender differences off drops every female graphic, as a
        // FALSE build compiles none of them
        uint hippopotas = (uint)first.Ids.Species["SPECIES_HIPPOPOTAS"], unfezant = (uint)first.Ids.Species["SPECIES_UNFEZANT"];
        uint FemaleIcon(uint species) => Call("ADMG_GetFemaleIconSprite", species);
        uint Palette(uint species, uint female) => Call("GetMonSpritePalFromSpecies", species, 0, female);
        Assert.Equal(1u, config.Default(context, "P_GENDER_DIFFERENCES"));
        Assert.Equal(1u, config.Default(context, "P_CUSTOM_GENDER_DIFF_ICONS"));
        Assert.Equal(1u, Call("SpeciesHasGenderDifferences", hippopotas));
        Assert.NotEqual(Palette(hippopotas, 0), Palette(hippopotas, 1));
        Assert.NotEqual(0u, FemaleIcon(hippopotas));
        Assert.NotEqual(0u, FemaleIcon(unfezant));
        config.ConfigureNamed("P_CUSTOM_GENDER_DIFF_ICONS", "FALSE");
        Assert.Equal(0u, FemaleIcon(hippopotas));
        Assert.NotEqual(0u, FemaleIcon(unfezant));
        config.ConfigureNamed("P_GENDER_DIFFERENCES", "FALSE");
        Assert.Equal(0u, FemaleIcon(unfezant));
        Assert.Equal(0u, Call("SpeciesHasGenderDifferences", hippopotas));
        Assert.Equal(Palette(hippopotas, 0), Palette(hippopotas, 1));
        config.ConfigureNamed("P_GENDER_DIFFERENCES", "TRUE");
        config.ConfigureNamed("P_CUSTOM_GENDER_DIFF_ICONS", "TRUE");
        Assert.NotEqual(0u, FemaleIcon(hippopotas));

        // Battle Pyramid wild Pokemon: from the round's fixed list (the opponent's species is the list index plus one) unless
        // BATTLE_PYRAMID_RANDOM_ENCOUNTERS is selected. Random mode keeps a forced species that meets the round's requirements
        // (the overworld encounter passes one) and otherwise draws until one does; the fixed list ignores a forced species.
        // Pikachu meets round 1's (Static, base stats 320, learns Body Slam), so its draw loop runs once. The random generator
        // allocates its move and ability lists, so this fixture gives the game a heap (the game sets one up at boot; without it
        // AllocZeroed ends in the crash screen's endless loop).
        uint pyramidHeap = NativeMemory.Allocate(0x40000, "config-pyramid-heap");
        Call("InitHeap", pyramidHeap, 0x40000);
        uint enemy = first.Symbols.Address("gParties") + Named("B_TRAINER_OPPONENT_A") * Named("PARTY_SIZE") * (uint)first.Layout.Struct("Pokemon").Size;
        uint pikachu = (uint)first.Ids.Species["SPECIES_PIKACHU"];
        uint Pyramid(uint index, uint forced)
        {
            Call("CreateRandomMon", enemy, index + 1, 50);
            Call("GenerateBattlePyramidWildMon", forced); // 0: SPECIES_NONE, no species forced
            return Call("GetMonData2", enemy, Named("MON_DATA_SPECIES"));
        }
        Assert.Equal(0u, config.Default(context, "BATTLE_PYRAMID_RANDOM_ENCOUNTERS"));
        uint fixedFirst = Pyramid(0, 0), fixedSecond = Pyramid(1, 0);
        Assert.NotEqual(fixedFirst, fixedSecond);
        Assert.Equal(fixedFirst, Pyramid(0, 0)); // the fixed list gives the same species every time
        Assert.Equal(fixedFirst, Pyramid(0, pikachu));
        Assert.NotEqual(pikachu, fixedFirst);
        config.ConfigureNamed("BATTLE_PYRAMID_RANDOM_ENCOUNTERS", "TRUE");
        Assert.Equal(pikachu, Pyramid(0, pikachu));
        // the unforced draw's species source varies from call to call
        Assert.True(Enumerable.Range(0, 8).Select(_ => Call("ADMG_RandomSpecies", 1, 1000)).Distinct().Count() > 1);
        config.ConfigureNamed("BATTLE_PYRAMID_RANDOM_ENCOUNTERS", "FALSE");
        Assert.Equal(fixedFirst, Pyramid(0, pikachu));
        Call("ZeroMonData", enemy);

        // The options the teachable-move generator reads. It builds every variant of each learnset and
        // GetSpeciesTeachableLearnset returns the selected one (enum Move entries are 32-bit).
        foreach (string option in (string[])["HGSS_SORT_TMS_BY_NUM", "P_TM_LITERACY"])
            Assert.True(config.IsSelectable(option), option);
        Assert.Equal(0u, config.Default(context, "HGSS_SORT_TMS_BY_NUM"));
        Assert.Equal(Named("GEN_LATEST"), config.Default(context, "P_TM_LITERACY"));
        uint unavailable = Named("MOVE_UNAVAILABLE");
        List<uint> Teachables(string species)
        {
            uint at = Call("GetSpeciesTeachableLearnset", (uint)first.Ids.Species[species]);
            var moves = new List<uint>();
            for (uint move; (move = Memory.Read32(at)) != unavailable; at += 4)
                moves.Add(move);
            return moves;
        }
        uint Learns(string species, string move) => Call("CanLearnTeachableMove", (uint)first.Ids.Species[species], (uint)first.Ids.Moves[move]);
        var alphabetical = Teachables("SPECIES_ZIGZAGOON");
        config.ConfigureNamed("HGSS_SORT_TMS_BY_NUM", "TRUE");
        var byNumber = Teachables("SPECIES_ZIGZAGOON");
        Assert.NotEqual(alphabetical, byNumber);
        Assert.Equal(alphabetical.Order(), byNumber.Order());
        // The TM part now follows gTMHMItemMoveIds (TM and HM numbers; entry 0 is the failsafe, entries are item, move)
        var machines = new List<uint>();
        for (uint entry = first.Symbols.Address("gTMHMItemMoveIds") + 8; Memory.Read32(entry) != 0; entry += 8)
            machines.Add(Memory.Read32(entry + 4));
        var machineMoves = machines.Where(byNumber.Contains).Distinct().ToList();
        Assert.Equal(machineMoves, byNumber.Take(machineMoves.Count));
        // Before Generation 7 TM-illiterate families lose the universal moves (here as upstream's generator builds them)
        Assert.NotEqual(0u, Learns("SPECIES_UNOWN", "MOVE_HIDDEN_POWER"));
        Assert.NotEqual(0u, Learns("SPECIES_PYUKUMUKU", "MOVE_SUBSTITUTE"));
        config.ConfigureNamed("P_TM_LITERACY", "GEN_6");
        Assert.Equal(Named("GEN_6"), config.Current(context, "P_TM_LITERACY"));
        Assert.Equal(0u, Learns("SPECIES_UNOWN", "MOVE_HIDDEN_POWER"));
        Assert.Equal(0u, Learns("SPECIES_PYUKUMUKU", "MOVE_SUBSTITUTE"));
        Assert.NotEqual(0u, Learns("SPECIES_ZIGZAGOON", "MOVE_HIDDEN_POWER")); // not TM-illiterate
        Assert.Equal(byNumber, Teachables("SPECIES_ZIGZAGOON"));
        config.ConfigureNamed("HGSS_SORT_TMS_BY_NUM", "FALSE");
        config.ConfigureNamed("P_TM_LITERACY", "GEN_LATEST");
        Assert.Equal(alphabetical, Teachables("SPECIES_ZIGZAGOON"));
        Assert.NotEqual(0u, Learns("SPECIES_UNOWN", "MOVE_HIDDEN_POWER"));
        Call("ZeroMonData", mon);
    }
}
