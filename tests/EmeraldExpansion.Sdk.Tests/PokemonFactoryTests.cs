using System.Text.Json.Nodes;
using ADMG101.GameState;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The creation service against stand-in creation functions: what it hands the game's pointer adapters (measured template and
/// trainer-ID records, the stacked fifth argument) and how it reads and gives what they wrote. The stand-ins copy records
/// built with the state-layout codec, so each assertion reads the result through the same decoder as <see cref="World.Party"/>.
/// The real native creation runs in the native tests.
/// </summary>
public sealed class PokemonFactoryTests : IDisposable
{
    private const uint Parties = 0x02030000;
    private const uint PartiesCount = 0x02030A00;
    private const uint StagedMon = 0x02031000;
    private const uint StagedEgg = 0x02031200;
    private const uint Stack = 0x03007E00;

    // Build 46's compiler's measurements, independent of SDK offset logic.
    private const string TemplateLayout = """
        {"align":4,"size":84,"fields":[
          {"kind":"uint","name":"species","offset":0,"size":4,"type":"u32"},{"kind":"uint","name":"heldItem","offset":4,"size":4,"type":"u32"},
          {"kind":"uint","name":"level","offset":8,"size":2,"type":"u16"},{"kind":"uint","name":"ball","offset":10,"size":2,"type":"u16"},
          {"kind":"uint","name":"gender","offset":12,"size":2,"type":"u16"},{"kind":"uint","name":"nature","offset":16,"size":4,"type":"u32"},
          {"kind":"bool","name":"isShiny","offset":20,"size":2,"type":"bool16"},{"kind":"uint","name":"abilityNum","offset":22,"size":2,"type":"u16"},
          {"dims":[6],"element":{"kind":"uint","size":2},"kind":"array","name":"evs","offset":24,"size":12,"type":"u16[6]"},
          {"dims":[6],"element":{"kind":"uint","size":2},"kind":"array","name":"ivs","offset":36,"size":12,"type":"u16[6]"},
          {"dims":[4],"element":{"kind":"uint","size":4},"kind":"array","name":"moves","offset":48,"size":16,"type":"u32[4]"},
          {"kind":"bool","name":"gmaxFactor","offset":64,"size":2,"type":"bool16"},{"kind":"uint","name":"teraType","offset":68,"size":4,"type":"u32"},
          {"kind":"uint","name":"dmaxLevel","offset":72,"size":2,"type":"u16"},{"kind":"bool","name":"isEgg","offset":74,"size":2,"type":"bool16"},
          {"enum":"GeneratedMonOrigin","kind":"enum","name":"origin","offset":76,"size":4,"type":"enum GeneratedMonOrigin"},
          {"bit":640,"bitfield":{"bits":1,"shift":0},"kind":"uint","name":"ignoreTotalEvCheck","offset":80,"size":1,"type":"u8"},
          {"bit":641,"bitfield":{"bits":1,"shift":1},"kind":"uint","name":"doNotUseDefaultShinyness","offset":80,"size":1,"type":"u8"},
          {"bit":642,"bitfield":{"bits":1,"shift":2},"kind":"uint","name":"doNotUseDefaultBall","offset":80,"size":1,"type":"u8"},
          {"bit":643,"bitfield":{"bits":1,"shift":3},"kind":"uint","name":"doNotUseDefaultAbility","offset":80,"size":1,"type":"u8"},
          {"bit":644,"bitfield":{"bits":1,"shift":4},"kind":"uint","name":"doNotUseDefaultTeraType","offset":80,"size":1,"type":"u8"},
          {"bit":645,"bitfield":{"bits":3,"shift":5},"kind":"uint","name":"padding","offset":80,"size":1,"type":"u8"}]}
        """;

    private const string TrainerIdLayout = """
        {"align":4,"size":8,"fields":[{"enum":"OtIdMethod","kind":"enum","name":"method","offset":0,"size":4,"type":"enum OtIdMethod"},
          {"kind":"uint","name":"value","offset":4,"size":4,"type":"u32"}]}
        """;

    // Values unlike the native enumerators show the service selects measured constants, not SDK ordinals.
    private static readonly Dictionary<string, long> Constants = new()
    {
        ["OT_ID_PLAYER_ID"] = 3, ["OT_ID_PRESET"] = 5, ["OT_ID_RANDOM_NO_SHINY"] = 9, ["MIN_LEVEL"] = 1, ["NUM_STATS"] = 6,
        ["MAX_PER_STAT_IVS"] = 31, ["USE_RANDOM_IVS"] = 32, ["MAX_PER_STAT_EVS"] = 252, ["MAX_TOTAL_EVS"] = 510, ["MOVE_DEFAULT"] = 0x3FFF,
        ["NATURE_RANDOM"] = 25, ["MON_GENDER_RANDOM"] = 1, ["MON_MALE"] = 0, ["MON_FEMALE"] = 0xFE, ["MAX_DYNAMAX_LEVEL"] = 10,
        ["UNDEFINED_MON_ORIGIN"] = 20, ["WILDMON_ORIGIN"] = 21, ["STATIC_WILDMON_ORIGIN"] = 22, ["ROAMER_ORIGIN"] = 23, ["GIFTMON_ORIGIN"] = 24,
        ["MON_GIVEN_TO_PARTY"] = 40, ["MON_GIVEN_TO_PC"] = 41, ["MON_CANT_GIVE"] = 42, ["MALE"] = 0, ["FEMALE"] = 1,
    };

    // Build 46's record sizes: struct Pokemon and struct BoxPokemon
    private static int PartyBytes => State["pokemon"];

    private static int BoxBytes => State["boxPokemon"];

    private static string CopyStaged => $"for (uint i = 0; i < {PartyBytes}; i++) Memory.Write8(ctx.R0 + i, Memory.Read8(Seen[27] + i));";

    private static StateLayout State => FakeGame.Layout.StateLayout!;

    private readonly SyntheticGame _native;
    private readonly GamePokemonFactory _factory;
    private readonly ExpansionGame _game;

    public PokemonFactoryTests()
    {
        Guest.Clear(Parties, 0x1400);
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["structs"]!["PokemonTemplate"] = JsonNode.Parse(TemplateLayout);
            root["structs"]!["OriginalTrainerId"] = JsonNode.Parse(TrainerIdLayout);
            foreach (var (name, value) in Constants) root["constants"]![name] = value;
            root["functions"]!["ADMG_CreateMon"] = TestDescriptors.Prototype("(ptr,u32,u32,u32,ptr)->u32");
            root["functions"]!["ADMG_CreateBoxMon"] = TestDescriptors.Prototype("(ptr,u32,u32,u32,ptr)->u32");
            root["functions"]!["ADMG_CreateMonFromTemplate"] = TestDescriptors.Prototype("(ptr,ptr,ptr)->u32");
            root["functions"]!["ADMG_CreateEgg"] = TestDescriptors.Prototype("(ptr,u32,u32)->u32");
            root["functions"]!["ADMG_SetMonTradeOrigin"] = TestDescriptors.Prototype("(ptr,ptr,u32)->u32");
            root["functions"]!["GiveScriptedMonToPlayer"] = TestDescriptors.Prototype("(ptr,u8)->u32");
        }));
        _native = SyntheticGame.Load(new GameLoadContext("recipe38-pokemon-factory-tests"), SyntheticGame.Source(
            [("gParties", Parties), ("gPartiesCount", PartiesCount)],
            [
                // Seen[0..8]: what the template and trainer records held; species 0xFFFF stands for a species the game refuses.
                ("ADMG_CreateMonFromTemplate", 0x081F0200u,
                    "Seen[0] = Memory.Read32(ctx.R1); Seen[1] = Memory.Read16(ctx.R1 + 8); Seen[2] = Memory.Read32(ctx.R1 + 16); Seen[3] = Memory.Read16(ctx.R1 + 36);"
                    + " Seen[4] = Memory.Read32(ctx.R1 + 48); Seen[5] = Memory.Read32(ctx.R1 + 76); Seen[6] = Memory.Read8(ctx.R1 + 80);"
                    + " Seen[7] = Memory.Read32(ctx.R2); Seen[8] = Memory.Read32(ctx.R2 + 4); Seen[9] = Memory.Read16(ctx.R1 + 12); Seen[10] = Memory.Read16(ctx.R1 + 24);"
                    + " if (Seen[0] == 0xFFFF) { ctx.R0 = 0; return; } Seen[27] = 0x02031000; " + CopyStaged + " ctx.R0 = 1;"),
                // Seen[11..15]: register arguments and the fifth (stacked) trainer pointer.
                ("ADMG_CreateMon", 0x081F0220u,
                    "uint t = Memory.Read32(ctx.R13); Seen[11] = ctx.R1; Seen[12] = ctx.R2; Seen[13] = ctx.R3; Seen[14] = Memory.Read32(t); Seen[15] = Memory.Read32(t + 4);"
                    + " Seen[27] = 0x02031000; " + CopyStaged + " ctx.R0 = 1;"),
                ("ADMG_CreateBoxMon", 0x081F0240u,
                    $"for (uint i = 0; i < {BoxBytes}; i++) Memory.Write8(ctx.R0 + i, Memory.Read8(0x02031000u + i)); Seen[16] = ctx.R1; ctx.R0 = 1;"),
                ("ADMG_CreateEgg", 0x081F0260u,
                    "Seen[17] = ctx.R1; Seen[18] = ctx.R2; if (ctx.R1 == 0) { ctx.R0 = 0; return; } Seen[27] = 0x02031200; " + CopyStaged + " ctx.R0 = 1;"),
                ("ADMG_SetMonTradeOrigin", 0x081F0280u, "Seen[19] = Memory.Read8(ctx.R1); Seen[20] = Memory.Read8(ctx.R1 + 7); Seen[21] = ctx.R2; ctx.R0 = 1;"),
                // Seen[26] selects the outcome; a party gift copies into Seen[25]'s slot of gParties[B_TRAINER_PLAYER].
                ("GiveScriptedMonToPlayer", 0x081F02A0u,
                    "Seen[22]++; Seen[23] = ctx.R1; if (Seen[26] != 40) { ctx.R0 = Seen[26]; return; }"
                    + $" for (uint i = 0; i < {PartyBytes}; i++) Memory.Write8(0x02030000u + Seen[25] * {PartyBytes} + i, Memory.Read8(ctx.R0 + i)); ctx.R0 = 40;"),
            ]));
        _game = SdkTestHost.Game(TestMods.C, layout, _native.Binding, false);
        _factory = _game.PokemonFactory;
        // A preset trainer ID
        Guest.Bytes(StagedMon, SyntheticPokemon.Party(State, 2400, 0x0001E240, mon =>
        {
            mon.Nickname("MUDKIP");
            mon.OtName("TRADER");
            mon.Sub(0, "bf0_species", 258);
            mon.Sub(0, "bf0_heldItem", 13);
            mon.Sub(1, "bf1_move1", 33);
            mon.Sub(3, "bf3_hpIV", 31);
            mon.PartyU8("mon_level", 12);
            mon.PartyU16("mon_maxHP", 34);
        }));
        Guest.Bytes(StagedEgg, SyntheticPokemon.Party(State, 4800, 0x00003039, mon =>
        {
            mon.Box("bfb_isEgg", 1);
            mon.Sub(0, "bf0_species", 25);
            mon.Sub(0, "bf0_friendship", 10);
            mon.PartyU8("mon_level", 5);
        }));
    }

    public void Dispose() => Guest.Clear(Parties, 0x1400);

    [Fact]
    public void CreateHandsTheTemplateAndTrainerToTheNativeFactoryAndReadsItsRecord()
    {
        var registers = new RecompContext { R13 = Stack };
        Threads.InContext(registers, context =>
        {
            var made = _factory.Create(context, new PokemonCreation
            {
                Species = 258, Level = 12, Nature = 3, Gender = PokemonGender.Female, IsShiny = false,
                Ivs = [31, null, null, null, null, null], Evs = [4, 0, 0, 0, 0, 0], Moves = [33, null, null, null],
                Trainer = OriginalTrainer.Preset(0x0001E240),
            });
            Assert.Equal((258u, 12u, 3u, 31u, 33u), (_native.Seen[0], _native.Seen[1], _native.Seen[2], _native.Seen[3], _native.Seen[4]));
            Assert.Equal((24u, 0xFEu, 4u), (_native.Seen[5], _native.Seen[9], _native.Seen[10])); // gift origin, MON_FEMALE, EVs
            Assert.Equal(0b10u, _native.Seen[6]); // doNotUseDefaultShinyness only
            Assert.Equal((5u, 0x0001E240u), (_native.Seen[7], _native.Seen[8]));
            Assert.True(made.ChecksumValid);
            Assert.False(made.IsBoxRecord);
            Assert.Equal((258, 12, 2400u, 0x0001E240u, "TRADER"), (made.Species, made.Level, made.Personality, made.OtId, made.OtName));
            Assert.Equal((13, 33, 31, 34), (made.Record.HeldItem, made.Record.Move(0), made.Record.Iv(0), made.Record.MaxHp));
            Assert.Equal("MUDKIP", made.Record.Nickname);

            // Defaults: random IVs, level-up moves, random nature and gender, the player as trainer, no override flags
            _factory.Create(context, new PokemonCreation { Species = 258, Level = 5 });
            Assert.Equal((25u, 32u, 0x3FFFu, 1u, 0u, 3u), (_native.Seen[2], _native.Seen[3], _native.Seen[4], _native.Seen[9], _native.Seen[6], _native.Seen[7]));
        });
        Assert.Equal(Stack, registers.R13);
    }

    [Fact]
    public void CreationRefusesWhatTheGameWouldRejectOrSilentlySubstitute()
    {
        var registers = new RecompContext { R13 = Stack };
        Threads.InContext(registers, context =>
        {
            var valid = new PokemonCreation { Species = 258, Level = 5 };
            Assert.Throws<ArgumentException>(() => _factory.Create(context, valid with { Species = 0xFFFF }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(context, valid with { Level = 0 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(context, valid with { Level = 101 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(context, valid with { Ivs = [32, null, null, null, null, null] }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(context, valid with { Evs = [253, 0, 0, 0, 0, 0] }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(context, valid with { Evs = [252, 252, 252, 0, 0, 0] }));
            Assert.Throws<ArgumentException>(() => _factory.Create(context, valid with { Moves = [1, 2] }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(context, valid with { DynamaxLevel = 11 }));
            Assert.Throws<ArgumentException>(() => _factory.CreateEgg(context, 0));
            // The total limit can be lifted, as givemon's ignoreTotalEvCheck does
            _factory.Create(context, valid with { Evs = [252, 252, 252, 0, 0, 0], IgnoreTotalEvCheck = true });
            Assert.Equal(1u, _native.Seen[6]);
        });
        Assert.Equal(Stack, registers.R13);
    }

    [Fact]
    public void BaseRecordsPassTheTrainerOnTheStackAndEggsComeFromTheDaycareFactory()
    {
        Threads.InContext(new RecompContext { R13 = Stack }, context =>
        {
            var mon = _factory.CreateBase(context, 258, 12, 2400, OriginalTrainer.RandomNoShiny);
            Assert.Equal((258u, 12u, 2400u, 9u, 0u), (_native.Seen[11], _native.Seen[12], _native.Seen[13], _native.Seen[14], _native.Seen[15]));
            Assert.Equal(258, mon.Species);

            var box = _factory.CreateBoxBase(context, 258, 12, 2400, OriginalTrainer.Player);
            Assert.True(box.IsBoxRecord);
            Assert.Equal((258u, 258, 2400u), (_native.Seen[16], box.Species, box.Personality));

            var egg = _factory.CreateEgg(context, 25, hotSpringsLocation: true);
            Assert.Equal((25u, 1u), (_native.Seen[17], _native.Seen[18]));
            Assert.True(egg.IsEgg);
            Assert.Equal((25, 10), (egg.Species, egg.Record.Friendship));
        });
    }

    [Fact]
    public void GivingReportsWhereThePokemonWentAndRespectsAFullParty()
    {
        var mudkip = new PokemonCreation { Species = 258, Level = 12, Trade = new TradeOrigin("TRADER", PokemonGender.Male) };
        Threads.InContext(new RecompContext { R13 = Stack }, context =>
        {
            // Slot 0 holds a Pokémon, so the first empty slot is 1
            Guest.Bytes(Parties, SyntheticPokemon.Party(State, 4800, 1, mon => mon.Sub(0, "bf0_species", 1)));
            Guest.U8(PartiesCount, 1);
            _native.Seen[25] = 1;
            _native.Seen[26] = 40;
            var given = _factory.Give(context, mudkip);
            Assert.Equal((GiveDestination.Party, 1, true), (given.Destination, given.PartySlot, given.Given));
            Assert.Equal(6u, _native.Seen[23]); // PARTY_SIZE: the first free slot, not a slot overwrite
            Assert.Equal((0u, 0xFFu), (_native.Seen[21], _native.Seen[20])); // MALE; the name is terminated within PLAYER_NAME_LENGTH + 1 bytes
            Assert.Equal(State.Text.Encode("TRADER", 8, 7)[0], (byte)_native.Seen[19]);
            Assert.Equal((258, 2400u), (_game.Party.Read(1).Species, _game.Party.Read(1).Personality));

            _native.Seen[26] = 41;
            Assert.Equal(GiveDestination.Storage, _factory.GiveEgg(context, 25).Destination);
            _native.Seen[26] = 42;
            var nowhere = _factory.Give(context, mudkip);
            Assert.Equal((GiveDestination.NoSpace, false), (nowhere.Destination, nowhere.Given));
            Assert.Equal(258, nowhere.Pokemon.Species);

            // A full party: without the PC the game is never asked to give it
            for (uint slot = 0; slot < 6; slot++) Guest.Bytes(Parties + slot * (uint)PartyBytes, SyntheticPokemon.Party(State, 4800, slot, mon => mon.Sub(0, "bf0_species", 1)));
            uint calls = _native.Seen[22];
            var full = _factory.Give(context, mudkip, allowStorage: false);
            Assert.Equal((GiveDestination.PartyFull, (int?)null, calls), (full.Destination, full.PartySlot, _native.Seen[22]));

            // A reported party gift that did not land in the expected slot is not reported as success
            Guest.Clear(Parties + 3 * (uint)PartyBytes, PartyBytes);
            _native.Seen[25] = 4;
            _native.Seen[26] = 40;
            Assert.Throws<InvalidDataException>(() => _factory.Give(context, mudkip));
            _native.Seen[26] = 7;
            Guest.Clear(Parties + 3 * (uint)PartyBytes, PartyBytes);
            Assert.Throws<InvalidDataException>(() => _factory.Give(context, mudkip));
        });
    }
}
