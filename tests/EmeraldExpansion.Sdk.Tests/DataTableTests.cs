using EmeraldExpansion.Sdk.Data;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The read-only tables over a synthetic cartridge: entries are written as build 46's compiler lays them out (offsets and bit
/// positions from its descriptor, written here as numbers), then read back through the SDK at the addresses the game surface gives.
/// </summary>
public sealed class DataTableTests : IDisposable
{
    // A cartridge region no other test uses
    private const uint Rom = 0x09000000;
    private const int RomBytes = 0x200000;

    // Build 46's sizes: 1574 species of 292 bytes, 935 moves of 76, 874 items of 48, 321 abilities of 28, 21 types of 44,
    // 3 x 855 trainers of 68
    private const uint SpeciesInfo = Rom;                // to 0x70358
    private const uint Learnset = Rom + 0x78000;
    private const uint NoneLearnset = Rom + 0x78100;
    private const uint Evolutions = Rom + 0x78200;
    private const uint Conditions = Rom + 0x78300;
    private const uint Zeros = Rom + 0x80000;
    private const uint MovesInfo = Rom + 0x100000;       // to 0x111594
    private const uint MoveNames = Rom + 0x118000;
    private const uint ItemsInfo = Rom + 0x120000;       // to 0x12A3E0
    private const uint ItemNames = Rom + 0x12C000;
    private const uint AbilitiesInfo = Rom + 0x130000;   // to 0x13231C
    private const uint TypesInfo = Rom + 0x133000;
    private const uint NaturesInfo = Rom + 0x134000;
    private const uint NatureNames = Rom + 0x134800;
    private const uint TypeChart = Rom + 0x135000;
    private const uint Trainers = Rom + 0x140000;        // to 0x16A954
    private const uint TrainerParty = Rom + 0x170000;
    private const uint TrainerEvs = Rom + 0x170100;
    private const uint TrainerNickname = Rom + 0x170200;
    private const uint BattleMoveEffects = Rom + 0x180000;
    private const uint WildHeaders = Rom + 0x190000;
    private const uint LandInfo = Rom + 0x191000;
    private const uint LandMons = Rom + 0x191100;
    private const uint NightInfo = Rom + 0x191200;
    private const uint NightMons = Rom + 0x191300;
    private const uint FishingInfo = Rom + 0x191400;
    private const uint FishingMons = Rom + 0x191500;

    private static readonly Dictionary<string, uint> Symbols = new()
    {
        ["gMain"] = 0x03004000,
        ["gSpeciesInfo"] = SpeciesInfo,
        ["gMovesInfo"] = MovesInfo,
        ["gItemsInfo"] = ItemsInfo,
        ["gAbilitiesInfo"] = AbilitiesInfo,
        ["gTypesInfo"] = TypesInfo,
        ["gNaturesInfo"] = NaturesInfo,
        ["gTypeEffectivenessTable"] = TypeChart,
        ["gTrainers"] = Trainers,
        ["gBattleMoveEffects"] = BattleMoveEffects,
        ["gWildMonHeaders"] = WildHeaders,
    };

    private readonly ExpansionGame _game;

    public DataTableTests()
    {
        ExpansionSdk.RegisterTarget(Target.RomSha1);
        Guest.Clear(Rom, RomBytes);
        _game = PlacedSurface.Game(Symbols);
    }

    public void Dispose()
    {
        Guest.Clear(Rom, RomBytes);
        ExpansionSdk.ResetForTests();
    }

    private static int Offset(string structName, string field) => FakeGame.Layout.Struct(structName)[field].Offset;

    [Fact]
    public void AnExistingTableViewFollowsTheCurrentSymbolAddress()
    {
        var symbols = new Dictionary<string, uint>(Symbols);
        var game = PlacedSurface.Game(symbols);
        var table = game.Species;
        int count = table.Count;
        Guest.U8(SpeciesInfo, 10);
        Assert.Equal(10, table[0].BaseHP);
        uint moved = Rom + 0x1F0000;
        Guest.U8(moved, 73);
        symbols["gSpeciesInfo"] = moved;
        Assert.Equal(moved, table.Address);
        Assert.Equal(73, table[0].BaseHP);
        Assert.Equal(count, table.Count); // The ordinary view still has the declared base count.
    }

    [Fact]
    public void SpeciesReadStatsNamesAndBitFieldsInPlace()
    {
        uint bulbasaur = SpeciesInfo + 292;
        Guest.Bytes(bulbasaur, [45, 49, 49, 45, 65, 65]);   // base stats
        Guest.U32(bulbasaur + 8, 13);                       // types: enum Type[2], 4 bytes each
        Guest.U32(bulbasaur + 12, 4);
        Guest.U8(bulbasaur + 16, 45);                       // catchRate
        Guest.U16(bulbasaur + 24, 64);                      // expYield
        Guest.U8(bulbasaur + 27, 0x01);                     // evYield_SpAttack 1 (bits 0-1 of byte 27)
        Guest.U8(bulbasaur + 36, 31);                       // genderRatio
        Guest.U8(bulbasaur + 38, 50);                       // friendship
        Guest.U8(bulbasaur + 39, 3);                        // growthRate
        Guest.U32(bulbasaur + 44, 65);                      // abilities[0], enum Ability
        Guest.U32(bulbasaur + 52, 34);                      // abilities[2]
        Guest.Text(bulbasaur + 70, "Bulbasaur", 13);        // speciesName, bytes 70-82
        Guest.U16(bulbasaur + 84, 0x1234);                  // cryId: bits 0-15 of the halfword at 84
        Guest.U8(bulbasaur + 86, 0xAB);                     // the next byte is not cryId
        Guest.U32(bulbasaur + 88, 1);                       // natDexNum, enum NationalDexOrder
        Guest.U16(bulbasaur + 92, 7);                       // height
        Guest.U16(bulbasaur + 94, 69);                      // weight

        var species = _game.Species["SPECIES_BULBASAUR"];
        Assert.Equal(1, species.Id);
        Assert.Equal(bulbasaur, species.Address);
        Assert.Equal("SPECIES_BULBASAUR", species.ConstantName);
        Assert.Equal("Bulbasaur", species.Name);
        Assert.Equal((45, 49, 49, 45, 65, 65), (species.BaseHP, species.BaseAttack, species.BaseDefense, species.BaseSpeed, species.BaseSpAttack, species.BaseSpDefense));
        Assert.Equal((13, 4), (species.Type1, species.Type2));
        Assert.Equal([65, 0, 34], species.Abilities);
        Assert.Equal((45, 64, 31, 50, 3), (species.CatchRate, species.ExpYield, species.GenderRatio, species.Friendship, species.GrowthRate));
        Assert.Equal(0x1234, species.CryId);
        Assert.Equal(1, species.NatDexNum);
        Assert.Equal((7, 69), (species.Height, species.Weight));
        Assert.Equal(1, species.View.EvYieldSpAttack);
        Assert.Equal(0, species.View.EvYieldSpDefense);
        Assert.True(species.IsEnabled);

        // A species the build leaves out is all zero; SPECIES_EGG has no base HP and still counts
        Assert.False(_game.Species[4].IsEnabled);
        Assert.True(_game.Species["SPECIES_EGG"].IsEnabled);
        Assert.Equal("SPECIES_BULBASAUR at 0x" + bulbasaur.ToString("X8"), species.ToString());
    }

    [Fact]
    public void LearnsetsAndEvolutionsEndAtTheirMarkers()
    {
        int learnsetField = Offset("SpeciesInfo", "levelUpLearnset");
        int evolutionsField = Offset("SpeciesInfo", "evolutions");
        Guest.U32(SpeciesInfo + (uint)learnsetField, NoneLearnset);
        Guest.U32(SpeciesInfo + 292 + (uint)learnsetField, Learnset);
        Guest.U32(SpeciesInfo + 292 + (uint)evolutionsField, Evolutions);
        Guest.U8(SpeciesInfo + 2 * 292, 60);
        Guest.U32(SpeciesInfo + 3 * 292 + (uint)evolutionsField, Zeros);

        // struct LevelUpMove { enum Move move (32 bits); u16 level; }, ended by LEVEL_UP_MOVE_END (0xFFFFFFFF)
        Guest.U32(Learnset, 33);
        Guest.U16(Learnset + 4, 1);
        Guest.U32(Learnset + 8, 45);
        Guest.U16(Learnset + 12, 3);
        Guest.U32(Learnset + 16, 0xFFFFFFFF);
        Guest.U32(NoneLearnset, 1);
        Guest.U16(NoneLearnset + 4, 1);
        Guest.U32(NoneLearnset + 8, 0xFFFFFFFF);

        // struct Evolution { u16 method; u32 param; enum Species targetSpecies; const struct EvolutionParam *params; }, 16 bytes,
        // ended by EVOLUTIONS_END; struct EvolutionParam { u16 condition; u32 arg1, arg2, arg3; }, ended by CONDITIONS_END
        Guest.U16(Evolutions, 4);
        Guest.U32(Evolutions + 4, 16);
        Guest.U32(Evolutions + 8, 2);
        Guest.U32(Evolutions + 12, Conditions);
        Guest.U16(Evolutions + 16, 5);
        Guest.U32(Evolutions + 20, 32);
        Guest.U32(Evolutions + 24, 3);
        Guest.U16(Evolutions + 32, 0xFFFF);
        Guest.U16(Conditions, 5);
        Guest.U32(Conditions + 4, 1);
        Guest.U32(Conditions + 8, 2);
        Guest.U32(Conditions + 12, 3);
        Guest.U16(Conditions + 16, (ushort)FakeGame.Layout.Constant("CONDITIONS_END"));

        var bulbasaur = _game.Species[1];
        Assert.Equal([new LearnsetMove(33, 1), new LearnsetMove(45, 3)], bulbasaur.LevelUpLearnset);
        var evolutions = bulbasaur.Evolutions;
        Assert.Equal(2, evolutions.Count);
        Assert.Equal((4, 16, 2), (evolutions[0].Method, evolutions[0].Param, evolutions[0].TargetSpecies));
        Assert.Equal([new EvolutionCondition(5, 1, 2, 3)], evolutions[0].Conditions);
        Assert.Equal((5, 32, 3), (evolutions[1].Method, evolutions[1].Param, evolutions[1].TargetSpecies));
        Assert.Empty(evolutions[1].Conditions);

        // Without a learnset of its own a species gets SPECIES_NONE's, as GetSpeciesLevelUpLearnset does
        Assert.Equal([new LearnsetMove(1, 1)], _game.Species[2].LevelUpLearnset);
        Assert.Empty(_game.Species[2].Evolutions);

        // A list with no end marker where the layout says one ends is refused rather than read on
        var e = Assert.Throws<InvalidDataException>(() => _game.Species[3].Evolutions);
        Assert.Contains("SpeciesInfo.evolutions", e.Message);
    }

    [Fact]
    public void TablesAreBoundedByTheLayoutsCounts()
    {
        var layout = FakeGame.Layout;
        Assert.Equal(layout.Constant("NUM_SPECIES") + 1, _game.Species.Count);
        Assert.Equal(layout.Constant("MOVES_COUNT_ALL"), _game.Moves.Count);
        Assert.Equal(layout.Constant("ITEMS_COUNT"), _game.Items.Count);
        Assert.Equal(layout.Constant("ABILITIES_COUNT"), _game.Abilities.Count);
        Assert.Equal(layout.Constant("NUMBER_OF_MON_TYPES"), _game.Types.Count);
        Assert.Equal(layout.Constant("NUM_NATURES"), _game.Natures.Count);
        Assert.Equal(layout.Constant("NUM_BATTLE_MOVE_EFFECTS"), _game.BattleMoveEffects.Count);
        Assert.Equal(292, _game.Species.Stride);
        Assert.Equal("gSpeciesInfo", _game.Species.Symbol);
        Assert.Equal(SpeciesInfo + 1573u * 292, _game.Species.AddressOf(1573));

        Assert.Throws<ArgumentOutOfRangeException>(() => _game.Species[_game.Species.Count]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _game.Species[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _game.Moves[935]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _game.Natures.AddressOf(25));
        Assert.False(_game.Items.Contains(874));
        Assert.True(_game.Items.Contains(873));
        Assert.Throws<KeyNotFoundException>(() => _game.Species["SPECIES_MISSINGNO"]);
        Assert.Throws<NotSupportedException>(() => _game.BattleMoveEffects["EFFECT_HIT"]);
        Assert.Equal(_game.Species.Count, _game.Species.Count());
    }

    [Fact]
    public void MovesItemsAbilitiesTypesAndNaturesReadTheirPackedMembers()
    {
        uint tackle = MovesInfo + 33 * 76;
        Guest.U32(tackle, MoveNames);
        Guest.Text(MoveNames, "Tackle", 7);
        Guest.U32(tackle + 8, 7);                              // effect, enum BattleMoveEffects
        Guest.U32(tackle + 12, 1);                             // type, enum Type
        Guest.U16(tackle + 16, 1 | 40 << 2);                   // category 2 bits, power 9 bits
        Guest.U16(tackle + 18, 100 | 8 << 7);                  // accuracy 7 bits, target 9 bits
        Guest.U8(tackle + 20, 35);                             // pp
        Guest.U8(tackle + 28, 0x2F);                           // priority -1 (signed 4 bits), strikeCount 2
        Guest.U8(tackle + 29, 0x44);                           // criticalHitStage 1 (bits 2-3), numAdditionalEffects 2 (bits 5-7)
        Guest.U8(tackle + 30, 0x01);                           // makesContact

        var move = _game.Moves["MOVE_TACKLE"];
        Assert.Equal("Tackle", move.Name);
        Assert.Equal("MOVE_TACKLE", move.ConstantName);
        Assert.Equal((7, 1, 1, 40, 100, 8, 35), (move.Effect, move.Type, move.Category, move.Power, move.Accuracy, move.Target, move.Pp));
        Assert.Equal((-1, 2, 1, 2), (move.Priority, move.StrikeCount, move.CriticalHitStage, move.AdditionalEffectCount));
        Assert.True(move.MakesContact);
        Assert.False(move.View.IgnoresProtect);
        Assert.Null(_game.Moves[1].Name);

        uint potion = ItemsInfo + 28 * 48;
        Guest.U32(potion, 200);
        Guest.U32(potion + 20, ItemNames);
        Guest.Text(ItemNames, "Potion", 7);
        Guest.U8(potion + 29, 20);                             // holdEffectParam
        Guest.U8(potion + 30, 1 | 1 << 2 | 4 << 3);            // importance 1, notConsumed, pocket 4 (5 bits)
        Guest.U8(potion + 32, 1);
        Guest.U8(potion + 33, 2);
        Guest.U8(potion + 34, 30);
        var item = _game.Items["ITEM_POTION"];
        Assert.Equal(("Potion", 200u, 20, 1, true, 4), (item.Name, item.Price, item.HoldEffectParam, item.Importance, item.NotConsumed, item.Pocket));
        Assert.Equal((1, 2, 30), (item.Type, item.BattleUsage, item.FlingPower));

        uint overgrow = AbilitiesInfo + 65 * 28;
        Guest.Text(overgrow, "Overgrow", 17);
        Guest.U8(overgrow + 24, 0xFE);                         // aiRating, s8
        Guest.U8(overgrow + 25, 0x21);                         // cantBeCopied, breakable
        var ability = _game.Abilities["ABILITY_OVERGROW"];
        Assert.Equal(("Overgrow", -2, true, false, true), (ability.Name, ability.AiRating, ability.CantBeCopied, ability.CantBeSwapped, ability.Breakable));

        uint fire = TypesInfo + 11 * 44;
        Guest.Text(fire, "Fire", 9);
        Guest.U32(fire + 28, 0x352);                           // zMove, enum Move
        Guest.U8(fire + 38, 0x11);                             // damageCategory 1, isHiddenPowerType (bit 4)
        var type = _game.Types["TYPE_FIRE"];
        Assert.Equal(("Fire", 0x352, 1, true, false), (type.Name, type.ZMove, type.DamageCategory, type.IsHiddenPowerType, type.IsSpecialCaseType));

        uint adamant = NaturesInfo + 3 * 20;
        Guest.U32(adamant, NatureNames);
        Guest.Text(NatureNames, "Adamant", 8);
        Guest.Bytes(adamant + 4, [1, 4]);                      // statUp, statDown: packed 1-byte enum Stat
        Guest.Bytes(NaturesInfo + 4, [1, 1]);
        var nature = _game.Natures["NATURE_ADAMANT"];
        Assert.Equal(("Adamant", 1, 4, false), (nature.Name, nature.StatUp, nature.StatDown, nature.IsNeutral));
        Assert.True(_game.Natures[0].IsNeutral);
    }

    [Fact]
    public void BattleMoveEffectsAreSixBytesApart()
    {
        Guest.U32(BattleMoveEffects + 6, 0x08ABCDEF);           // [1].battleScript, not 4-byte aligned
        Guest.U8(BattleMoveEffects + 10, 5 | 9 << 3);          // battleTvScore 5, battleFactoryStyle 9
        Guest.U8(BattleMoveEffects + 11, 0x03);                // twoTurnEffect, semiInvulnerableEffect
        Guest.U32(BattleMoveEffects + 12, 0x08001234);         // [2]
        Guest.U8(BattleMoveEffects + 16, 0x80);                // encourageEncore
        Guest.U8(BattleMoveEffects + 17, 0x04);                // usesProtectCounter

        Assert.Equal(6, _game.BattleMoveEffects.Stride);
        var first = _game.BattleMoveEffects[1];
        Assert.Equal(BattleMoveEffects + 6, first.Address);
        Assert.Equal((0x08ABCDEFu, 5, 9), (first.BattleScript, first.BattleTvScore, first.BattleFactoryStyle));
        Assert.Equal((false, true, true, false), (first.EncourageEncore, first.IsTwoTurnEffect, first.IsSemiInvulnerableEffect, first.UsesProtectCounter));
        var second = _game.BattleMoveEffects[2];
        Assert.Equal(BattleMoveEffects + 12, second.Address);
        Assert.Equal((0x08001234u, 0, 0), (second.BattleScript, second.BattleTvScore, second.BattleFactoryStyle));
        Assert.Equal((true, false, false, true), (second.EncourageEncore, second.IsTwoTurnEffect, second.IsSemiInvulnerableEffect, second.UsesProtectCounter));
        Assert.Equal(0u, _game.BattleMoveEffects[0].BattleScript);
    }

    [Fact]
    public void TheTypeChartIsUnsignedFourTwelveFixedPoint()
    {
        void Set(int attacker, int defender, uint value) => Guest.U32(TypeChart + (uint)((attacker * 21 + defender) * 4), value);
        for (int a = 0; a < 21; a++)
        {
            for (int d = 0; d < 21; d++)
            {
                Set(a, d, 0x1000);
            }
        }

        Set(11, 13, 0x2000);
        Set(11, 12, 0x0800);
        Set(1, 8, 0);
        Set(12, 11, 0x2000);
        Set(13, 11, 0x0800);

        Assert.Equal(2.0, _game.TypeEffectiveness(11, 13));
        Assert.Equal(0.5, _game.TypeEffectiveness(11, 12));
        Assert.Equal(0.0, _game.TypeEffectiveness("TYPE_NORMAL", "TYPE_GHOST"));
        Assert.Equal(2.0, _game.TypeEffectiveness("TYPE_WATER", "TYPE_FIRE"));
        Assert.Equal(0.5, _game.TypeEffectiveness("TYPE_GRASS", "TYPE_FIRE"));
        Assert.Equal(1.0, _game.TypeEffectiveness("TYPE_FIRE", "TYPE_FIRE"));
        Assert.Throws<ArgumentOutOfRangeException>(() => _game.TypeEffectiveness(21, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _game.TypeEffectiveness(0, -1));
        Assert.Throws<KeyNotFoundException>(() => _game.TypeEffectiveness("TYPE_SOUND", "TYPE_FIRE"));
    }

    [Fact]
    public void TrainersReadTheNormalRowAndRefuseKantoIds()
    {
        const int trainerSize = 68;
        uint normal = Trainers + 855 * trainerSize;
        uint sawyer = normal + 1 * trainerSize;
        Guest.Text(Trainers + trainerSize + 48, "EASY", 11);  // the DIFFICULTY_EASY row's trainer 1
        Guest.U64(sawyer, 0x1_0000_0007);                      // aiFlags, u64
        Guest.U32(sawyer + 8, TrainerParty);
        Guest.U32(sawyer + 12, 28);                            // items[0], enum Item
        Guest.U32(sawyer + 36, 5);                             // trainerClass, enum TrainerClassID
        Guest.U8(sawyer + 40, 2 | 1 << 6 | 1 << 7);            // encounterMusic 2 (5 bits), gender 1 (bit 6), battleType 1 (bits 7-8)
        Guest.U8(sawyer + 41, 2 << 4);                         // partySize 2 (3 bits at bit 12)
        Guest.U32(sawyer + 44, 7);                             // trainerPic, enum TrainerPicID
        Guest.Text(sawyer + 48, "SAWYER", 11);
        uint pooled = normal + 2 * trainerSize;
        Guest.U32(pooled + 8, TrainerParty);
        Guest.U8(pooled + 41, 2 << 4);
        Guest.U8(pooled + 59, 3);                              // poolSize

        // struct TrainerMon, 64 bytes
        Guest.U32(TrainerParty + 4, TrainerEvs);
        Guest.Bytes(TrainerEvs, [1, 2, 3, 4, 5, 6]);
        Guest.U32(TrainerParty + 8, 31 | 30 << 5 | 29 << 10 | 28 << 15 | 27 << 20 | 26 << 25);  // TRAINER_PARTY_IVS
        Guest.U32(TrainerParty + 12, 33);                      // moves, enum Move[4]
        Guest.U32(TrainerParty + 16, 45);
        Guest.U32(TrainerParty + 28, 74);                      // species
        Guest.U32(TrainerParty + 32, 28);                      // heldItem
        Guest.U8(TrainerParty + 40, 21);                       // lvl
        Guest.U8(TrainerParty + 41, 4);                        // ball, an 8-bit enum bit field
        Guest.U8(TrainerParty + 42, 255);                      // friendship
        Guest.U32(TrainerParty + 44, 3);                       // nature
        Guest.U8(TrainerParty + 48, 2 | 1 << 2);               // gender 2 (2 bits), isShiny
        Guest.U32(TrainerParty + 52, 6);                       // teraType, enum Type
        Guest.U32(TrainerParty + 64, TrainerNickname);
        Guest.Text(TrainerNickname, "Bud", 4);
        Guest.U32(TrainerParty + 64 + 28, 1);
        Guest.U8(TrainerParty + 64 + 40, 5);
        Guest.U32(TrainerParty + 128 + 28, 2);

        var trainers = _game.Trainers;
        Assert.Equal((855, 1, normal), (trainers.Count, trainers.Difficulty, trainers.Address));
        var trainer = trainers["TRAINER_SAWYER_1"];
        Assert.Equal((1, sawyer, "SAWYER", "TRAINER_SAWYER_1"), (trainer.Id, trainer.Address, trainer.Name, trainer.ConstantName));
        Assert.Equal((0x1_0000_0007ul, 5, 1, 1, 7), (trainer.AiFlags, trainer.TrainerClass, trainer.Gender, trainer.BattleType, trainer.TrainerPic));
        Assert.Equal([28, 0, 0, 0], trainer.Items);
        Assert.Equal((2, 0, true), (trainer.PartySize, trainer.PoolSize, trainer.HasParty));

        var party = trainer.Party;
        Assert.Equal(2, party.Count);
        var geodude = party[0];
        Assert.Equal((74, 21, 28, 4, 255), (geodude.Species, geodude.Level, geodude.HeldItem, geodude.Ball, geodude.Friendship));
        Assert.Equal((3, 2, true, 6), (geodude.Nature, geodude.Gender, geodude.IsShiny, geodude.TeraType));
        Assert.Equal([33, 45, 0, 0], geodude.Moves);
        Assert.Equal([31, 30, 29, 28, 27, 26], Enumerable.Range(0, 6).Select(geodude.Iv));
        Assert.Equal([1, 2, 3, 4, 5, 6], geodude.Evs);
        Assert.Null(geodude.Nickname);
        Assert.Equal("SPECIES_GEODUDE Lv21", geodude.ToString());
        Assert.Equal(("Bud", 1, 5, false), (party[1].Nickname, party[1].Species, party[1].Level, party[1].IsShiny));
        Assert.Null(party[1].Evs);

        // A trainer that picks its team from a pool lists the whole pool
        Assert.Equal([74, 1, 2], trainers[2].Party.Select(mon => mon.Species));
        Assert.Empty(trainers[3].Party);

        var kanto = Assert.Throws<NotSupportedException>(() => trainers[0x400]);
        Assert.Contains("gADMG_KantoTrainers", kanto.Message);
        Assert.Throws<NotSupportedException>(() => trainers[0x6FF]);
        Assert.Throws<ArgumentOutOfRangeException>(() => trainers[855]);
        Assert.Throws<ArgumentOutOfRangeException>(() => trainers[0x700]);
        Assert.Throws<ArgumentOutOfRangeException>(() => trainers[-1]);
        Assert.False(trainers.Contains(0x400));
        Assert.Equal(855, trainers.Count());
    }

    [Fact]
    public void WildEncountersEndAtTheMarkerRow()
    {
        const int headerSize = 84;
        Guest.U32(WildHeaders, 16);                            // mapId MAP_ROUTE101 (32 bits in build 46)
        Guest.U32(WildHeaders + 4, LandInfo);                  // encounterTypes[0].landMonsInfo
        Guest.U32(WildHeaders + 4 + 20, NightInfo);            // encounterTypes[1].landMonsInfo
        Guest.U32(WildHeaders + headerSize, 17);               // MAP_ROUTE102
        Guest.U32(WildHeaders + headerSize + 4 + 12, FishingInfo);  // encounterTypes[0].fishingMonsInfo
        Guest.U32(WildHeaders + 2 * headerSize, 0xFFFF);       // MAP_UNDEFINED: the end
        Guest.U8(LandInfo, 20);
        Guest.U32(LandInfo + 4, LandMons);
        for (uint i = 0; i < 12; i++)
        {
            // struct WildPokemon { u8 minLevel, maxLevel; enum Species species; }, 8 bytes
            Guest.Bytes(LandMons + 8 * i, [(byte)(2 + i), (byte)(3 + i)]);
            Guest.U32(LandMons + 8 * i + 4, 261 + i);
        }

        Guest.U8(NightInfo, 10);
        Guest.U32(NightInfo + 4, NightMons);
        Guest.U32(NightMons + 4, 100);
        Guest.U8(FishingInfo, 30);
        Guest.U32(FishingInfo + 4, FishingMons);
        Guest.U32(FishingMons + 9 * 8 + 4, 129);

        var wild = _game.WildEncounters;
        Assert.Equal(2, wild.Count);
        Assert.Equal(2, wild.Count());
        var route101 = wild[0];
        Assert.Equal((new MapId(0, 16), "MAP_ROUTE101", 4), (route101.Map, route101.MapName, route101.TimesOfDay));
        var grass = route101.Default.Land!;
        Assert.Equal((WildArea.Land, LandInfo, 20), (grass.Area, grass.Address, grass.EncounterRate));
        Assert.Equal(12, grass.Slots.Count);
        Assert.Equal(new WildSlot(0, 261, 2, 3), grass.Slots[0]);
        Assert.Equal(new WildSlot(11, 272, 13, 14), grass.Slots[11]);
        Assert.Null(route101.Default.Water);
        Assert.Null(route101.Default.Fishing);
        Assert.Null(route101.Default.RockSmash);
        Assert.Null(route101.Default.Hidden);
        Assert.Equal(100, route101.Encounters(1).Land!.Slots[0].Species);
        Assert.Null(route101.Encounters(3).Land);
        Assert.Throws<ArgumentOutOfRangeException>(() => route101.Encounters(4));

        var route102 = wild.Find(_game.Ids.Maps["MAP_ROUTE102"]);
        Assert.NotNull(route102);
        var fishing = route102.Value.Default.Fishing!;
        Assert.Equal((30, 10, 129), (fishing.EncounterRate, fishing.Slots.Count, fishing.Slots[9].Species));
        Assert.Null(route102.Value.Default.Land);
        Assert.Null(wild.Find(_game.Ids.Maps["MAP_ROUTE103"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => wild[2]);
    }

    [Fact]
    public void AWildHeaderOfAnAddedMapDescribesItWithoutAGroup()
    {
        Guest.U32(WildHeaders, MapId.FirstAdded + 3);          // a map added at run time: no group or number
        Guest.U32(WildHeaders + 84, 0xFFFF);                   // MAP_UNDEFINED: the end
        var header = _game.WildEncounters[0];
        Assert.Equal($"wild Pokémon of added map {MapId.FirstAdded + 3} at 0x{WildHeaders:X8}", header.ToString());
    }

    [Fact]
    public void AWildTableWithoutAnEndRowIsRefused()
    {
        // MAP_GROUPS_COUNT * 256 rows of 84 bytes fit in the 2 MB cleared here
        var symbols = new Dictionary<string, uint>(Symbols) { ["gWildMonHeaders"] = 0x09C00000 };
        Guest.Clear(0x09C00000, 0x200000);
        var game = PlacedSurface.Game(symbols);
        var e = Assert.Throws<InvalidDataException>(() => game.WildEncounters.Count);
        Assert.Contains("no end row (mapId 65535) within 19200 rows", e.Message);
    }
}
