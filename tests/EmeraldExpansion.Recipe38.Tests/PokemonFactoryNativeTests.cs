using System.Text.Json;
using ADMG101.GameState;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string PokemonFactoryFeature = "pokemon-factory";

    /// <summary>
    /// The prepared CreateMon, CreateBoxMon, CreateMonFromTemplate, CreateEgg and GiveScriptedMonToPlayer through the pointer
    /// adapters, over fresh save blocks and storage: every result is read back through the party and the state-layout codec.
    /// </summary>
    private static void VerifyPokemonFactory(ExpansionGame game, GuestContext context, string work)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "pokemon-factory-proof-" + name);
        var state = game.Layout.StateLayout!;
        var factory = game.PokemonFactory;
        uint saveBlock2 = Allocate("SaveBlock2");
        Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), Allocate("SaveBlock1"));
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), saveBlock2);
        uint storage = Allocate("PokemonStorage");
        Memory.Write32(game.Symbols.Address("gPokemonStoragePtr"), storage);
        var sb2 = game.Layout.Struct("SaveBlock2");
        byte[] playerName = state.Text.Encode("PLAYER", 8, 7);
        for (int i = 0; i < playerName.Length; i++) Memory.Write8(saveBlock2 + (uint)(sb2["playerName"].Offset + i), playerName[i]);
        const uint playerId = 0xA5A51234;
        for (int i = 0; i < 4; i++) Memory.Write8(saveBlock2 + (uint)(sb2["playerTrainerId"].Offset + i), (byte)(playerId >> (8 * i)));
        Call("ZeroPlayerPartyMons");
        Memory.Write8(game.Party.CountAddress, 0);

        uint pikachu = (uint)game.Ids.Species["SPECIES_PIKACHU"], mudkip = (uint)game.Ids.Species["SPECIES_MUDKIP"];
        uint thunderbolt = (uint)game.Ids.Moves["MOVE_THUNDERBOLT"], lightBall = (uint)game.Ids.Items["ITEM_LIGHT_BALL"];
        uint adamant = (uint)game.Ids.Natures["NATURE_ADAMANT"];
        var cases = new List<string>();

        // Ordinary creation: the game resolves the requested properties and computes stats; the player is the trainer
        var made = factory.Create(context, new PokemonCreation
        {
            Species = pikachu, Level = 50, HeldItem = lightBall, Nature = adamant,
            Ivs = [31, 31, 31, 31, 31, 31], Evs = [4, 252, 0, 252, 0, 0], Moves = [thunderbolt, 0, 0, 0],
        });
        Assert.True(made.ChecksumValid);
        Assert.Equal(((int)pikachu, 50, (int)lightBall, (int)adamant), (made.Species, made.Level, made.Record.HeldItem, made.Record.Nature));
        Assert.All(Enumerable.Range(0, 6), stat => Assert.Equal(31, made.Record.Iv(stat)));
        Assert.Equal((4, 252, 252), (made.Record.Ev(0), made.Record.Ev(1), made.Record.Ev(3)));
        Assert.Equal(((int)thunderbolt, 0), (made.Record.Move(0), made.Record.Move(1)));
        Assert.Equal((playerId, "PLAYER"), (made.OtId, made.OtName));
        Assert.True(made.Record.MaxHp > 0 && made.Record.Hp == made.Record.MaxHp);
        Assert.False(made.IsEgg);
        cases.Add("template-properties-and-stats");

        var preset = factory.Create(context, new PokemonCreation { Species = mudkip, Level = 5, Trainer = OriginalTrainer.Preset(0x12345678), IsShiny = true });
        Assert.Equal((0x12345678u, true, 5), (preset.OtId, preset.IsShiny, preset.Level));
        Assert.NotEqual(0, preset.Record.Move(0)); // the level-up moveset
        cases.Add("preset-trainer-and-forced-shiny");

        var traded = factory.Create(context, new PokemonCreation { Species = mudkip, Level = 10, Trade = new TradeOrigin("TRADER", PokemonGender.Female) });
        Assert.Equal(("TRADER", 1, (int)game.Layout.Constant("METLOC_IN_GAME_TRADE")), (traded.OtName, traded.Record.OtGender, traded.Record.MetLocation));
        Assert.True(traded.ChecksumValid);
        cases.Add("in-game-trade-origin");

        var random = factory.Create(context, new PokemonCreation { Species = mudkip, Level = 10, Trainer = OriginalTrainer.RandomNoShiny });
        Assert.False(random.IsShiny);
        cases.Add("random-no-shiny-trainer");

        var baseMon = factory.CreateBase(context, pikachu, 7, 0x00C0FFEE, OriginalTrainer.Preset(42));
        Assert.Equal(((int)pikachu, 7, 0x00C0FFEEu, 42u, "PLAYER"), (baseMon.Species, baseMon.Level, baseMon.Personality, baseMon.OtId, baseMon.OtName));
        Assert.Equal(0, baseMon.Record.Move(0)); // CreateMon gives no moves: its callers do
        var box = factory.CreateBoxBase(context, mudkip, 9, 0x01020304, OriginalTrainer.Player);
        Assert.True(box.IsBoxRecord && box.ChecksumValid);
        Assert.Equal(((int)mudkip, 0x01020304u, playerId), (box.Species, box.Personality, box.OtId));
        Assert.Equal(9u, Call("GetLevelFromBoxMonExp", WriteBox(context, state, box.Record)));
        cases.Add("create-mon-and-box-mon-with-trainer-id");

        var egg = factory.CreateEgg(context, pikachu);
        Assert.True(egg.IsEgg && egg.ChecksumValid);
        Assert.Equal(((int)pikachu, 0), (egg.Species, egg.Record.MetLevel));
        cases.Add("daycare-egg");

        Assert.Throws<ArgumentException>(() => factory.Create(context, new PokemonCreation { Species = 0, Level = 5 }));
        Assert.Throws<ArgumentException>(() => factory.CreateBase(context, uint.MaxValue, 5, 0, OriginalTrainer.Player));
        Assert.Throws<ArgumentException>(() => factory.CreateEgg(context, (uint)game.Ids.Species["SPECIES_EGG"]));
        cases.Add("native-refusals");

        // Gifts fill the party in order, then respect a full party or go to the PC
        for (int slot = 0; slot < game.Party.Capacity; slot++)
        {
            var given = factory.Give(context, new PokemonCreation { Species = mudkip, Level = 5 + slot });
            Assert.Equal((GiveDestination.Party, (int?)slot), (given.Destination, given.PartySlot));
            Assert.Equal(slot + 1, game.Party.Count);
            Assert.Equal((5 + slot, given.Pokemon.Personality), (game.Party[slot].Level, game.Party[slot].Personality));
        }
        Assert.Equal(GiveDestination.PartyFull, factory.Give(context, new PokemonCreation { Species = pikachu, Level = 5 }, allowStorage: false).Destination);
        Assert.Equal(game.Party.Capacity, game.Party.Count);
        var stored = factory.GiveEgg(context, pikachu);
        Assert.Equal(GiveDestination.Storage, stored.Destination);
        var boxes = game.Layout.Struct("PokemonStorage")["boxes"];
        byte[] first = new byte[state["boxPokemon"]];
        context.ReadBytes(storage + (uint)boxes.Offset, first);
        var inPc = PokemonRecord.Decode(state, first);
        Assert.Equal((true, (int)pikachu, stored.Pokemon.Personality), (inPc.IsEgg, inPc.Species, inPc.Personality));
        cases.Add("give-party-full-and-storage");

        string factoryReport = Environment.GetEnvironmentVariable("EE_R38_FACTORY_REPORT") ?? Path.Combine(work, "worker-output", "pokemon-factory-native.json");
        Assert.False(File.Exists(factoryReport), "Use a fresh EE_R38_FACTORY_REPORT path to preserve native evidence.");
        File.WriteAllText(factoryReport, JsonSerializer.Serialize(new
        {
            status = "PASS", feature = "mon-generation", cases,
            limitations = new[] { "Fresh zeroed save blocks: no field, script or battle scene", "MON_CANT_GIVE (full PC) is exercised synthetically only" },
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static uint WriteBox(GuestContext context, StateLayout state, PokemonRecord record)
    {
        byte[] bytes = record.Encode();
        uint pointer = context.Reserve(state["boxPokemon"]);
        context.WriteBytes(pointer, bytes.AsSpan(0, state["boxPokemon"]));
        return pointer;
    }
}
