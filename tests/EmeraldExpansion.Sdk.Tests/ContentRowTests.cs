using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Assets;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using LibRecomp.Mods;
using LibRecomp.Resources;
using ADMG101.ModApi.Content;
using ModKey = ADMG101.ModApi.ModKey;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The data options a mod reaches through the content registry: rows declared through <see cref="ExpansionGame.Content"/>,
/// composed as the platform composes them before the game starts, and read back through the SDK's tables and views. Each test
/// composes its own game (<see cref="ComposedContent"/>).
/// </summary>
public sealed class ContentRowTests
{
    private static ModKey Key(string text) => ModKey.Parse(text);

    [Fact]
    public void FusionsOfTwoModsShareThePartnerSlotsAndASpeciesTableHoldsBothModsRows()
    {
        GameForms.ResetFusions();
        Relocations.Reset();
        const string fixture = "fusions-across-mods";
        string[] functions = ["GetFormChangeTargetSpecies", "GetFormChangeTargetSpeciesBoxMon", "TryFormChange", "TryBoxMonFormChange", "GetBoxedMonPtr",
            "GetBattleFormChangeTargetSpecies", "FormChangeTimeUpdate", "UpdateDaysPassedSinceFormChange", "UpdateFollowingPokemon",
            "ADMG_ItemFormChangeMoves", "ADMG_GetFusionTable", "DeleteMove"];
        var layout = EmeraldExpansion.Sdk.Layout.SdkLayout.From(TestDescriptors.Edited(root => FixtureFunctionAliases.Add(root, fixture, functions)));
        const uint pointers = 0x02026000;   // gFusionTablePointers, all empty: the species have no base rows
        for (uint i = 0; i < 0x1000; i++) Memory.Write8(pointers + i, 0);
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(
            [("gMain", 0x03001000u), ("gPokemonStoragePtr", 0x02025F00u), ("gFusionTablePointers", pointers)],
            functions.Select((name, i) => (FixtureFunctionAliases.Prefix(fixture) + name, 0x0819A000u + (uint)(16 * i), "ctx.R0 = 0;"))));
        int firstSlot = 0, secondSlot = 0;
        string? clash = null;
        ExpansionGame? first = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod =>
            {
                first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
                firstSlot = first.Forms.DefineFusion(new(ContentRef.Of(1), ContentRef.Of(10), ContentRef.Of(11), ContentRef.Of(12)));
            },
            mod =>
            {
                var second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
                clash = Assert.Throws<InvalidOperationException>(() => second.Forms.DefineFusion(
                    new(ContentRef.Of(2), ContentRef.Of(10), ContentRef.Of(20), ContentRef.Of(21), PartnerSlot: firstSlot))).Message;
                secondSlot = second.Forms.DefineFusion(new(ContentRef.Of(2), ContentRef.Of(10), ContentRef.Of(20), ContentRef.Of(21)));
            });
        Assert.Empty(session.Errors);
        Assert.Contains(session[0].Manifest.Id, clash);   // the slot's owner is named
        Assert.NotEqual(firstSlot, secondSlot);

        // Species 10 is in both mods' fusions: one table, the first mod's row then the second's, then the terminator
        uint table = 0;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => table = first!.Functions.Call(context, "ADMG_GetFusionTable", 10).Value);
        var fusion = layout.Struct("Fusion");
        uint Slot(int row) => Memory.Read16(table + (uint)(row * fusion.Size) + (uint)fusion["fusionStorageIndex"].Offset);
        Assert.NotEqual(0u, table);
        Assert.Equal(((uint)firstSlot, (uint)secondSlot), (Slot(0), Slot(1)));
        Assert.True(layout.Descriptor.TryGetNamedValue("FUSION_TERMINATOR", out long terminator));
        Assert.Equal((uint)terminator, Slot(2));
    }

    [Fact]
    public void MovePatchesChangeFlagsAdditionalEffectsAndContestData()
    {
        using var content = new ComposedContent();
        content.Base("gMovesInfo", 1, r => r.Set("power", 40).Set("makesContact", 1).Set("contestEffect", 1));

        content.Game.Content.Patch(ExpansionContent.Moves, ContentRef.Base("MOVE_POUND"), r => r
            .Set("soundMove", 1).Set("makesContact", 0)
            .SetList("additionalEffects", [e => e.Set("moveEffect", 5).Set("chance", 30), e => e.Set("moveEffect", 7).Set("self", 1)])
            .Set("contestEffect", 3).Set("contestCategory", 2).Set("contestComboStarterId", 4).Set("contestComboMoves", 9, index: 1));
        content.Compose();

        var pound = content.Game.Moves.WithComposedContent()["MOVE_POUND"];
        Assert.Equal(40, pound.Power); // a member the patch leaves alone keeps the base value
        Assert.True(pound.View.SoundMove);
        Assert.False(pound.MakesContact);

        // The list is placed with numAdditionalEffects set to its length
        Assert.Equal(2, pound.AdditionalEffectCount);
        uint effects = pound.View.AdditionalEffects;
        int stride = content.Descriptor.Struct("AdditionalEffect").Size;
        Assert.Equal((5L, 30L, 0L), (content.Read("AdditionalEffect", effects, "moveEffect"), content.Read("AdditionalEffect", effects, "chance"), content.Read("AdditionalEffect", effects, "self")));
        Assert.Equal((7L, 1L), (content.Read("AdditionalEffect", effects + (uint)stride, "moveEffect"), content.Read("AdditionalEffect", effects + (uint)stride, "self")));

        // Contest data: the contest effect, category, combo starter and combo list the contest code reads
        Assert.Equal((3, 2, 4), ((int)pound.View.ContestEffect, (int)pound.View.ContestCategory, (int)pound.View.ContestComboStarterId));
        Assert.Equal((0, 9), ((int)pound.View.ContestComboMoves(0), (int)pound.View.ContestComboMoves(1)));
    }

    [Fact]
    public void MoveAndSpeciesMembersRefuseValuesTheirBitsCannotHold()
    {
        using var content = new ComposedContent();
        var move = new RowWriter(content.Descriptor.Struct("MoveInfo"), new byte[content.Descriptor.Struct("MoveInfo").Size], new NoPlacement(content));
        var species = new RowWriter(content.Descriptor.Struct("SpeciesInfo"), new byte[content.Descriptor.Struct("SpeciesInfo").Size], new NoPlacement(content));

        Assert.Throws<ArgumentOutOfRangeException>(() => move.Set("soundMove", 2));            // 1 bit
        Assert.Throws<ArgumentOutOfRangeException>(() => move.Set("contestComboMoves", 1, index: 17));
        Assert.Throws<ArgumentOutOfRangeException>(() => species.Set("evYield_Speed", 4));     // 2 bits
        Assert.Throws<ArgumentOutOfRangeException>(() => species.Set("perfectIVCount", 8));    // 3 bits
        Assert.Throws<ArgumentOutOfRangeException>(() => species.Set("isFrontierBanned", 2));  // 1 bit
        Assert.Throws<ArgumentOutOfRangeException>(() => species.Set("eggGroups", 1, index: 2));
    }

    [Fact]
    public void TheTypeChartReadsAnAddedTypeOnceTheContentIsComposed()
    {
        using var content = new ComposedContent();
        int fire = content.Game.Ids.Types["TYPE_FIRE"];
        var shadow = content.Game.Content.Add(ExpansionContent.Types, "shadow", _ => { });
        content.Game.Content.SetPair(ExpansionContent.Types, ContentRef.Added(shadow), ContentRef.Base("TYPE_FIRE"), 2 * ExpansionContent.NormalEffectiveness);
        content.Game.Content.SetPair(ExpansionContent.Types, ContentRef.Base("TYPE_FIRE"), ContentRef.Base("TYPE_FIRE"), ExpansionContent.NormalEffectiveness / 2);
        Assert.Equal(0.0, content.Game.TypeEffectiveness(fire, fire));   // read before composing: the build's own (zeroed) chart

        content.Compose();

        int added = checked((int)content.Added(ExpansionContent.Types, shadow));
        Assert.Equal(2.0, content.Game.TypeEffectiveness(added, fire));
        Assert.Equal(0.5, content.Game.TypeEffectiveness(fire, fire));
        Assert.Equal(1.0, content.Game.TypeEffectiveness(fire, added));   // a pair nothing set: the default
    }

    [Fact]
    public void SpeciesPatchesSetEggGroupsEffortYieldFacilityBansAndPerfectIvs()
    {
        using var content = new ComposedContent();
        uint eevee = (uint)content.Game.Ids.Species["SPECIES_EEVEE"];
        content.Base("gSpeciesInfo", eevee, r => r.Set("baseHP", 55).Set("eggGroups", 5, index: 0).Set("eggGroups", 5, index: 1).Set("evYield_SpDefense", 1));

        content.Game.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_EEVEE"), r => r
            .Set("eggGroups", 6, index: 1)
            .Set("evYield_Speed", 2)
            .Set("isFrontierBanned", 1).Set("isSkyBattleBanned", 1)
            .Set("perfectIVCount", 3));
        content.Compose();

        var species = content.Game.Species.WithComposedContent()[(int)eevee];
        Assert.Equal(55, species.BaseHP);
        Assert.Equal((5, 6), ((int)species.View.EggGroups(0), (int)species.View.EggGroups(1)));
        Assert.Equal((2, 1), ((int)species.View.EvYieldSpeed, (int)species.View.EvYieldSpDefense));
        Assert.Equal((1, 1), ((int)species.View.IsFrontierBanned, (int)species.View.IsSkyBattleBanned));
        Assert.Equal(3, species.View.PerfectIVCount);
    }

    [Fact]
    public void AnAddedSpeciesStartsFromItsTemplateWithItsOwnNameDexNumberAndNoCopiedForms()
    {
        using var content = new ComposedContent();
        uint eevee = (uint)content.Game.Ids.Species["SPECIES_EEVEE"];
        int overworld = content.Descriptor.Struct("SpeciesInfo")["overworldData"].Offset;
        content.Base("gSpeciesInfo", eevee, r => r.Set("baseHP", 55).Set("natDexNum", 133).SetText("speciesName", "EEVEE")
            .SetPointer("formSpeciesIdTable", 0x09000100).SetPointer("formChangeTable", 0x09000200).SetPointer("evolutions", 0x09000300));
        Guest.Bytes(content.RowAddress("gSpeciesInfo", eevee) + (uint)overworld, [0x34, 0x12, 0x78, 0x56]); // overworldData.tileTag, paletteTag

        var mod = content.Game.Content;
        var dex = mod.Add(ExpansionContent.NationalDex, "glimmerfox");
        var key = mod.Add(ExpansionContent.Species, "glimmerfox", r => r
            .CopyFrom("SPECIES_EEVEE")
            .SetPointer("formSpeciesIdTable", 0).SetPointer("formChangeTable", 0).SetPointer("evolutions", 0)
            .SetText("speciesName", "GLIMMERFOX")
            .Set("natDexNum", ContentRef.Added(dex)));
        content.Compose();

        uint id = content.Added(ExpansionContent.Species, key);
        Assert.Equal((uint)content.Descriptor.Constant("FIRST_ADDED_SPECIES"), id);
        Assert.Equal((uint)content.Descriptor.Constant("FIRST_ADDED_NATIONAL_DEX"), content.Added(ExpansionContent.NationalDex, dex));
        var species = content.Game.Species.WithComposedContent()[(int)id];
        Assert.Equal("GLIMMERFOX", species.Name);
        Assert.Equal(55, species.BaseHP);
        Assert.Equal((int)content.Added(ExpansionContent.NationalDex, dex), species.NatDexNum);
        Assert.Equal((0u, 0u, 0u), (species.View.FormSpeciesIdTable, species.View.FormChangeTable, species.View.Evolutions));

        // The map art comes with the copy: the compiled-in overworld record of the template
        Assert.Equal(species.Address + (uint)overworld, species.View.OverworldData.Address);
        Assert.Equal((0x1234, 0x5678), ((int)Memory.Read16(species.View.OverworldData.Address), (int)Memory.Read16(species.View.OverworldData.Address + 2)));
        Assert.Equal(133, content.Game.Species.WithComposedContent()[(int)eevee].NatDexNum); // the template is unchanged
    }

    [Fact]
    public void TeachableAndEggMoveListsAreGeneratedValidatedAndWrittenWithTheirEndMarker()
    {
        using var content = new ComposedContent();
        var ids = content.Game.Ids;

        // The mod's import, checked before anything is declared
        var imported = new Dictionary<string, IEnumerable<string>>
        {
            ["SPECIES_EEVEE"] = ["MOVE_TACKLE", "MOVE_EMBER", "MOVE_ROCK_TOMB"],
            ["SPECIES_GEODUDE"] = ["MOVE_ROCK_TOMB"],
        };
        Assert.Empty(CompatibilityImport.Validate(imported, ids));
        var problems = CompatibilityImport.Validate(new Dictionary<string, IEnumerable<string>>
        {
            ["SPECIES_EEVEE"] = ["MOVE_TACKLE", "MOVE_NOT_A_MOVE"],
            ["SPECIES_NOT_A_SPECIES"] = [],
        }, ids);
        Assert.Equal(["SPECIES_EEVEE: the build has no move MOVE_NOT_A_MOVE.", "SPECIES_NOT_A_SPECIES: the build has no species of that name."], problems);

        // The mod teaches Rock Tomb and Ember: each species gets the ones it is compatible with, in the mod's order
        var learnsets = Learnsets.Generate(imported, ["MOVE_ROCK_TOMB", "MOVE_EMBER", "MOVE_ROCK_TOMB"]);
        Assert.Equal(["MOVE_ROCK_TOMB", "MOVE_EMBER"], learnsets["SPECIES_EEVEE"]);
        Assert.Equal(["MOVE_ROCK_TOMB"], learnsets["SPECIES_GEODUDE"]);

        foreach (var (species, moves) in learnsets)
        {
            content.Game.Content.Patch(ExpansionContent.Species, ContentRef.Base(species), r => r
                .SetScalarList("teachableLearnset", moves.Select(name => (long)ids.Moves[name])));
        }

        // An egg move, and the pre-evolution's move folded into the teachable list as upstream does at build time
        content.Game.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_NOSEPASS"), r => r
            .SetScalarList("eggMoveLearnset", [ids.Moves["MOVE_TACKLE"]])
            .SetScalarList("teachableLearnset", [ids.Moves["MOVE_ROCK_TOMB"], ids.Moves["MOVE_TACKLE"]]));
        content.Compose();

        var table = content.Game.Species.WithComposedContent();
        Assert.Equal([317u, 52u], ComposedContent.List32(table["SPECIES_EEVEE"].View.TeachableLearnset));
        Assert.Equal([317u], ComposedContent.List32(table["SPECIES_GEODUDE"].View.TeachableLearnset));
        Assert.Equal([33u], ComposedContent.List32(table["SPECIES_NOSEPASS"].View.EggMoveLearnset));
        Assert.Equal([317u, 33u], ComposedContent.List32(table["SPECIES_NOSEPASS"].View.TeachableLearnset));
    }

    [Fact]
    public void TheMoveListEndMarkerIsNotAMove()
    {
        using var content = new ComposedContent();
        var species = new RowWriter(content.Descriptor.Struct("SpeciesInfo"), new byte[content.Descriptor.Struct("SpeciesInfo").Size], new NoPlacement(content));
        Assert.Throws<ArgumentException>(() => species.SetScalarList("teachableLearnset", [uint.MaxValue]));
        Assert.Throws<ArgumentOutOfRangeException>(() => species.SetScalarList("eggMoveLearnset", [-1]));
    }

    [Fact]
    public void OrdinaryTmsBecomeReusableAndAHeldEvolutionItemIsUsedFromTheBagLikeAStone()
    {
        using var content = new ComposedContent();
        var ids = content.Game.Ids;
        uint stone = (uint)ids.Items["ITEM_FIRE_STONE"], scale = (uint)ids.Items["ITEM_DRAGON_SCALE"];
        const uint StoneFieldUse = 0x080A1235; // ItemUseOutOfBattle_EvolutionStone, Thumb
        content.Base("gItemsInfo", stone, r => r.Set("type", 1).SetPointer("fieldUseFunc", StoneFieldUse).Set("importance", 0));
        content.Base("gItemsInfo", scale, r => r.Set("type", 4).Set("price", 2100));
        var tms = ids.Items.Where(e => e.Key.StartsWith("ITEM_TM", StringComparison.Ordinal)).Select(e => e.Value).Distinct().ToList();
        Assert.Contains(ids.Items["ITEM_TM_FOCUS_PUNCH"], tms);

        var template = content.Game.Items[(int)stone];
        foreach (int tm in tms)
        {
            content.Game.Content.Patch(ExpansionContent.Items, ContentRef.Of((uint)tm), r => r.Set("importance", 1));
        }

        content.Game.Content.Patch(ExpansionContent.Items, ContentRef.Base("ITEM_DRAGON_SCALE"), r => r.UseFromBagLike(template));
        content.Compose();

        var items = content.Game.Items.WithComposedContent();
        Assert.All(tms, tm => Assert.Equal(1, items[tm].Importance));
        Assert.Equal(0, items["ITEM_HM_CUT"].Importance); // HMs are not changed
        // The held item now routes to the stone's field function, whose native code checks eligibility and consumes it
        Assert.Equal((StoneFieldUse, 1), (items[(int)scale].View.FieldUseFunc, items[(int)scale].Type));
        Assert.Equal(2100u, items[(int)scale].Price);
    }

    [Fact]
    public void TablesAreRebuiltFromTheBaseRowsEachSessionSoADisabledModLeavesNothingBehind()
    {
        uint tm = 0;
        using (var withMod = new ComposedContent())
        {
            tm = (uint)withMod.Game.Ids.Items["ITEM_TM_FOCUS_PUNCH"];
            withMod.Game.Content.Patch(ExpansionContent.Items, ContentRef.Of(tm), r => r.Set("importance", 1));
            withMod.Compose();
            Assert.Equal(1, withMod.Game.Items.WithComposedContent()[(int)tm].Importance);
        }

        // The next session without the mod: nothing declares a change, so the base table is used as the cartridge has it
        using var withoutMod = new ComposedContent();
        withoutMod.Compose();
        Assert.Equal(withoutMod.RowAddress("gItemsInfo", 0), Relocations.OriginalOf("gItemsInfo").Address);
        Assert.Equal(0, withoutMod.Game.Items.WithComposedContent()[(int)tm].Importance);
    }

    [Fact]
    public void TrainerClassBallsAndAddedTrainerPicturesWithTheirOwnFrontAndBackSprites()
    {
        using var content = new ComposedContent();
        var mod = TestMods.A;
        Assert.True(content.Descriptor.TryGetNamedValue("TRAINER_CLASS_LEADER", out long leaderId));
        Assert.True(content.Descriptor.TryGetNamedValue("TRAINER_PIC_LEADER_ROXANNE", out long roxanneId));
        uint leader = (uint)leaderId, roxanne = (uint)roxanneId;
        content.Base("gTrainerClasses", leader, r => r.Set("money", 25).Set("ball", 0));

        // Roxanne's picture records: a front record with an LZ77 picture, a back record with two raw 4bpp frames
        const uint FrontRecord = 0x09700000, BackRecord = 0x09700100, FrontImage = 0x09700200, BackImage = 0x09702000, Palettes = 0x09704000;
        var front = content.Descriptor.Struct("TrainerFrontPicInfo");
        var back = content.Descriptor.Struct("TrainerBackPicInfo");
        var frame = content.Descriptor.Struct("SpriteFrameImage");
        byte[] tiles = [.. Enumerable.Range(0, 2048).Select(i => (byte)i)];
        Guest.Bytes(FrontImage, GbaGraphics.CompressLz77(tiles));
        Guest.U32(FrontRecord + (uint)front["imageData"].Offset, FrontImage);
        Guest.U32(FrontRecord + (uint)front["paletteData"].Offset, Palettes);
        Guest.U32(FrontRecord + (uint)front["animation"].Offset, 0x08123456);
        Guest.U32(BackRecord + (uint)back["image"].Offset + (uint)frame["data"].Offset, BackImage);
        Guest.U16(BackRecord + (uint)back["image"].Offset + (uint)frame["size"].Offset, 0x800);
        Guest.U32(BackRecord + (uint)back["paletteData"].Offset, Palettes);
        Guest.U32(BackRecord + (uint)back["animation"].Offset, 0x08654321);
        content.Base("gTrainerPicInfo", roxanne, r => r.SetPointer("frontPic", FrontRecord).SetPointer("backPic", BackRecord));

        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:pic-front"), GbaFormats.Tiles4bpp, () => new byte[2048]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:pic-back"), GbaFormats.Tiles4bpp, () => [.. Enumerable.Repeat((byte)0x11, 0x800)]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:pic-back-small"), GbaFormats.Tiles4bpp, () => new byte[0x400]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:pic-palette"), GbaFormats.Palette, () => [.. Enumerable.Repeat((byte)0x22, 32)]);

        content.Game.Content.Patch(ExpansionContent.TrainerClasses, ContentRef.Base("TRAINER_CLASS_LEADER"), r => r.Set("ball", 2));
        var pic = content.Game.Content.Add(ExpansionContent.TrainerPics, "rival", r => r
            .CopyFrom("TRAINER_PIC_LEADER_ROXANNE")
            .TrainerFront(Key("sdk-test-a:pic-front"), Key("sdk-test-a:pic-palette"))
            .TrainerBack(Key("sdk-test-a:pic-back"), Key("sdk-test-a:pic-palette")));
        content.Compose();

        uint classRow = content.RowAddress("gTrainerClasses", leader);
        Assert.Equal((2L, 25L), (content.Read("TrainerClass", classRow, "ball"), content.Read("TrainerClass", classRow, "money")));

        uint added = content.RowAddress("gTrainerPicInfo", content.Added(ExpansionContent.TrainerPics, pic));
        uint frontRecord = Memory.Read32(added + (uint)content.Descriptor.Struct("TrainerPicInfo")["frontPic"].Offset);
        uint backRecord = Memory.Read32(added + (uint)content.Descriptor.Struct("TrainerPicInfo")["backPic"].Offset);
        Assert.True(NativeMemory.InRange(frontRecord) && NativeMemory.InRange(backRecord));
        Assert.Equal(0x08123456u, Memory.Read32(frontRecord + (uint)front["animation"].Offset));   // kept from the copied record
        Assert.Equal(0x08654321u, Memory.Read32(backRecord + (uint)back["animation"].Offset));
        Assert.Equal(0x800, Memory.Read16(backRecord + (uint)back["image"].Offset + (uint)frame["size"].Offset));
        uint backTiles = Memory.Read32(backRecord + (uint)back["image"].Offset + (uint)frame["data"].Offset);
        Assert.True(Memory.TryGetSpan(backTiles, 0x800, out var placed));
        Assert.All(placed.ToArray(), b => Assert.Equal(0x11, b));                                 // raw, as the game copies it
        Assert.Equal(0x2222, Memory.Read16(Memory.Read32(backRecord + (uint)back["paletteData"].Offset)));
        Assert.True(Memory.TryGetSpan(Memory.Read32(frontRecord + (uint)front["imageData"].Offset), 4, out var header));
        Assert.Equal(2048, GbaGraphics.Lz77Size(header));
        Assert.Equal(FrontRecord, Memory.Read32(content.RowAddress("gTrainerPicInfo", roxanne)));  // Roxanne keeps hers

        // A back sprite of another size is refused with the size the game copies
        var row = new RowWriter(content.Descriptor.Struct("TrainerPicInfo"), new byte[8], new NoPlacement(content));
        row.SetPointer("backPic", BackRecord);
        Assert.Contains("2048 bytes", Assert.Throws<InvalidOperationException>(() => row.TrainerBack(Key("sdk-test-a:pic-back-small"), Key("sdk-test-a:pic-palette"))).Message);
        Assert.Contains("copy the row", Assert.Throws<InvalidOperationException>(() =>
            new RowWriter(content.Descriptor.Struct("TrainerPicInfo"), new byte[8], new NoPlacement(content)).TrainerBack(Key("sdk-test-a:pic-back"), Key("sdk-test-a:pic-palette"))).Message);
    }

    [Fact]
    public void MapPalettesForGenderAndShinyAreSixteenColoursEach()
    {
        using var content = new ComposedContent();
        var mod = TestMods.A;
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:ow-normal"), GbaFormats.Palette, () => [.. Enumerable.Repeat((byte)1, 32)]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:ow-shiny"), GbaFormats.Palette, () => [.. Enumerable.Repeat((byte)2, 32)]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:ow-female"), GbaFormats.Palette, () => [.. Enumerable.Repeat((byte)3, 32)]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:ow-wide"), GbaFormats.Palette, () => new byte[512]);
        uint eevee = (uint)content.Game.Ids.Species["SPECIES_EEVEE"];
        content.Base("gSpeciesInfo", eevee, r => r.SetPointer("overworldShinyPaletteFemale", 0x09001000));

        content.Game.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_EEVEE"), r => r
            .OverworldPalettes(Key("sdk-test-a:ow-normal"), shiny: Key("sdk-test-a:ow-shiny"), female: Key("sdk-test-a:ow-female")));
        content.Compose();

        var species = content.Game.Species.WithComposedContent()[(int)eevee];
        Assert.Equal(0x0101, Memory.Read16(species.View.OverworldPalette));
        Assert.Equal(0x0202, Memory.Read16(species.View.OverworldShinyPalette));
        Assert.Equal(0x0303, Memory.Read16(species.View.OverworldPaletteFemale));
        Assert.Equal(0x09001000u, species.View.OverworldShinyPaletteFemale); // not given: kept

        var row = new RowWriter(content.Descriptor.Struct("SpeciesInfo"), new byte[content.Descriptor.Struct("SpeciesInfo").Size], new NoPlacement(content));
        Assert.Contains("has 16", Assert.Throws<InvalidOperationException>(() => row.OverworldPalettes(Key("sdk-test-a:ow-wide"))).Message);
    }

    /// <summary>A row outside any registry: references resolve from the descriptor, data is placed in native memory.</summary>
    internal sealed class NoPlacement(ComposedContent content) : IRowContext
    {
        public ADMG101.ModApi.Descriptors.GameApiDescriptor Descriptor => content.Descriptor;

        public string ModId => "sdk-test-a";

        public uint Resolve(string kind, ContentRef reference) =>
            reference.Id ?? (content.Descriptor.TryGetNamedValue(reference.BaseName!, out long value) ? (uint)value : throw new KeyNotFoundException(reference.ToString()));

        public byte[] ReadRow(string kind, ContentRef row) => throw new NotSupportedException();

        public byte[] EncodeText(string text) => throw new NotSupportedException();

        public uint Place(ReadOnlySpan<byte> data, int alignment)
        {
            uint address = NativeMemory.Allocate(Math.Max(1, data.Length), "mod:sdk-test-a", alignment);
            NativeMemory.TryGetSpan(address, data.Length, out var span);
            data.CopyTo(span);
            return address;
        }
    }
}
