using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Flag and var access is checked against the build's rules before the game sees an id, and reservations follow mod loading.</summary>
public sealed class FlagsTests
{
    private const ushort FreeFlag = 0x0020;          // FLAG_UNUSED_0x020
    private const ushort Badge1 = 0x0867;            // FLAG_BADGE01_GET
    private const ushort KantoFlag = 0x0980;         // gADMG_KantoFlags, past the reserved mirrors 0x0960-0x097F
    private const ushort FreeVar = 0x4091;           // VAR_UNUSED_0x4091
    private const ushort SpecialVar = 0x8004;        // gSpecialVar_0x8004
    private const uint AddedTrainerFlag = 0x10000;   // build 46: the first added trainer's defeat flag (ADMG_ADDED_TRAINER_FLAGS_START)

    private static ExpansionGame Game => SdkTestHost.Attach(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);

    [Fact]
    public void KindsFollowTheBuildsRegionsAndRefusals()
    {
        var flags = Game.Flags;
        Assert.Equal(FlagVarKind.None, flags.Kind(0));
        Assert.Equal(FlagVarKind.Temp, flags.Kind(0x0001));
        Assert.Equal(FlagVarKind.Saved, flags.Kind(FreeFlag));
        Assert.Equal(FlagVarKind.Saved, flags.Kind(Badge1));
        Assert.Equal(FlagVarKind.Daily, flags.Kind(0x0920));
        Assert.Equal(FlagVarKind.Invalid, flags.Kind(0x0960));      // a reserved Kanto mirror
        Assert.Equal(FlagVarKind.SavedExtended, flags.Kind(KantoFlag));     // build 46 saves its regional flags section
        Assert.Equal(FlagVarKind.Invalid, flags.Kind(0x0BC6));      // a reserved mirror inside the bank
        Assert.Equal(FlagVarKind.SavedExtended, flags.Kind(0x1260));        // build 46's feature-state contract saves the binding banks
        Assert.Equal(FlagVarKind.SavedExtended, flags.Kind(0x128A));        // the feature-binding bank's last flag
        Assert.Equal(FlagVarKind.Invalid, flags.Kind(0x128B));
        Assert.Equal(FlagVarKind.Special, flags.Kind(0x4000));
        Assert.Equal(FlagVarKind.Special, flags.Kind(0x4082));
        Assert.Equal(FlagVarKind.Invalid, flags.Kind(0x4083));
        Assert.Equal(FlagVarKind.Invalid, flags.Kind(0x5000));      // testing flags, compiled out
        Assert.True(flags.IsSaved(0x0001) && flags.IsSaved(Badge1) && flags.IsSaved(0x0920));
        Assert.False(flags.IsSaved(0) || flags.IsSaved(KantoFlag) || flags.IsSaved(0x4000) || flags.IsSaved(0x0960));

        var vars = Game.Vars;
        Assert.Equal(FlagVarKind.Invalid, vars.Kind(0x3FFF));
        Assert.Equal(FlagVarKind.Temp, vars.Kind(0x4000));
        Assert.Equal(FlagVarKind.Saved, vars.Kind(FreeVar));
        Assert.Equal(FlagVarKind.Saved, vars.Kind(0x40FF));
        Assert.Equal(FlagVarKind.Invalid, vars.Kind(0x4100));       // a reserved Kanto mirror
        Assert.Equal(FlagVarKind.SavedExtended, vars.Kind(0x4102));        // build 46 saves its regional vars section
        Assert.Equal(FlagVarKind.SavedExtended, vars.Kind(0x41E7));        // the feature-binding bank, 0x41E0-0x41EB
        Assert.Equal(FlagVarKind.SavedExtended, vars.Kind(0x41EB));
        Assert.Equal(FlagVarKind.Invalid, vars.Kind(0x41EC));
        Assert.Equal(FlagVarKind.Special, vars.Kind(SpecialVar));
        Assert.Equal(FlagVarKind.Special, vars.Kind(0x8017));
        Assert.Equal(FlagVarKind.Invalid, vars.Kind(0x8018));
        Assert.Equal(FlagVarKind.Invalid, vars.Kind(0x9000));
        Assert.True(vars.IsSaved(0x4000) && vars.IsSaved(FreeVar));
        Assert.False(vars.IsSaved(0x4102) || vars.IsSaved(SpecialVar));

        Assert.Equal(Badge1, flags.IdOf("FLAG_BADGE01_GET"));
        Assert.Equal(FreeFlag, flags.IdOf("FLAG_UNUSED_0x020"));
        Assert.Contains("is var 0x0000, outside every range the game accepts", Assert.Throws<ArgumentOutOfRangeException>(() => vars.IdOf("VAR_LAST_REPEL_LURE_USED")).Message);
        Assert.Throws<KeyNotFoundException>(() => flags.IdOf("FLAG_NOT_IN_THIS_BUILD"));
    }

    [Fact]
    public void KantoFlagsAndVarsAreEachSavedOnlyWhenTheSaveHasTheirOwnRegionalSection()
    {
        // Build 46 lists the Kanto flags and the Kanto vars as two durable save sections. Each store follows its own section:
        // vars are not saved because the flags section is. The cases start from build 46 without either section.
        (FlagVarKind Flag, FlagVarKind Var) KindsWith(params (string Section, int Value, string Struct)[] sections)
        {
            var layout = Layout.SdkLayout.From(TestDescriptors.Edited(root =>
            {
                var durable = (root["durable"] ??= new System.Text.Json.Nodes.JsonArray()).AsArray();
                foreach (var regional in durable.Where(d => (string?)d!["section"] is "ADMG_SAVE_SECTION_REGIONAL_FLAGS" or "ADMG_SAVE_SECTION_REGIONAL_VARS").ToList())
                {
                    durable.Remove(regional);
                }

                foreach (var (section, value, record) in sections)
                {
                    durable.Add(new System.Text.Json.Nodes.JsonObject { ["section"] = section, ["value"] = value, ["struct"] = record, ["array"] = true });
                }
            }));
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });   // a mod of its own: attachments are per mod
            var game = SdkTestHost.Attach(ModApiMod.For(session[0]), layout, FakeGame.Game.Binding, isValidatedBuild: false);
            Assert.Equal(FlagVarKind.SavedExtended, game.Flags.Kind(0x1260));   // feature bindings are not regional banks
            Assert.False(game.Flags.IsSaved(KantoFlag) || game.Vars.IsSaved(0x4102));   // never in SaveBlock1
            return (game.Flags.Kind(KantoFlag), game.Vars.Kind(0x4102));
        }

        var flags = ("ADMG_SAVE_SECTION_REGIONAL_FLAGS", 11, "u8");
        var vars = ("ADMG_SAVE_SECTION_REGIONAL_VARS", 13, "u32");
        Assert.Equal((FlagVarKind.SavedExtended, FlagVarKind.UnsavedExtended), KindsWith(flags));
        Assert.Equal((FlagVarKind.UnsavedExtended, FlagVarKind.SavedExtended), KindsWith(vars));
        Assert.Equal((FlagVarKind.SavedExtended, FlagVarKind.SavedExtended), KindsWith(flags, vars));
        Assert.Equal((FlagVarKind.UnsavedExtended, FlagVarKind.UnsavedExtended), KindsWith());   // neither
        Assert.Equal((FlagVarKind.SavedExtended, FlagVarKind.SavedExtended), (Game.Flags.Kind(KantoFlag), Game.Vars.Kind(0x4102)));   // build 46 has both
    }

    [Fact]
    public void FeatureBindingSlotsAreSavedOnlyWhenTheFeatureStateContractListsTheirBank()
    {
        // Build 46's contract lists a flags bank and a vars bank. The cases take banks away from it, or the whole contract.
        (FlagVarKind Flag, FlagVarKind Var) KindsWithout(params string[] banks)
        {
            var layout = Layout.SdkLayout.From(TestDescriptors.Edited(root =>
            {
                var state = root["featureState"]!.AsObject();
                if (banks.Length == 0)
                {
                    root.Remove("featureState");
                    return;
                }

                var listed = state["bindingBanks"]!.AsArray();
                foreach (var bank in listed.Where(b => banks.Contains((string?)b!["regionSection"])).ToList())
                {
                    listed.Remove(bank);
                }
            }));
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });   // a mod of its own: attachments are per mod
            var game = SdkTestHost.Attach(ModApiMod.For(session[0]), layout, FakeGame.Game.Binding, isValidatedBuild: false);
            Assert.False(game.Flags.IsSaved(0x1260) || game.Vars.IsSaved(0x41E0));   // never in SaveBlock1
            return (game.Flags.Kind(0x1260), game.Vars.Kind(0x41E0));
        }

        Assert.Equal((FlagVarKind.UnsavedExtended, FlagVarKind.SavedExtended), KindsWithout("flags"));
        Assert.Equal((FlagVarKind.SavedExtended, FlagVarKind.UnsavedExtended), KindsWithout("vars"));
        Assert.Equal((FlagVarKind.UnsavedExtended, FlagVarKind.UnsavedExtended), KindsWithout("flags", "vars"));
        Assert.Equal((FlagVarKind.UnsavedExtended, FlagVarKind.UnsavedExtended), KindsWithout());   // no contract at all
        Assert.Equal((FlagVarKind.SavedExtended, FlagVarKind.SavedExtended), (Game.Flags.Kind(0x1260), Game.Vars.Kind(0x41E0)));   // build 46 lists both
    }

    [Fact]
    public void AddedTrainersDefeatFlagsAre32BitIdsTheGameHoldsOnlyAsManyAsItHasTrainers()
    {
        FakeAccessors.Reset(layout: FakeGame.Layout);
        try
        {
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });
            var game = SdkTestHost.Attach(ModApiMod.For(session[0]), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);
            var flags = game.Flags;

            // No trainer added: the range accepts nothing yet
            Assert.Equal(FlagVarKind.Invalid, flags.Kind(AddedTrainerFlag));
            Assert.False(flags.IsValid(AddedTrainerFlag));

            FakeAccessors.SetAddedTrainers(3);
            Assert.Equal(FlagVarKind.SavedExtended, flags.Kind(AddedTrainerFlag));       // kept by the save's own section
            Assert.Equal(FlagVarKind.SavedExtended, flags.Kind(AddedTrainerFlag + 2));
            Assert.Equal(FlagVarKind.Invalid, flags.Kind(AddedTrainerFlag + 3));         // past the third added trainer
            Assert.Equal(FlagVarKind.Invalid, flags.Kind(0xFFFF));                       // between the banks
            Assert.False(flags.IsSaved(AddedTrainerFlag));                               // not in SaveBlock1
            Assert.Equal(FlagVarKind.Temp, flags.Kind((AddedTrainerFlag + 2) & 0xFFFF)); // what 16 bits would cut it to: another flag

            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx =>
            {
                Assert.False(flags.Get(ctx, AddedTrainerFlag + 2));
                flags.Set(ctx, AddedTrainerFlag + 2);
                Assert.True(flags.Get(ctx, AddedTrainerFlag + 2));
                Assert.False(flags.Get(ctx, 0x0002));   // the low flag is untouched
                flags.Clear(ctx, AddedTrainerFlag + 2);
                Assert.False(flags.Get(ctx, AddedTrainerFlag + 2));

                var refused = Assert.Throws<ArgumentOutOfRangeException>(() => flags.Set(ctx, AddedTrainerFlag + 3));
                Assert.Contains("FlagSet(0x10003) was not called", refused.Message);
                Assert.Contains("past the 3 ids of addedTrainerDefeats from 0x10000", refused.Message);
            });

            Assert.Equal(["FlagGet 10002", "FlagSet 10002", "FlagGet 10002", "FlagGet 2", "FlagClear 10002", "FlagGet 10002"], FakeAccessors.TakeCalls());
            Assert.Equal(0, FakeAccessors.Rejections);

            // The game's count is read when asked: fewer trainers, fewer flags
            FakeAccessors.SetAddedTrainers(1);
            Assert.Equal(FlagVarKind.Invalid, flags.Kind(AddedTrainerFlag + 2));
        }
        finally
        {
            FakeAccessors.Reset();
        }
    }

    [Fact]
    public void AnIdTheGameRefusesNeverReachesIt()
    {
        FakeAccessors.Reset();
        var game = Game;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx =>
        {
            foreach (ushort id in (ushort[])[0x0960, 0x0BC6, 0x128B, 0x4083, 0x5000, 0xFFFF])
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.Get(ctx, id));
                Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.Set(ctx, id));
                Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.Clear(ctx, id));
            }

            foreach (ushort id in (ushort[])[0x0000, 0x3FFF, 0x4100, 0x41D1, 0x41EC, 0x8018, 0x9000])
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => game.Vars.Get(ctx, id));
                Assert.Throws<ArgumentOutOfRangeException>(() => game.Vars.Set(ctx, id, 1));
            }

            var e = Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.Set(ctx, 0x0960));
            Assert.Contains("FlagSet(0x0960) was not called", e.Message);
            Assert.Contains("reserved mirror", e.Message);
        });

        Assert.Empty(FakeAccessors.TakeCalls());
        Assert.Equal(0, FakeAccessors.Rejections);
    }

    [Fact]
    public void ASavedIdWaitsForTheSaveBlocks()
    {
        FakeAccessors.Reset(saveBlocks: false);
        var game = Game;
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx =>
        {
            Assert.Contains("gSaveBlock1Ptr is NULL", Assert.Throws<InvalidOperationException>(() => game.Flags.Set(ctx, Badge1)).Message);
            Assert.Throws<InvalidOperationException>(() => game.Flags.Get(ctx, 0x0001));
            Assert.Throws<InvalidOperationException>(() => game.Vars.Set(ctx, FreeVar, 1));

            // Banks outside SaveBlock1 need no save blocks
            game.Flags.Set(ctx, KantoFlag);
            Assert.True(game.Flags.Get(ctx, KantoFlag));
            game.Vars.Set(ctx, SpecialVar, 7);
            Assert.Equal(7u, game.Vars.Get(ctx, SpecialVar));
        });

        Assert.Equal([$"FlagSet {KantoFlag:X}", $"FlagGet {KantoFlag:X}", $"VarSet {SpecialVar:X}", $"VarGet {SpecialVar:X}"], FakeAccessors.TakeCalls());
        Assert.Equal(0, FakeAccessors.Rejections);
        Assert.False(game.Flags.TryReadSaved(Badge1, out _));
        Assert.Throws<InvalidOperationException>(() => game.Flags.ReadSaved(Badge1));
        Assert.False(game.Vars.TryReadSaved(FreeVar, out _));
    }

    [Fact]
    public void ReadsAndWritesGoThroughTheGamesAccessorsAndSavedOnesCanBeReadFromAnywhere()
    {
        FakeAccessors.Reset();
        var game = Game;
        uint registers = 0;
        Threads.InContext(new RecompContext { R4 = 0x44, R13 = 0x03007E00 }, ctx =>
        {
            Assert.False(game.Flags.Get(ctx, Badge1));
            game.Flags.Set(ctx, Badge1);
            Assert.True(game.Flags.Get(ctx, Badge1));
            game.Flags.Set(ctx, 0x0001);
            game.Flags.Clear(ctx, 0x0001);
            Assert.False(game.Flags.Get(ctx, 0));
            game.Vars.Set(ctx, FreeVar, 0x1234);
            Assert.Equal(0x1234u, game.Vars.Get(ctx, FreeVar));
            registers = ctx.Registers.R4;
        });

        Assert.Equal(0x44u, registers);
        Assert.Equal(
            [$"FlagGet {Badge1:X}", $"FlagSet {Badge1:X}", $"FlagGet {Badge1:X}", "FlagSet 1", "FlagClear 1", "FlagGet 0", $"VarSet {FreeVar:X}", $"VarGet {FreeVar:X}"],
            FakeAccessors.TakeCalls());

        // No game code, no context, not the game thread
        Assert.True(game.Flags.ReadSaved(Badge1));
        Assert.False(game.Flags.ReadSaved(0x0001));
        Assert.True(game.Flags.TryReadSaved(Badge1, out bool badge) && badge);
        Assert.Equal(0x1234u, game.Vars.ReadSaved(FreeVar));
        Assert.Contains("not in SaveBlock1", Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.ReadSaved(KantoFlag)).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Vars.ReadSaved(SpecialVar));
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.ReadSaved(0x0960));
        Assert.Empty(FakeAccessors.TakeCalls());
        Assert.Equal(0, FakeAccessors.Rejections);
    }

    [Fact]
    public void CallsNeedTheGameThreadAndTheCurrentContext()
    {
        FakeAccessors.Reset();
        var game = Game;
        Threads.Run(() => GuestContext.Run(new RecompContext(), ctx =>
            Assert.Contains("game thread", Assert.Throws<InvalidOperationException>(() => game.Flags.Set(ctx, Badge1)).Message)), "UI");

        GuestContext? kept = null;
        Threads.InContext(new RecompContext(), ctx => kept = ctx);
        Threads.Run(() => Assert.Throws<InvalidOperationException>(() => game.Vars.Get(kept!, FreeVar)));
        Assert.Empty(FakeAccessors.TakeCalls());
    }

    [Fact]
    public void ASecondModReservingTheSameIdFailsItsLoadAndNamesTheOwner()
    {
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => ModSession.Attach(mod).Flags.Reserve(FreeFlag),
            mod => ModSession.Attach(mod).Flags.Reserve("FLAG_UNUSED_0x020"));

        var error = Assert.Single(session.Errors);
        Assert.Equal(session[1].Manifest.Id, error.Mod);
        Assert.Contains($"cannot reserve flag FLAG_UNUSED_0x020 (0x0020): {session[0].Manifest.Id} reserved it", error.Message);

        // StopGame rolled every mod back, and their reservations with them
        Assert.False(ModSession.IsLoaded(session[0]));
        Assert.Null(Game.Flags.ReservedBy(FreeFlag));
    }

    [Fact]
    public void AReservationLastsWhileItsModIsLoaded()
    {
        string? owner = null;
        using (var session = ModSession.Load(ModLoadFailurePolicy.SkipFailedMods,
            mod =>
            {
                var game = ModSession.Attach(mod);
                game.Flags.Reserve(FreeFlag);
                game.Flags.Reserve(FreeFlag);
                Assert.Equal(FreeVar, game.Vars.Reserve("VAR_UNUSED_0x4091"));
            },
            mod => ModSession.Attach(mod).Vars.Reserve(FreeVar),
            mod =>
            {
                // Reserves, then fails for a reason of its own: what it reserved goes with it
                ModSession.Attach(mod).Flags.Reserve(0x0021);
                throw new InvalidOperationException("broken mod");
            }))
        {
            Assert.Equal(2, session.Errors.Count);
            Assert.Contains($"{session[0].Manifest.Id} reserved it", session.Errors[0].Message);
            Assert.Equal("broken mod", session.Errors[1].Message);
            owner = session[0].Manifest.Id;
            Assert.True(ModSession.IsLoaded(session[0]));
            Assert.Equal(owner, Game.Flags.ReservedBy(FreeFlag));
            Assert.Equal(owner, Game.Vars.ReservedBy(FreeVar));
            Assert.Null(Game.Flags.ReservedBy(0x0021));
            Assert.Null(Game.Flags.ReservedBy(0x0022));
        }

        Assert.Null(Game.Flags.ReservedBy(FreeFlag));

        // Free again for the next load
        using var next = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => ModSession.Attach(mod).Flags.Reserve(FreeFlag));
        Assert.Empty(next.Errors);
        Assert.Equal(next[0].Manifest.Id, Game.Flags.ReservedBy(FreeFlag));
    }

    [Fact]
    public void OnlyFreeSavedIdsCanBeReservedAndOnlyByALoadedMod()
    {
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = ModSession.Attach(mod);
            foreach (ushort id in (ushort[])[Badge1, 0x0001, 0x0960, KantoFlag, 0x4000])
            {
                Assert.Contains("cannot be reserved", Assert.Throws<ArgumentOutOfRangeException>(() => game.Flags.Reserve(id)).Message);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => game.Vars.Reserve(SpecialVar));
            Assert.Throws<ArgumentOutOfRangeException>(() => game.Vars.Reserve("VAR_LAST_REPEL_LURE_USED"));
            Assert.Throws<KeyNotFoundException>(() => game.Flags.Reserve("FLAG_NOT_IN_THIS_BUILD"));
            Assert.All(game.Layout.Flags.Free, id => Assert.Equal(FlagVarKind.Saved, game.Flags.Kind((ushort)id)));
        });
        Assert.Empty(session.Errors);

        // A mod the mod runtime has not loaded cannot hold a reservation
        Assert.Contains("is not loaded", Assert.Throws<InvalidOperationException>(() => Game.Flags.Reserve(FreeFlag)).Message);
    }
}
