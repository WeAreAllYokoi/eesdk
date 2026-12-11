using ADMG101.GameState;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Live state over synthetic RAM: save blocks behind their pointers, gMain, object events, the map header and the battle parties,
/// written as build 46's compiler lays them out (every offset from its descriptor) and read back through the SDK.
/// </summary>
public sealed class WorldTests : IDisposable
{
    // RAM no other test uses
    private const uint Ewram = 0x02008000;
    private const int EwramBytes = 0x14100;
    private const uint Iwram = 0x03004000;
    private const int IwramBytes = 0x900;

    private const uint Main = Iwram;
    private const uint SaveBlock1Ptr = Iwram + 0x800;
    private const uint SaveBlock2Ptr = Iwram + 0x804;
    private const uint StoragePtr = Iwram + 0x808;
    private const uint SaveBlock3Ptr = Iwram + 0x80C;
    private const uint SaveBlock1 = Ewram;
    private const uint MovedSaveBlock1 = Ewram + 0x4000;
    private const uint SaveBlock2 = Ewram + 0x8000;
    private const uint SaveBlock3 = Ewram + 0x9000;
    private const uint Storage = Ewram + 0xA000;
    private const uint Parties = Ewram + 0x12000;      // 4 x 6 records of 156 bytes, to 0x12EA0
    private const uint ObjectEvents = Ewram + 0x13000; // 16 x 40 bytes
    private const uint PlayerAvatar = Ewram + 0x13400;
    private const uint MapHeader = Ewram + 0x13500;
    private const uint PartiesCount = Ewram + 0x14000;

    private static readonly Dictionary<string, uint> Symbols = new()
    {
        ["gMain"] = Main,
        ["gSaveBlock1Ptr"] = SaveBlock1Ptr,
        ["gSaveBlock2Ptr"] = SaveBlock2Ptr,
        ["gPokemonStoragePtr"] = StoragePtr,
        ["gSaveBlock3Ptr"] = SaveBlock3Ptr,
        ["gObjectEvents"] = ObjectEvents,
        ["gPlayerAvatar"] = PlayerAvatar,
        ["gMapHeader"] = MapHeader,
        ["gParties"] = Parties,
        ["gPartiesCount"] = PartiesCount,
    };

    private readonly ExpansionGame _game;

    public WorldTests()
    {
        ExpansionSdk.RegisterTarget(Target.RomSha1);
        Guest.Clear(Ewram, EwramBytes);
        Guest.Clear(Iwram, IwramBytes);
        _game = PlacedSurface.Game(Symbols);
    }

    public void Dispose()
    {
        Guest.Clear(Ewram, EwramBytes);
        Guest.Clear(Iwram, IwramBytes);
        ExpansionSdk.ResetForTests();
    }

    private static StateLayout State => FakeGame.Layout.StateLayout!;

    private static uint Offset(string structName, string field) => (uint)FakeGame.Layout.Struct(structName)[field].Offset;

    private static uint Size(string structName) => (uint)FakeGame.Layout.Struct(structName).Size;

    // SaveBlock1.location.mapId: one 32-bit MapId (group << 8 | num) in build 46
    private static uint LocationMapId => Offset("SaveBlock1", "location") + Offset("WarpData", "mapId");

    [Fact]
    public void SaveBlockAddressesAndTheLocationFollowTheGamesPointers()
    {
        Assert.False(_game.SaveBlocks.AreSetUp);
        Assert.Equal(0u, _game.SaveBlocks.SaveBlock1);
        var unset = Assert.Throws<InvalidOperationException>(() => _game.Location);
        Assert.Contains("gSaveBlock1Ptr is NULL", unset.Message);
        Assert.Throws<InvalidOperationException>(() => _game.State);

        Guest.U32(SaveBlock1Ptr, SaveBlock1);
        Guest.U32(SaveBlock2Ptr, SaveBlock2);
        Guest.U32(StoragePtr, Storage);
        Guest.U32(SaveBlock3Ptr, SaveBlock3);
        Guest.S16(SaveBlock1, 5);                // pos.x
        Guest.S16(SaveBlock1 + 2, 9);            // pos.y
        Guest.U32(SaveBlock1 + LocationMapId, new MapId(0, 16).Value);
        Assert.True(_game.SaveBlocks.AreSetUp);
        Assert.Equal((SaveBlock1, SaveBlock2, Storage, SaveBlock3), (_game.SaveBlocks.SaveBlock1, _game.SaveBlocks.SaveBlock2, _game.SaveBlocks.PokemonStorage, _game.SaveBlocks.SaveBlock3));
        Assert.Equal(new PlayerLocation(new MapId(0, 16), "MAP_ROUTE101", 5, 9), _game.Location);
        Assert.Equal("MAP_ROUTE101 (5, 9)", _game.Location.ToString());

        // The game moves its save blocks; the next read follows
        Guest.U32(MovedSaveBlock1 + LocationMapId, new MapId(0, 17).Value);
        Guest.S16(MovedSaveBlock1, -1);
        Guest.U32(SaveBlock1Ptr, MovedSaveBlock1);
        Assert.Equal(new PlayerLocation(new MapId(0, 17), "MAP_ROUTE102", -1, 0), _game.Location);
        Assert.Equal(MovedSaveBlock1, _game.SaveBlocks.SaveBlock1);
    }

    [Fact]
    public void TheStateViewReadsTheLiveSaveBlocksAndRefusesWrites()
    {
        Guest.U32(SaveBlock1Ptr, SaveBlock1);
        Guest.U32(SaveBlock2Ptr, SaveBlock2);
        Guest.U32(StoragePtr, Storage);
        Guest.Text(SaveBlock2 + (uint)State["sb2_playerName"], "MAY", 8);
        Guest.U32(SaveBlock2 + (uint)State["sb2_playerTrainerId"], 0x00015DD8);
        Guest.U32(SaveBlock2 + (uint)State["sb2_encryptionKey"], 0x11223344);
        Guest.U32(SaveBlock1 + (uint)State["sb1_money"], 3000 ^ 0x11223344u);
        Guest.U8(SaveBlock1 + (uint)State["sb1_flags"] + 4, 0x02);   // flag 0x21
        Guest.U32(SaveBlock1 + (uint)State["sb1_vars"] + 4 * 3, 7);  // var 0x4003 (build 46's vars are u32)
        uint slot = SaveBlock1 + (uint)State["sb1_bag"] + (uint)State["bag_items"];   // build 46: u32 item, then the quantity
        Guest.U32(slot, 28);
        Guest.U16(slot + (uint)State["itemSlot_quantity"], 5 ^ 0x3344);

        var state = _game.State;
        Assert.Equal(("MAY", 0x00015DD8u, 3000u), (state.PlayerName, state.TrainerId, state.Money));
        Assert.True(state.GetFlag(0x21));
        Assert.False(state.GetFlag(0x22));
        Assert.Equal(7u, state.GetVar(0x4003));
        Assert.Equal(5, state.ItemCount(28));
        Assert.Equal(0, state.PartyCount);
        Assert.Equal(0, state.CurrentBox);
        Assert.Throws<NotSupportedException>(() => state.Money = 1);
        Assert.Throws<NotSupportedException>(() => state.SetFlag(0x21, false));
        Assert.True(state.GetFlag(0x21));

        // A view made after the game moved SaveBlock1 reads the new place
        Guest.U32(MovedSaveBlock1 + (uint)State["sb1_money"], 50 ^ 0x11223344u);
        Guest.U32(SaveBlock1Ptr, MovedSaveBlock1);
        Assert.Equal(50u, _game.State.Money);
    }

    [Fact]
    public void MainResolvesItsCallbacksToFunctionNames()
    {
        Assert.True(FakeGame.Game.Binding.TryGetFunctionAddress("FlagSet", out uint flagSet));
        Guest.U32(Main + 4, FakeGame.CB2OverworldAddress | 1);
        var main = _game.Main;
        Assert.Equal(Main, main.Address);
        Assert.Equal(0u, main.Callback1);
        Assert.Null(main.Callback1Name);
        Assert.Equal(FakeGame.CB2OverworldAddress | 1, main.Callback2);
        Assert.Equal("CB2_Overworld", main.Callback2Name);
        Assert.False(main.InBattle);

        Guest.U32(Main, flagSet | 1);
        Guest.U32(Main + 4, 0x08123457);
        Guest.U8(Main + 0x439, 0x02);            // inBattle: bit 1 of the byte at 0x439
        Assert.Equal("FlagSet", main.Callback1Name);
        Assert.Null(main.Callback2Name);
        Assert.True(main.InBattle);
        Guest.U8(Main + 0x439, 0xFD);            // every other bit of that byte
        Assert.False(main.InBattle);
    }

    [Fact]
    public void ObjectEventsFindThePlayerTheFollowerAndObjectsByLocalId()
    {
        void Object(int slot, byte localId, MapId map, short x, short y, Action<uint>? more = null)
        {
            uint at = ObjectEvents + (uint)slot * Size("ObjectEvent");
            Guest.U8(at, 0x01);                  // active
            Guest.U8(at + Offset("ObjectEvent", "localId"), localId);
            Guest.U32(at + Offset("ObjectEvent", "mapId"), map.Value);
            Guest.S16(at + Offset("ObjectEvent", "currentCoords"), x);
            Guest.S16(at + Offset("ObjectEvent", "currentCoords") + 2, y);
            more?.Invoke(at);
        }

        var route101 = new MapId(0, 16);
        Object(0, 0xFF, route101, 12, 16, at =>
        {
            Guest.U8(at + 2, 0x01);              // isPlayer
            Guest.U16(at + 4, 0x0100);           // graphicsId
            Guest.U8(at + 6, 0x0B);              // movementType
            Guest.U8(at + 0x0B, 0x53);           // currentElevation 3, previousElevation 5
            Guest.U8(at + 24, 0x42);             // facingDirection 2, movementDirection 4
            Guest.U8(at + 35, 2);                // spriteId
        });
        Object(3, 0xFE, route101, 12, 17, at =>
        {
            Guest.U8(at + 1, 0x21);              // frozen, invisible
            Guest.U16(at + 4, (ushort)(0x4000 | 1));
        });
        Object(5, 1, new MapId(0, 17), 1, 1);
        Object(6, 1, route101, 2, 2);
        Guest.U8(ObjectEvents + 7 * Size("ObjectEvent") + Offset("ObjectEvent", "localId"), 2);   // inactive, local id 2

        var objects = _game.ObjectEvents;
        Assert.Equal((ObjectEvents, 16), (objects.Address, objects.Count));
        Assert.Equal([0, 3, 5, 6], objects.Active.Select(o => o.Slot));

        Guest.U8(PlayerAvatar + 5, 0);           // objectEventId
        var player = objects.PlayerObject!.Value;
        Assert.Equal((0, 0xFF, true, false), (player.Slot, player.LocalId, player.IsPlayer, player.IsInvisible));
        Assert.Equal((12, 16, 5, 9), (player.X, player.Y, player.MapX, player.MapY));
        Assert.Equal((3, 2, 2, 0x0100, 0x0B), (player.Elevation, player.FacingDirection, player.SpriteId, player.GraphicsId, player.MovementType));
        Assert.Equal(route101, player.Map);
        Assert.Equal(objects[0], player);
        Assert.Equal(0, objects.PlayerAvatar.ObjectEventId);

        var follower = objects.Follower!.Value;
        Assert.Equal((3, true, true, 0x4001), (follower.Slot, follower.IsInvisible, follower.IsFrozen, follower.GraphicsId));

        Assert.Equal(5, objects.FindByLocalId(1)!.Value.Slot);
        Assert.Equal(6, objects.FindByLocalId(1, route101)!.Value.Slot);
        Assert.Null(objects.FindByLocalId(1, new MapId(0, 18)));
        Assert.Null(objects.FindByLocalId(2));
        Assert.False(objects[7].IsActive);
        Assert.Equal("object event 7: inactive", objects[7].ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => objects[16]);

        Guest.U8(PlayerAvatar + 5, 7);           // an inactive slot
        Assert.Null(objects.PlayerObject);
        Guest.U8(PlayerAvatar + 5, 16);          // no slot at all
        Assert.Null(objects.PlayerObject);
    }

    [Fact]
    public void TheMapHeaderReadsTypeAndFlagBits()
    {
        Guest.U16(MapHeader + Offset("MapHeader", "music"), 0x16F);
        Guest.U32(MapHeader + Offset("MapHeader", "mapLayoutId"), 0x123);
        Guest.U32(MapHeader + Offset("MapHeader", "regionMapSectionId"), 0x10);
        Guest.U8(MapHeader + Offset("MapHeader", "weather"), 2);
        Guest.U8(MapHeader + Offset("MapHeader", "mapType"), 8);
        Guest.U8(MapHeader + Offset("MapHeader", "floorNumber"), 0xFF);   // s8
        Guest.U8(MapHeader + Offset("MapHeader", "allowCycling"), 0x2E);  // allowEscaping, allowRunning, showMapName, cave
        Guest.U8(MapHeader + Offset("MapHeader", "battleType"), 3);

        var header = _game.MapHeader;
        Assert.Equal((8, "MAP_TYPE_INDOOR"), (header.MapType, header.MapTypeName));
        Assert.Equal((0x123u, 0x16F, 0x10, 2, -1, 3), (header.MapLayoutId, header.Music, header.RegionMapSectionId, header.Weather, header.FloorNumber, header.BattleType));
        Assert.Equal((false, true, true, true, true), (header.AllowCycling, header.AllowEscaping, header.AllowRunning, header.ShowMapName, header.IsCave));
    }

    [Fact]
    public void PartiesDecodeTheGamesRecords()
    {
        // 24024 = 24 * 1001 keeps the substructs in order; 24024 % 25 = NATURE_QUIRKY; otId 0x5DD8 makes it shiny
        byte[] bulbasaur = SyntheticPokemon.Party(State, 24024, 0x5DD8, mon =>
        {
            mon.Nickname("BULBA");
            mon.OtName("TEST");
            mon.Sub(0, "bf0_species", 1);
            mon.Sub(0, "bf0_heldItem", 28);
            mon.Sub(0, "bf0_friendship", 70);
            mon.Sub(1, "bf1_move1", 33);
            mon.Sub(1, "bf1_move2", 45);
            mon.Sub(1, "bf1_pp1", 35);
            mon.Sub(1, "bf1_pp2", 40);
            mon.PartyU8("mon_level", 5);
            mon.PartyU16("mon_hp", 19);
            mon.PartyU16("mon_maxHP", 21);
            mon.PartyU16("mon_attack", 11);
            mon.PartyU16("mon_defense", 12);
            mon.PartyU16("mon_speed", 13);
            mon.PartyU16("mon_spAttack", 14);
            mon.PartyU16("mon_spDefense", 15);
            mon.PartyU32("mon_status", 0x08);
        });
        byte[] geodude = SyntheticPokemon.Party(State, 48, 0x12345678, mon =>
        {
            mon.Nickname("GEODUDE");
            mon.Sub(0, "bf0_species", 74);
            mon.PartyU8("mon_level", 21);
        });
        Guest.Bytes(Parties, bulbasaur);
        Guest.Bytes(Parties + 6 * Size("Pokemon"), geodude);     // gParties[B_TRAINER_OPPONENT_A][0]: 6 records in
        Guest.Bytes(PartiesCount, [1, 1, 0, 0]);

        var party = _game.Party;
        Assert.Equal((Parties, PartiesCount, 6, 1, 0), (party.Address, party.CountAddress, party.Capacity, party.Count, party.Trainer));
        var mon = party[0];
        Assert.True(mon.ChecksumValid);
        Assert.True(mon.HasSpecies);
        Assert.False(mon.IsEgg);
        Assert.Equal((1, "SPECIES_BULBASAUR", "BULBA", 5, 19, 21), (mon.Species, mon.SpeciesName, mon.Nickname, mon.Level, mon.Hp, mon.MaxHp));
        Assert.Equal((11, 12, 13, 14, 15, 21), (mon.Attack, mon.Defense, mon.Speed, mon.SpAttack, mon.SpDefense, mon.Stat(0)));
        Assert.Equal((0x08u, 28, 70), (mon.Status, mon.HeldItem, mon.Friendship));
        Assert.Equal([33, 45, 0, 0], mon.Moves);
        Assert.Equal((35, 40), (mon.Pp(0), mon.Pp(1)));
        Assert.Equal((24, true, 24024u, 0x5DD8u, "TEST"), (mon.Nature, mon.IsShiny, mon.Personality, mon.OtId, mon.OtName));
        Assert.Equal(Parties, mon.Address);
        Assert.Equal(bulbasaur, mon.Record.Encode());
        Assert.Equal("slot 0: SPECIES_BULBASAUR Lv5 \"BULBA\"", mon.ToString());

        var enemy = _game.EnemyParty;
        Assert.Equal((Parties + 6 * Size("Pokemon"), PartiesCount + 1, 1), (enemy.Address, enemy.CountAddress, enemy.Count));
        Assert.Equal((74, 21, "GEODUDE", false), (enemy[0].Species, enemy[0].Level, enemy[0].Nickname, enemy[0].IsShiny));

        // Past the count, the indexer refuses; Read decodes any slot, and an empty one has no species
        Assert.Throws<ArgumentOutOfRangeException>(() => party[1]);
        Assert.False(party.Read(1).HasSpecies);
        Assert.Equal("slot 1: empty", party.Read(1).ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => party.Read(6));
        Assert.Single(party);

        // A count past PARTY_SIZE is clamped; a damaged record fails its checksum, as the game's Bad Egg check does
        Guest.U8(PartiesCount, 9);
        Assert.Equal(6, party.Count);
        Guest.U8(Parties + (uint)State["box_secure"] + 5, (byte)(bulbasaur[State["box_secure"] + 5] ^ 0x10));
        Assert.False(party[0].ChecksumValid);
        Assert.Contains("Bad Egg", party[0].ToString());
    }

    [Fact]
    public void EditWritesTheChangedRecordBackWithItsChecksum()
    {
        byte[] bulbasaur = SyntheticPokemon.Party(State, 24024, 0x5DD8, mon =>
        {
            mon.Nickname("BULBA");
            mon.OtName("TEST");
            mon.Sub(0, "bf0_species", 1);
            mon.Sub(0, "bf0_friendship", 70);
            mon.Sub(1, "bf1_move1", 33);
            mon.Sub(1, "bf1_pp1", 35);
            mon.PartyU8("mon_level", 5);
            mon.PartyU16("mon_hp", 19);
            mon.PartyU16("mon_maxHP", 21);
        });
        Guest.Bytes(Parties, bulbasaur);
        Guest.Bytes(PartiesCount, [1, 0, 0, 0]);

        var edited = _game.Party.Edit(0, record =>
        {
            record.Nickname = "SPROUT";
            record.HeldItem = 28;
            record.Friendship = 255;
            record.SetMove(1, 45, 40);
        });

        // The game's memory now holds the re-encoded record: it decodes with a valid checksum and the changes
        Assert.True(edited.ChecksumValid);
        var stored = _game.Party[0];
        Assert.True(stored.ChecksumValid);
        Assert.Equal(("SPROUT", 28, 255), (stored.Nickname, stored.HeldItem, stored.Friendship));
        Assert.Equal([33, 45, 0, 0], stored.Moves);
        Assert.Equal((35, 40), (stored.Pp(0), stored.Pp(1)));
        // ... and everything it did not touch
        Assert.Equal((1, 5, 19, 21, 24024u, 0x5DD8u, "TEST"), (stored.Species, stored.Level, stored.Hp, stored.MaxHp, stored.Personality, stored.OtId, stored.OtName));

        // An empty slot and a Bad Egg are refused and left as they are
        Assert.Throws<InvalidOperationException>(() => _game.Party.Edit(1, record => record.Friendship = 1));
        Guest.U8(Parties + (uint)State["box_secure"] + 5, 0x55);
        Assert.False(_game.Party[0].ChecksumValid);
        Assert.Contains("Bad Egg", Assert.Throws<InvalidOperationException>(() => _game.Party.Edit(0, record => record.Friendship = 1)).Message);
    }

    [Fact]
    public void APartyRecordFromTheGameStateFactoryRoundTrips()
    {
        if (!File.Exists(Target.Rom))
        {
            Assert.Skip($"The build 46 ROM is not at {Target.Rom} (EE_SDK_ROM overrides it). {Target.HowToPrepare}");
        }

        // Species, moves and natures are in the extended ROM's data
        var data = GameData.Load(State, Target.Rom, rom => ADMG101.HostContracts.ExtendedRomFile.Read(rom)
            .Select(s => new ADMG101.ModApi.Guest.GameImageSegment(s.Address, (int)s.Size, (int)s.FileOffset)));
        var trainer = new ByteStateMemory(new byte[State["sb2"]]);
        var saveBlock1 = new ByteStateMemory(new byte[State["sb1"]]);
        var offline = new GameStateView(State, saveBlock1, trainer, new PartyRegion(saveBlock1, State["sb1_playerParty"], State["sb1_playerPartyCount"]))
        {
            PlayerName = "BRENDAN",
            TrainerId = 0x89AB4321,
        };
        var spec = new PokemonSpec(data.Layout.Species.Resolve("SPECIES_MUDKIP"), 12)
        {
            Nickname = "Muddy",
            Nature = data.ResolveNature("Adamant"),
            Ivs = [31, 20, 10, 5, 0, 15],
            Shiny = true,
            HeldItem = data.Layout.Items.Resolve("ITEM_ORAN_BERRY"),
            Moves = [data.Layout.Moves.Resolve("MOVE_TACKLE"), data.Layout.Moves.Resolve("MOVE_WATER_GUN")],
        };
        var made = new PokemonFactory(data).CreateParty(spec, offline);
        byte[] stored = made.Encode();
        Guest.Bytes(Parties + Size("Pokemon"), stored);
        Guest.Bytes(PartiesCount, [2]);

        var mon = _game.Party[1];
        Assert.True(mon.ChecksumValid);
        Assert.Equal((made.Species, made.Level, made.Hp, made.MaxHp, made.Nickname), (mon.Species, mon.Level, mon.Hp, mon.MaxHp, mon.Nickname));
        Assert.Equal(Enumerable.Range(0, 6).Select(made.Stat), Enumerable.Range(0, 6).Select(mon.Stat));
        Assert.Equal((made.Nature, made.IsShiny, made.OtId, made.OtName, made.HeldItem), (mon.Nature, mon.IsShiny, mon.OtId, mon.OtName, mon.HeldItem));
        Assert.Equal(("SPECIES_MUDKIP", "Muddy", "BRENDAN", true), (mon.SpeciesName, mon.Nickname, mon.OtName, mon.IsShiny));
        Assert.Equal(Enumerable.Range(0, 4).Select(made.Move), mon.Moves);
        Assert.Equal(Enumerable.Range(0, 6).Select(made.Iv), Enumerable.Range(0, 6).Select(mon.Record.Iv));
        Assert.Equal(stored, mon.Record.Encode());

        // The game state view reads the same live record
        Guest.U32(SaveBlock1Ptr, SaveBlock1);
        Guest.U32(SaveBlock2Ptr, SaveBlock2);
        Assert.Equal(2, _game.State.PartyCount);
        Assert.Equal(stored, _game.State.PartyPokemon(1).Encode());
    }

    [Fact]
    public void APartyIsRefusedWhenTheStateLayoutsCodecDisagreesWithTheBuildsStructPokemon()
    {
        // The same build facts, except that level and mail trade places: the codec would read the level from the mail byte
        var swapped = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            var fields = root["structs"]!["Pokemon"]!["fields"]!.AsArray();
            var level = fields.Single(f => (string?)f!["name"] == "level")!;
            var mail = fields.Single(f => (string?)f!["name"] == "mail")!;
            (level["offset"], mail["offset"]) = ((int)mail["offset"]!, (int)level["offset"]!);
        }));
        var game = SdkTestHost.Game(TestMods.C, swapped, new PlacedSurface(Symbols), isValidatedBuild: false);
        var e = Assert.Throws<InvalidOperationException>(() => game.Party);
        Assert.Contains($"Pokemon.level is {Offset("Pokemon", "mail")} in the API descriptor and {Offset("Pokemon", "level")} in the state layout", e.Message);
        Assert.Throws<InvalidOperationException>(() => game.EnemyParty);
    }

    [Fact]
    public void PartyIndicesComeFromTheBuildsDescriptor()
    {
        Assert.Equal((0L, 1L), (FakeGame.Layout.Constant("B_TRAINER_PLAYER"), FakeGame.Layout.Constant("B_TRAINER_OPPONENT_A")));

        // A build that numbered the opponent's party differently would be read where it says
        var renumbered = SdkLayout.From(TestDescriptors.Edited(root => root["constants"]!["B_TRAINER_OPPONENT_A"] = 2));
        var game = SdkTestHost.Game(TestMods.C, renumbered, new PlacedSurface(Symbols), isValidatedBuild: false);
        Assert.Equal((2, Parties + 2 * 6 * Size("Pokemon"), PartiesCount + 2), (game.EnemyParty.Trainer, game.EnemyParty.Address, game.EnemyParty.CountAddress));
        Assert.Equal((0, Parties), (game.Party.Trainer, game.Party.Address));

        // One without the index refuses the parties, naming it
        var missing = SdkLayout.From(TestDescriptors.Edited(root => root["constants"]!.AsObject().Remove("B_TRAINER_PLAYER")));
        var without = SdkTestHost.Game(TestMods.C, missing, new PlacedSurface(Symbols), isValidatedBuild: false);
        Assert.Contains("constant B_TRAINER_PLAYER is missing", Assert.Throws<InvalidOperationException>(() => without.Party).Message);
    }
    [Fact]
    public void PartiesAndWorldRefuseOnABuildWithoutADescriptor()
    {
        var game = SdkTestHost.Game(TestMods.C, null, new PlacedSurface(Symbols), isValidatedBuild: false);
        foreach (var access in new Func<object>[] { () => game.Party, () => game.EnemyParty, () => game.Location, () => game.ObjectEvents, () => game.MapHeader, () => game.Main, () => game.SaveBlocks })
        {
            Assert.Contains("this build has no API descriptor", Assert.Throws<NotSupportedException>(access).Message);
        }
    }

    [Fact]
    public void APartyIsRefusedWhenAMemberNoLongerFitsTheCodecsType()
    {
        // struct Pokemon's hp turned signed: the capability names the member before any record is decoded
        var widened = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            var hp = root["structs"]!["Pokemon"]!["fields"]!.AsArray().Single(f => (string?)f!["name"] == "hp")!;
            hp["type"] = "s16";
            hp["kind"] = "int";
        }));
        var game = SdkTestHost.Game(TestMods.C, widened, new PlacedSurface(Symbols), isValidatedBuild: false);
        var e = Assert.Throws<InvalidOperationException>(() => game.Party);
        Assert.Contains("sdk.party", e.Message);
        Assert.Contains("Pokemon.hp", e.Message);
    }
}
