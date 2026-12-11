using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class LayoutTests
{
    private static readonly string LayoutFile = Path.Combine(AppContext.BaseDirectory, "layouts", Target.GameId + ".json");

    private static SdkLayout Layout => FakeGame.Layout;

    [Fact]
    public void ThePlatformCarriesTheDescriptorOfRecipe44AsItsNewest()
    {
        // Build 46 is the only described build
        Assert.Equal(Target.GameId, SdkLayout.EmbeddedGameIds.Max(StringComparer.Ordinal));
        Assert.Equal(SdkLayout.EmbeddedGameIds, ExpansionSdk.DescribedGameIds);
        var identity = Layout.Identity;
        Assert.Equal(Target.GameId, identity.GameId);
        Assert.Equal("emerald-expansion", identity.ModGameId);
        Assert.Equal(46, identity.Recipe);
        Assert.Equal(Target.RomSha1, identity.RomSha1);
        Assert.Equal(58228081, identity.RomSize);  // the .admgrom: the 32 MiB cartridge, then the extended ROM
        Assert.Equal(Target.ElfSha256, identity.ElfSha256);
        Assert.StartsWith("arm-none-eabi-gcc", identity.Compiler);
        Assert.Contains("14.2.1", identity.Compiler);
        Assert.Contains("-Wno-trigraphs", identity.CompilerFlags);
    }

    [Fact]
    public void TheLayoutFileIsInItsWritersCanonicalForm()
    {
        // Build 46's descriptor is written last by ADMG-101's tools/sdk-layout/finish_descriptor.py: json.dumps(descriptor,
        // indent=1), keys in the order the earlier stages left them (configVariants appended last), ASCII only. A hand edit or a
        // re-save by another tool changes the bytes.
        string text = File.ReadAllText(LayoutFile).ReplaceLineEndings("\n");
        Assert.All(text, c => Assert.True(c < 0x80, "the layout is ASCII"));
        var root = JsonNode.Parse(text)!.AsObject();
        Assert.Equal("configVariants", root.Last().Key);
        var options = new JsonSerializerOptions { WriteIndented = true, IndentSize = 1, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        Assert.Equal(text, EnsureAscii(root.ToJsonString(options)) + "\n");
    }

    // json.dumps(ensure_ascii=True): every character above 0x7F as \uXXXX with lowercase hex (build 46's text has "Pok\u00e9mon")
    private static string EnsureAscii(string json)
    {
        var escaped = new System.Text.StringBuilder(json.Length);
        foreach (char c in json)
        {
            escaped.Append(c < 0x80 ? c.ToString() : $"\\u{(int)c:x4}");
        }

        return escaped.ToString();
    }

    [Fact]
    public void TheLayoutRecordsNoAddress()
    {
        var root = JsonNode.Parse(File.ReadAllText(LayoutFile))!;
        root["identity"]!.AsObject().Remove("romSize");
        var numbers = new List<(string Path, long Value)>();
        Walk(root, "", numbers);
        Assert.NotEmpty(numbers);
        // Two build 46 constants are 1 << 25, which equals the EWRAM base by coincidence: a battle type bit and an offset
        string[] notAddresses = [".constants.BATTLE_TYPE_RECORDED_LINK", ".constants.SCRIPT_NATIVE_EFFECTS_OFFSET"];
        Assert.DoesNotContain(numbers, n => n.Value is >= 0x02000000 and < 0x0E000000 && !notAddresses.Contains(n.Path));
        // No key says "address" (function and id names may: they are names, not values, like SCR_OP_SETVADDRESS)
        root.AsObject().Remove("functions");
        root.AsObject().Remove("ids");
        Assert.DoesNotContain("address", root.ToJsonString(), StringComparison.OrdinalIgnoreCase);

        static void Walk(JsonNode? node, string path, List<(string, long)> numbers)
        {
            switch (node)
            {
                case JsonObject o:
                    foreach (var (key, value) in o)
                    {
                        Walk(value, path + "." + key, numbers);
                    }

                    break;
                case JsonArray a:
                    for (int i = 0; i < a.Count; i++)
                    {
                        Walk(a[i], $"{path}[{i}]", numbers);
                    }

                    break;
                // Multi-word configVariants values (beyond 64 bits) are data, too wide to be an address
                case JsonValue v when v.GetValueKind() == JsonValueKind.Number && long.TryParse(v.ToJsonString(), out long value):
                    numbers.Add((path, value));
                    break;
            }
        }
    }

    [Fact]
    public void StructsMatchBuild46sMeasurementsTheFollowerExampleUses()
    {
        var objectEvent = Layout.Struct("ObjectEvent");
        Assert.Equal(40, objectEvent.Size);
        AssertBits(objectEvent["active"], 0, 1, 0, 1);
        AssertBits(objectEvent["invisible"], 1, 1, 5, 1);
        AssertBits(objectEvent["currentElevation"], 0x0B, 1, 0, 4);
        Assert.Equal(4, objectEvent["graphicsId"].Offset);
        Assert.Equal(0x10, objectEvent["currentCoords"].Offset);
        Assert.Equal("Coords16", objectEvent["currentCoords"].StructName);
        Assert.Equal(0x23, objectEvent["spriteId"].Offset);
        Assert.Equal((36, 4), (objectEvent["mapId"].Offset, objectEvent["mapId"].Size)); // one 32-bit MapId
        Assert.Equal(5, Layout.Struct("PlayerAvatar")["objectEventId"].Offset);
        Assert.Equal(0, Layout.Struct("SaveBlock1")["pos"].Offset);
        Assert.Equal(29, Layout.Struct("MapHeader")["mapType"].Offset);
        Assert.Equal(0x10, Layout.Struct("ObjectEventGraphicsInfo")["oam"].Offset);
        Assert.Equal("OamData", Layout.Struct("ObjectEventGraphicsInfo")["oam"].StructName);
        Assert.Equal(76, Layout.Struct("Sprite").Size);
        Assert.Equal(0x2E, Layout.Struct("Sprite")["data"].Offset);
        Assert.Equal([8], Layout.Struct("Sprite")["data"].Dimensions);
        Assert.True(Layout.Struct("Sprite")["data"].Element!.IsSigned);
        AssertBits(Layout.Struct("OamData")["size"], 3, 1, 6, 2);
        AssertBits(Layout.Struct("Main")["inBattle"], 0x439, 1, 1, 1);
        Assert.Equal(4, Layout.Struct("Main")["callback2"].Offset);
        Assert.Equal(16, Layout.Constant("OBJECT_EVENTS_COUNT"));
        Assert.Equal(7, Layout.Constant("MAP_OFFSET"));
        Assert.Equal(2, Layout.Constant("ST_OAM_SIZE_2"));
        Assert.Equal(1L << 13, Layout.Constant("OBJ_EVENT_MON_SHINY"));
        Assert.Equal(1L << 12, Layout.Constant("OBJ_EVENT_MON_FEMALE"));
        Assert.Equal((long)~(7u << 12), Layout.Constant("OBJ_EVENT_MON_SPECIES_MASK"));
        // OW_FOLLOWERS_ENABLED is no compiled constant in build 46: the game reads it through ADMG_GetConfig
        Assert.False(Layout.Descriptor.TryGetNamedValue("OW_FOLLOWERS_ENABLED", out _));
        Assert.True(Layout.Descriptor.TryGetNamedValue("CONFIG_OW_FOLLOWERS_ENABLED", out long followersTag) && followersTag == 0x116B);
        Assert.Equal(0xFE, Layout.Ids.ObjectEventIds["OBJ_EVENT_ID_FOLLOWER"]);
        Assert.Equal(0x51, Layout.Ids.MovementTypes["MOVEMENT_TYPE_FOLLOW_PLAYER"]);
        Assert.Equal(0x0E, Layout.Ids.Flags["FLAG_TEMP_HIDE_FOLLOWER"]);
        Assert.Equal(8, Layout.Ids.MapTypes["MAP_TYPE_INDOOR"]);

        static void AssertBits(FieldLayout field, int offset, int size, int shift, int bits)
        {
            Assert.True(field.IsBitField, field.Name);
            Assert.Equal((offset, size, shift, bits), (field.Offset, field.Size, field.BitShift, field.BitCount));
        }
    }

    [Fact]
    public void LayoutAgreesWithTheIndependentlyGeneratedStateLayout()
    {
        var state = Layout.StateLayout!;
        Assert.NotNull(state);
        Assert.Equal(Layout.Identity.GameId, state.GameId);
        Assert.Equal(Layout.Identity.RomSha1, state.RomSha1);
        Assert.Equal(Layout.Identity.ElfSha256, state.ElfSha256);
        (string State, int Sdk)[] pairs =
        [
            ("main_callback2", Layout.Struct("Main")["callback2"].Offset),
            ("sb1", Layout.Struct("SaveBlock1").Size),
            ("sb1_pos", Layout.Struct("SaveBlock1")["pos"].Offset),
            ("sb1_location", Layout.Struct("SaveBlock1")["location"].Offset),
            ("sb1_playerPartyCount", Layout.Struct("SaveBlock1")["playerPartyCount"].Offset),
            ("sb1_playerParty", Layout.Struct("SaveBlock1")["playerParty"].Offset),
            ("sb1_flags", Layout.Struct("SaveBlock1")["flags"].Offset),
            ("sb1_vars", Layout.Struct("SaveBlock1")["vars"].Offset),
            ("sb1_money", Layout.Struct("SaveBlock1")["money"].Offset),
            ("pokemon", Layout.Struct("Pokemon").Size),
            ("boxPokemon", Layout.Struct("BoxPokemon").Size),
            ("box_secure", Layout.Struct("BoxPokemon")["secure"].Offset),
            ("box_otName", Layout.Struct("BoxPokemon")["otName"].Offset),
            ("mon_status", Layout.Struct("Pokemon")["status"].Offset),
            ("mon_level", Layout.Struct("Pokemon")["level"].Offset),
            ("mon_hp", Layout.Struct("Pokemon")["hp"].Offset),
            ("mon_maxHP", Layout.Struct("Pokemon")["maxHP"].Offset),
            ("speciesInfo", Layout.Struct("SpeciesInfo").Size),
            ("si_types", Layout.Struct("SpeciesInfo")["types"].Offset),
            ("si_levelUpLearnset", Layout.Struct("SpeciesInfo")["levelUpLearnset"].Offset),
            ("moveInfo", Layout.Struct("MoveInfo").Size),
            ("itemInfo", Layout.Struct("ItemInfo").Size),
            ("natureInfo", Layout.Struct("NatureInfo").Size),
            ("levelUpMove", Layout.Struct("LevelUpMove").Size),
            ("warpData", Layout.Struct("WarpData").Size),
            ("warp_x", Layout.Struct("WarpData")["x"].Offset),
            ("coords16", Layout.Struct("Coords16").Size),
            ("substructBytes", (int)Layout.Constant("NUM_SUBSTRUCT_BYTES")),
            ("partySize", (int)Layout.Constant("PARTY_SIZE")),
            ("inBoxCount", (int)Layout.Constant("IN_BOX_COUNT")),
            ("totalBoxes", (int)Layout.Constant("TOTAL_BOXES_COUNT")),
            ("numFlagBytes", (int)Layout.Constant("NUM_FLAG_BYTES")),
            ("varsCount", (int)Layout.Constant("VARS_COUNT")),
            ("varsStart", (int)Layout.Constant("VARS_START")),
            ("specialFlagsStart", (int)Layout.Constant("SPECIAL_FLAGS_START")),
            ("levelUpMoveEnd", unchecked((int)Layout.Constant("LEVEL_UP_MOVE_END"))),   // 0xFFFFFFFF in build 46: -1 in the state layout
            ("maxLevel", (int)Layout.Constant("MAX_LEVEL")),
            ("numNatures", (int)Layout.Constant("NUM_NATURES")),
            ("numAbilitySlots", (int)Layout.Constant("NUM_ABILITY_SLOTS")),
            ("playerNameLength", (int)Layout.Constant("PLAYER_NAME_LENGTH")),
            ("pokemonNameLength", (int)Layout.Constant("POKEMON_NAME_LENGTH")),
        ];
        Assert.All(pairs, p => Assert.Equal((p.State, unchecked((int)state.Unsigned(p.State))), (p.State, p.Sdk)));   // Unsigned: 32-bit sentinels

        var species = Layout.Struct("PokemonSubstruct0")["species"];
        var bits = state.Bits("bf0_species");
        // Build 46's species is a whole u32, which the state layout records as a 32-bit field
        Assert.Equal((bits.Offset, bits.Width, bits.Shift, bits.Bits), (species.Offset, species.Size, species.BitShift, species.IsBitField ? species.BitCount : species.Size * 8));

        // Every flag and var name both layouts have has the same value (the SDK's tables also keep lowercase names)
        int shared = 0;
        foreach (var (table, names) in (IEnumerable<(ADMG101.GameState.NameTable, IdTable)>)[(state.Flags, Layout.Ids.Flags), (state.Vars, Layout.Ids.Vars)])
        {
            foreach (var (name, value) in names)
            {
                if (table.NameOf(value) is not null && Record.Exception(() => table.Resolve(name)) is null)
                {
                    Assert.Equal((name, value), (name, table.Resolve(name)));
                    shared++;
                }
            }
        }

        Assert.Equal(1876 + 358, shared);

        Assert.Equal(state.Species.Resolve("SPECIES_PIKACHU"), Layout.Ids.Species["SPECIES_PIKACHU"]);
        Assert.Equal(state.Moves.Resolve("MOVE_TACKLE"), Layout.Ids.Moves["MOVE_TACKLE"]);
        Assert.Equal(state.Items.Resolve("ITEM_POTION"), Layout.Ids.Items["ITEM_POTION"]);
        Assert.Equal((uint)state.Maps.Resolve("MAP_ROUTE101"), Layout.Ids.Maps["MAP_ROUTE101"].Value);
        Assert.Equal(state.Vars.Resolve("VAR_LITTLEROOT_INTRO_STATE"), Layout.Ids.Vars["VAR_LITTLEROOT_INTRO_STATE"]);
    }

    [Fact]
    public void TablesSayWhatEachSymbolHolds()
    {
        Assert.Equal("SpeciesInfo", Layout.Table("gSpeciesInfo").Element);
        Assert.Equal([(int)Layout.Constant("NUM_SPECIES") + 1], Layout.Table("gSpeciesInfo").Dimensions);
        Assert.Equal([3, (int)Layout.Constant("TRAINERS_COUNT")], Layout.Table("gTrainers").Dimensions);
        Assert.Equal("SaveBlock1", Layout.Table("gSaveBlock1Ptr").PointerTo);
        Assert.Equal(new Terminator("mapId", 0xFFFF), Layout.Table("gWildMonHeaders").Until);
        Assert.Equal([16], Layout.Table("gObjectEvents").Dimensions);
        Assert.Equal([65], Layout.Table("gSprites").Dimensions);
        Assert.Equal([4, 6], Layout.Table("gParties").Dimensions);
        Assert.Equal("partySize", Layout.Lists["Trainer.party"].CountField);
        Assert.Equal(new Terminator("move", 0xFFFFFFFF), Layout.Lists["SpeciesInfo.levelUpLearnset"].Until);   // enum Move is 32 bits
        Assert.Equal(new Terminator(null, 0xFFFFFFFF), Layout.Lists["SpeciesInfo.teachableLearnset"].Until);
        Assert.Equal(new Terminator("method", 0xFFFF), Layout.Lists["SpeciesInfo.evolutions"].Until);
    }

    [Fact]
    public void FlagAndVarRulesFollowTheGamesAccessors()
    {
        var flags = Layout.Flags;
        Assert.Equal("zero", flags.RegionOf(0)!.Kind);
        Assert.Equal(("temp", ClearedWhen.MapLoad), (flags.RegionOf(0x0E)!.Kind, flags.RegionOf(0x0E)!.Cleared));
        Assert.Equal("persistent", flags.RegionOf(0x20)!.Kind);
        Assert.True(flags.RegionOf(0x91F)!.IsSaved);
        Assert.Equal(("daily", ClearedWhen.Daily), (flags.RegionOf(0x920)!.Kind, flags.RegionOf(0x920)!.Cleared));
        // Build 46 keeps the Kanto flags natively, outside the GBA save (0x960-0x97F and 0xBC6 among them are refused), then the
        // feature-binding bank (0x1260-0x128A)
        Assert.Equal(("kantoNative", false), (flags.RegionOf(0x980)!.Kind, flags.RegionOf(0x980)!.IsSaved));
        Assert.Null(flags.RegionOf(0x960));
        Assert.Null(flags.RegionOf(0x0BC6));
        Assert.Equal(39, flags.Rejected.Count);
        Assert.Equal("featureBinding", flags.RegionOf(0x1285)!.Kind);
        Assert.Equal("featureBinding", flags.RegionOf(0x128A)!.Kind);
        Assert.Null(flags.RegionOf(0x128B));
        Assert.False(flags.IsValid(0x4080));
        Assert.True(flags.IsValid(0x4082));
        Assert.False(flags.IsValid(0x5000));
        Assert.Equal(320, flags.Free.Count);
        Assert.All(flags.Free, id => Assert.Equal("persistent", flags.RegionOf(id)!.Kind));
        Assert.Contains(0x020u, flags.Free);
        Assert.Contains("mod_save_capacity_allocation", flags.FreeCaution);

        var vars = Layout.Vars;
        Assert.Equal("temp", vars.RegionOf(0x4000)!.Kind);
        Assert.Equal("persistent", vars.RegionOf(0x4010)!.Kind);
        Assert.Null(vars.RegionOf(0x4100));                          // refused
        Assert.Equal("kantoNative", vars.RegionOf(0x4102)!.Kind);
        Assert.Equal("featureBinding", vars.RegionOf(0x41EB)!.Kind);
        Assert.Null(vars.RegionOf(0x41EC));
        Assert.Equal(18, vars.Rejected.Count);
        Assert.Equal("special", vars.RegionOf(0x8015)!.Kind);
        Assert.False(vars.IsValid(0x9000));
        Assert.False(vars.IsValid(0x3FFF));
        Assert.Equal(17, vars.Free.Count);
        Assert.Equal(0x4091u, vars.Free[0]);
        Assert.DoesNotContain(0x404Eu, vars.Free);   // also VAR_NATIONAL_DEX_FRLG
        Assert.DoesNotContain(0x40BBu, vars.Free);
    }

    [Fact]
    public void Build46sFlagRulesHaveTheAddedTrainersDefeatFlagsAndBuild39sFreeIdScan()
    {
        var r46 = SdkLayout.LoadEmbedded(Target.GameId);

        // FlagGet(u32): added trainers' defeat flags start at ADMG_ADDED_TRAINER_FLAGS_START, as many as the registry counts
        var region = r46.Flags.RegionOf(0x10000);
        Assert.NotNull(region);
        Assert.Equal(("addedTrainerDefeats", (uint)r46.Constant("ADMG_ADDED_TRAINER_FLAGS_START"), uint.MaxValue, false, ClearedWhen.Never),
            (region.Kind, region.First, region.Last, region.IsSaved, region.Cleared));
        Assert.Equal(new FlagVarCount("gADMG_RegistryCounts", "ADMG_RegistryCounts", "addedTrainers"), region.Count);
        Assert.Equal(4, r46.Struct("ADMG_RegistryCounts")["addedTrainers"].Size);
        Assert.Same(region, r46.Flags.RegionOf(uint.MaxValue));
        Assert.Null(r46.Flags.RegionOf(0xFFFF));
        Assert.Contains(r46.Descriptor.Durable, d => d.Section == "ADMG_SAVE_SECTION_EXTENDED_TRAINER_DEFEATS");
        Assert.Equal("u32", r46.Descriptor.Functions["FlagSet"].Parameters[0].Code);
        Assert.Equal("u16", r46.Descriptor.Functions["VarSet"].Parameters[0].Code);   // var ids stay 16 bits

        // The free ids are the build 39 scan, which free-ids.json applies to build 46 (ADMG-101's tools/sdk-layout/README.md)
        Assert.StartsWith("Build 39 scan", r46.Flags.FreeProvenance);
        Assert.Equal(r46.Flags.FreeProvenance, r46.Vars.FreeProvenance);
        Assert.Equal((320, 17), (r46.Flags.Free.Count, r46.Vars.Free.Count));
        Assert.DoesNotContain(0x71u, r46.Flags.Free);   // FLAG_UNUSED_RS_LEGENDARY_BATTLE_DONE: Cave of Origin's scripts use it
        Assert.All(r46.Flags.Free, id => Assert.Equal("persistent", r46.Flags.RegionOf(id)!.Kind));
    }

    [Fact]
    public void NameTablesAreTheCompilersValues()
    {
        var ids = Layout.Ids;
        Assert.Equal(1, ids.Species["SPECIES_BULBASAUR"]);
        Assert.Equal("SPECIES_BULBASAUR", ids.Species.NameOf(1));
        Assert.Equal(Layout.Constant("SPECIES_EGG"), ids.Species["SPECIES_EGG"]);
        Assert.Equal(1, ids.Moves["MOVE_POUND"]);
        Assert.Equal(0, ids.Natures["NATURE_HARDY"]);
        Assert.Equal(25, ids.Natures.Count);
        Assert.Equal((int)Layout.Constant("TRAINERS_COUNT"), ids.Trainers.Count);
        Assert.Equal(1, ids.Trainers["TRAINER_SAWYER_1"]);
        Assert.Equal(new MapId(0xFF, 0xFF), ids.Maps["MAP_UNDEFINED"]);
        Assert.Equal("MAP_PETALBURG_CITY", ids.Maps.NameOf(0, 0));
        Assert.Equal(0x20, ids.Flags["FLAG_UNUSED_0x020"]);
        Assert.Equal(0x404E, ids.Vars["VAR_UNUSED_0x404E"]);
        Assert.Equal(2302 + 504, ids.Flags.Count + ids.Vars.Count);
        Assert.Equal(21, ids.Types.Count);
        Assert.Throws<KeyNotFoundException>(() => ids.Species["SPECIES_MISSINGNO"]);
        Assert.False(ids.Items.TryGetValue("ITEM_NOT_IN_THIS_BUILD", out _));
    }

    [Fact]
    public void AMalformedLayoutIsRefused()
    {
        var root = JsonNode.Parse(File.ReadAllText(LayoutFile))!;
        root["structs"]!["Main"]!["fields"]![0]!["offset"] = 5000;
        using var bad = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString()));
        Assert.Throws<InvalidDataException>(() => SdkLayout.Parse(bad));

        root = JsonNode.Parse(File.ReadAllText(LayoutFile))!;
        root["formatVersion"] = 2;
        using var newer = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString()));
        Assert.Throws<InvalidDataException>(() => SdkLayout.Parse(newer));
    }
}
