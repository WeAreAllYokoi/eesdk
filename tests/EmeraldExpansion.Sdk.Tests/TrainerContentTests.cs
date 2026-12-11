using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Data;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Trainer parties and AI options declared through the content registry (<see cref="ExpansionContent.Trainers"/>), composed over
/// build 46's descriptor and read back as the game reads <c>gTrainers</c>: the normal difficulty through
/// <see cref="ExpansionGame.Trainers"/>, the other difficulties at their rows.
/// </summary>
public sealed class TrainerContentTests
{
    private const string Roxanne = "TRAINER_ROXANNE_1";

    private const string Team = """
        Rocky (Nosepass) (F) @ Oran Berry
        Ability: Sturdy
        Level: 15
        Ball: 3
        Happiness: 255
        Shiny: Yes
        Dynamax Level: 7
        Gigantamax: Yes
        Tera Type: Fairy
        EVs: 252 HP / 4 Def / 252 Spe
        IVs: 0 Atk / 30 SpA
        Adamant Nature
        - Rock Tomb
        - Tackle

        Geodude
        - Rock Tomb
        """;

    [Fact]
    public void TheBuildHasEveryTrainerSlideKind() =>
        Assert.All(Enum.GetValues<TrainerSlideKind>(), kind =>
            Assert.True(FakeGame.Layout.Descriptor.TryGetNamedValue(GameTrainerSlides.ConstantName(kind), out _), GameTrainerSlides.ConstantName(kind)));

    [Fact]
    public void TwoModsSlidesForOneTrainerAreDecidedByPriorityThenByTheModThatLoadedLast()
    {
        LibRecomp.Relocations.Reset();
        const string fixture = "trainer-slides-across-mods";
        string[] functions = ["ADMG_GetRegisteredTrainerSlide", "FreeBattleResources"];
        var layout = EmeraldExpansion.Sdk.Layout.SdkLayout.From(TestDescriptors.Edited(root => FixtureFunctionAliases.Add(root, fixture, functions)));
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(
            [("gMain", 0x03001000u), ("gBattleMons", 0x02024000u), ("gCurrentMove", 0x02024400u), ("gBattlerAttacker", 0x02024404u)],
            functions.Select((name, i) => (FixtureFunctionAliases.Prefix(fixture) + name, 0x08199000u + (uint)(16 * i), "ctx.R0 = 0;"))));
        int asked = 0;
        ExpansionGame? first = null, second = null;
        using var session = ModSession.Load(LibRecomp.Mods.ModLoadFailurePolicy.StopGame,
            mod =>
            {
                first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
                first.TrainerSlides.Register(ContentRef.Of(5), TrainerSlideKind.BeforeFirstTurn, "FIRST");
                first.TrainerSlides.Register(ContentRef.Of(6), TrainerSlideKind.BeforeFirstTurn, "FIRST HIGH");
            },
            mod =>
            {
                second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
                second.TrainerSlides.Register(ContentRef.Of(5), TrainerSlideKind.BeforeFirstTurn, "SECOND");
                second.TrainerSlides.Register(ContentRef.Of(6), TrainerSlideKind.BeforeFirstTurn, "SECOND LOW");
                second.TrainerSlides.Register(ContentRef.Of(7), TrainerSlideKind.BeforeFirstTurn, "NEVER", when: _ => { asked++; return false; });
            });
        Assert.Empty(session.Errors);
        Assert.True(layout.Descriptor.TryGetNamedValue("TRAINER_SLIDE_BEFORE_FIRST_TURN", out long kind));
        var encoding = EmeraldExpansion.Sdk.Scripts.ScriptEncoding.For(layout);
        string? Slide(uint trainer)
        {
            uint address = 0;
            Threads.InContext(new LibRecomp.RecompContext { R13 = 0x03007E00 }, context =>
                address = first!.Functions.Call(context, "ADMG_GetRegisteredTrainerSlide", 0, trainer, (uint)kind, 1).Value);
            if (address == 0) return null;
            foreach (string text in new[] { "FIRST", "FIRST HIGH", "SECOND", "SECOND LOW", "NEVER" })
            {
                byte[] bytes = encoding.EncodeText(text);
                if (Enumerable.Range(0, bytes.Length).All(i => AGBModern.Memory.Read8(address + (uint)i) == bytes[i])) return text;
            }
            return "?";
        }

        // The first session mod is above the second: its lines win, though the second registered later
        Assert.Equal("FIRST", Slide(5));
        Assert.Equal("FIRST HIGH", Slide(6));
        Assert.Null(Slide(7));                  // the condition refuses: no slide, the game's own answer
        Assert.Equal(1, asked);                 // asked once, though both mods wrap the lookup

        // The player moves the second mod to the top: its lines win, with nothing loaded again
        LibRecomp.Mods.ModManager.SetIndex(session[1].Manifest.Id, 0);
        Assert.Equal("SECOND", Slide(5));
        Assert.Equal("SECOND LOW", Slide(6));
    }

    [Fact]
    public void TheTrainerTableFollowsTheBaseTableWhenAPatchMovesIt()
    {
        using var content = new ComposedContent();
        var trainers = content.Game.Trainers;   // made before composing, as a mod's Load can
        uint before = trainers.Address;
        content.Game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base(Roxanne), t => t.Set("trainerClass", 7));

        content.Compose();

        Assert.NotEqual(before, trainers.Address);
        Assert.Equal(7, trainers[Roxanne].TrainerClass);
    }

    [Fact]
    public void APatchedPartyCarriesEveryMemberOptionAndADifficultyPatchChangesOnlyItsRow()
    {
        using var content = new ComposedContent();
        uint roxanne = (uint)content.Game.Ids.Trainers[Roxanne];
        for (int difficulty = 0; difficulty < 3; difficulty++)
        {
            content.Base("gTrainers", roxanne, r => r.Set("aiFlags", (long)AiFlag.CheckBadMove).Set("items", "ITEM_POTION", index: 0, kind: ExpansionContent.Items), difficulty);
        }

        content.Game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base(Roxanne), t => t
            .WithAiFlags(AiFlag.TryToFaint | AiFlag.FirstBattle).WithAce()
            .SetList("party",
            [
                m => m.Set("species", "SPECIES_GEODUDE").Set("lvl", 12),
                m => m.Set("species", "SPECIES_NOSEPASS").Set("lvl", 15)
                    .SetText("nickname", "ROCKY")
                    .Set("moves", "MOVE_ROCK_TOMB", index: 0).Set("moves", "MOVE_TACKLE", index: 3)
                    .Set("ability", "ABILITY_STURDY")
                    .Set("ball", 3)
                    .Set("friendship", 255).Set("nature", "NATURE_ADAMANT")
                    .Set("gender", 2).Set("isShiny", 1)
                    .Set("dynamaxLevel", 10).Set("gigantamaxFactor", 1).Set("shouldUseDynamax", 1)
                    .Set("teraType", "TYPE_FAIRY")
                    .Set("heldItem", "ITEM_ORAN_BERRY"),
            ]));
        // Another mod gives the hard difficulty (copy 2) a Hyper Potion
        content.Registry.For("sdk-test-b").Patch(ExpansionContent.Trainers, ContentRef.Base(Roxanne), t => t.Set("items", "ITEM_HYPER_POTION", index: 0), copies: [2]);
        content.Compose();

        var ids = content.Game.Ids;
        var trainer = content.Game.Trainers[Roxanne];
        Assert.Equal(2, trainer.PartySize); // the list write set partySize
        Assert.Equal((ulong)(AiFlag.CheckBadMove | AiFlag.TryToFaint | AiFlag.AcePokemon | AiFlag.FirstBattle), trainer.AiFlags); // bit 63 included
        var nosepass = trainer.Party[1];
        Assert.Equal((ids.Species["SPECIES_NOSEPASS"], 15), (nosepass.Species, nosepass.Level));
        Assert.Equal("ROCKY", nosepass.Nickname);
        Assert.Null(trainer.Party[0].Nickname);
        Assert.Equal([ids.Moves["MOVE_ROCK_TOMB"], 0, 0, ids.Moves["MOVE_TACKLE"]], nosepass.Moves);
        Assert.Equal(ids.Abilities["ABILITY_STURDY"], nosepass.Ability);
        Assert.Equal(3, nosepass.Ball);
        Assert.Equal((255, ids.Natures["NATURE_ADAMANT"]), (nosepass.Friendship, nosepass.Nature));
        Assert.Equal((2, true), (nosepass.Gender, nosepass.IsShiny));
        Assert.Equal((10, true, 1), ((int)nosepass.View.DynamaxLevel, nosepass.View.GigantamaxFactor, (int)nosepass.View.ShouldUseDynamax));
        Assert.Equal(ids.Types["TYPE_FAIRY"], nosepass.TeraType);
        Assert.Equal(ids.Items["ITEM_ORAN_BERRY"], nosepass.HeldItem);

        // Every difficulty got the party; only the hard row got the Hyper Potion
        Assert.Equal(ids.Items["ITEM_POTION"], trainer.Items[0]);
        Assert.Equal((uint)ids.Items["ITEM_POTION"], new TrainerView(content.RowAddress("gTrainers", roxanne, copy: 0)).Items(0));
        Assert.Equal((uint)ids.Items["ITEM_HYPER_POTION"], new TrainerView(content.RowAddress("gTrainers", roxanne, copy: 2)).Items(0));
        Assert.Equal(2, new TrainerView(content.RowAddress("gTrainers", roxanne, copy: 0)).PartySize);
    }

    [Fact]
    public void ATeamWrittenAsShowdownTextBecomesAPartyWithTrainerprocsDefaults()
    {
        using var content = new ComposedContent();
        uint roxanne = (uint)content.Game.Ids.Trainers[Roxanne];
        content.Base("gTrainers", roxanne, r => r.SetText("trainerName", "ROXANNE").Set("partySize", 1), copy: 1); // the Normal row, which CopyFrom copies into Normal
        var team = TrainerTeams.FromShowdown(Team);
        Assert.Equal(2, team.Count);

        content.Game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base(Roxanne), t => t.SetList("party", team));
        var rival = content.Game.Content.Add(ExpansionContent.Trainers, "rival", t => t.CopyFrom(Roxanne).SetList("party", team));
        content.Compose();

        var ids = content.Game.Ids;
        var party = content.Game.Trainers[Roxanne].Party;
        var rocky = party[0];
        Assert.Equal((ids.Species["SPECIES_NOSEPASS"], "Rocky", 2), (rocky.Species, rocky.Nickname, rocky.Gender)); // the nickname as written
        Assert.Equal((ids.Items["ITEM_ORAN_BERRY"], ids.Abilities["ABILITY_STURDY"], 15, 3, 255), (rocky.HeldItem, rocky.Ability, rocky.Level, rocky.Ball, rocky.Friendship));
        Assert.Equal((true, 7, true), (rocky.IsShiny, (int)rocky.View.DynamaxLevel, rocky.View.GigantamaxFactor));
        Assert.Equal((ids.Types["TYPE_FAIRY"], ids.Natures["NATURE_ADAMANT"]), (rocky.TeraType, rocky.Nature));
        Assert.Equal([252, 0, 4, 0, 0, 252], rocky.Evs); // stored HP, Atk, Def, SpA, SpD, Spe
        Assert.Equal([31, 0, 31, 31, 30, 31], Enumerable.Range(0, 6).Select(rocky.Iv)); // unnamed IVs are 31
        Assert.Equal([ids.Moves["MOVE_ROCK_TOMB"], ids.Moves["MOVE_TACKLE"], 0, 0], rocky.Moves);

        // The defaults trainerproc writes: level 100, IVs 31, random gender, Hardy, MAX_DYNAMAX_LEVEL, no EVs
        var geodude = party[1];
        Assert.Equal((100, 3, ids.Natures["NATURE_HARDY"], 10), (geodude.Level, geodude.Gender, geodude.Nature, (int)geodude.View.DynamaxLevel));
        Assert.All(Enumerable.Range(0, 6), stat => Assert.Equal(31, geodude.Iv(stat)));
        Assert.Null(geodude.Evs);
        Assert.Null(geodude.Nickname);

        // The added trainer copied Roxanne's row and has the team, in its own row of the added trainers' table
        uint id = content.Added(ExpansionContent.Trainers, rival);
        Assert.Equal((uint)content.Descriptor.Constant("FIRST_ADDED_TRAINER"), id);
        var added = new TrainerView(content.RowAddress("gADMG_AddedTrainers", id, copy: 1));
        Assert.Equal(2, added.PartySize);
        Assert.Equal((uint)ids.Species["SPECIES_GEODUDE"], new TrainerMonView(added.Party + (uint)TrainerMonView.StructSize).Species);
        uint name = added.Address + (uint)content.Descriptor.Struct("Trainer")["trainerName"].Offset;
        Assert.Equal(Guest.Encoding.Encode("ROXANNE", 8, 7), Enumerable.Range(0, 8).Select(i => AGBModern.Memory.Read8(name + (uint)i)));
    }

    [Fact]
    public void TeamTextAndPartyValuesTheGameCannotHoldAreRefused()
    {
        Assert.Contains("Line 6", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("Geodude\n- A\n- B\n- C\n- D\n- E")).Message);
        Assert.Contains("invalid gender 'X'", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("Geodude (X)")).Message);
        Assert.Contains("\"4 Spd\"", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("Geodude\nEVs: 4 Spd")).Message);
        Assert.Contains("0 to 31", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("Geodude\nIVs: 32 HP")).Message);
        Assert.Contains("duplicate 'Level'", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("Geodude\nLevel: 5\nLevel: 6")).Message);
        Assert.Contains("'Tags'", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("Geodude\nTags: Lead")).Message);
        Assert.Contains("1 to 6", Assert.Throws<FormatException>(() => TrainerTeams.FromShowdown("\n\n")).Message);

        using (var content = new ComposedContent())
        {
            var member = new RowWriter(content.Descriptor.Struct("TrainerMon"), new byte[content.Descriptor.Struct("TrainerMon").Size], new ContentRowTests.NoPlacement(content));
            Assert.Throws<ArgumentOutOfRangeException>(() => member.Set("dynamaxLevel", 16)); // 4 bits
            Assert.Throws<ArgumentOutOfRangeException>(() => member.Set("gender", 4));        // 2 bits
            Assert.Throws<ArgumentOutOfRangeException>(() => member.Set("moves", 1, index: 4));
        }

        // A name the build does not have fails composition, naming it, the mod and the trainer
        using var unresolved = new ComposedContent();
        unresolved.Game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base(Roxanne), t => t.SetList("party", TrainerTeams.FromShowdown("Geodude\n- Not A Move")));
        var refused = Assert.Throws<InvalidOperationException>(unresolved.Compose);
        Assert.Contains($"{unresolved.Game.Mod.Manifest.Id}'s trainers {Roxanne} cannot be composed", refused.Message);
        Assert.Contains("MOVE_NOT_A_MOVE", refused.Message);
    }
}
