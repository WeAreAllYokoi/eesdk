using AGBModern;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Game events hook their anchors through the subscriber's own Mod, lazily, and raise exactly when the game changes.</summary>
public sealed class EventsTests
{
    private const ushort Badge1 = 0x0867;            // FLAG_BADGE01_GET
    private const ushort FreeFlag = 0x0020;          // FLAG_UNUSED_0x020
    private const ushort KantoFlag = 0x0980;         // gADMG_KantoFlags: read through FlagGet
    private const ushort FreeVar = 0x4091;           // VAR_UNUSED_0x4091
    private const ushort SpecialVar = 0x8004;        // gSpecialVar_0x8004: read through VarGet

    private static readonly string[] SaveAndGameAnchors = ["NewGameInitData", "CB2_ContinueSavedGame", "CopyPartyAndObjectsFromSave", "CopyPartyAndObjectsToSave"];

    [Fact]
    public void NewGameAndSaveLoadedAreNotRaisedWhileTheGameUnwindsThroughTheirFunctions()
    {
        FakeAccessors.Reset();
        var seen = new List<string>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = ModSession.Attach(mod);
            game.Events.NewGame += _ => seen.Add("new game");
            game.Events.SaveLoaded += _ => seen.Add("save loaded");
        });

        FakeAccessors.AnchorsUnwind = true;
        try
        {
            FakeAccessors.Run("NewGameInitData");
            Assert.True(Recomp.IsUnwinding);
            Assert.True(Recomp.TryResumeAt(FakeGame.UnwindTarget));
            FakeAccessors.Run("CopyPartyAndObjectsFromSave");
            Assert.True(Recomp.IsUnwinding);
        }
        finally
        {
            Recomp.TryResumeAt(FakeGame.UnwindTarget);
            FakeAccessors.AnchorsUnwind = false;
        }

        Assert.False(Recomp.IsUnwinding);
        Assert.Empty(seen);
        FakeAccessors.Run("NewGameInitData");
        FakeAccessors.Run("CopyPartyAndObjectsFromSave");
        Assert.Equal(["new game", "save loaded"], seen);
    }

    [Fact]
    public void AnEventHooksTheGameWhenFirstSubscribedAndTheHookIsTheSubscribersOwn()
    {
        FakeAccessors.Reset();
        ExpansionGame? listener = null;
        var seen = new List<string>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod =>
            {
                listener = ModSession.Attach(mod);
                Assert.Empty(listener.Events.Installed);
                listener.Events.NewGame += e =>
                {
                    Assert.Same(listener, e.Game);
                    Assert.True(e.Guest.IsCurrent);
                    seen.Add("new game");
                };
                listener.Events.NewGame += _ => seen.Add("new game, second handler");
                listener.Events.ContinueGame += _ => seen.Add("continue");
                listener.Events.SaveLoaded += _ => seen.Add("save loaded");
                listener.Events.Saving += _ => seen.Add("saving");
            },
            mod => ModSession.Attach(mod).Events.Saving += _ => throw new InvalidOperationException("handler failed"));

        Assert.Empty(session.Errors);
        Assert.Equal(["ContinueGame", "NewGame", "SaveLoaded", "Saving"], listener!.Events.Installed.Order(StringComparer.Ordinal));
        FakeAccessors.Run("NewGameInitData");
        FakeAccessors.Run("CB2_ContinueSavedGame");
        FakeAccessors.Run("CopyPartyAndObjectsFromSave");
        Assert.Equal(["new game", "new game, second handler", "continue", "save loaded"], seen);

        // The second mod's hook is its own, so the mod runtime blames it for what its handler throws
        var e = Assert.Throws<InvalidOperationException>(() => FakeAccessors.Run("CopyPartyAndObjectsToSave"));
        Assert.Equal("handler failed", e.Message);
        Assert.True(ModManager.TryFindFaultingMod(e, out string? faulting, out string? where));
        Assert.Equal((session[1].Manifest.Id, "CopyPartyAndObjectsToSave"), (faulting, where));
        Assert.Equal("saving", seen[^1]);

        // The mod runtime takes the hooks back with their mods
        session.RollBack();
        seen.Clear();
        foreach (string function in SaveAndGameAnchors)
        {
            FakeAccessors.Run(function);
        }

        Assert.Empty(seen);
    }

    [Fact]
    public void EachEventHooksOnlyItsOwnAnchorsAndOnlyOnce()
    {
        FakeAccessors.Reset();
        ExpansionGame? game = null;
        int started = 0;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            game = ModSession.Attach(mod);
            game.Events.BattleStarted += _ => started++;
            game.Events.BattleStarted += _ => started += 10;
        });

        Assert.Equal(["BattleStarted"], game!.Events.Installed);

        // One wrapper, so each handler once; and no FlagChanged wrapper reads flags around FlagSet
        FakeAccessors.BattleInitCommits = true;
        FakeAccessors.Run("CB2_InitBattleInternal");
        FakeAccessors.Run("FlagSet", KantoFlag);
        Assert.Equal(11, started);
        Assert.Equal(["CB2_InitBattleInternal", $"FlagSet {KantoFlag:X}"], FakeAccessors.TakeCalls());

        // Subscribing after the load works the same way
        int changed = 0;
        game.Events.FlagChanged += _ => changed++;
        Assert.Equal(["BattleStarted", "FlagChanged"], game.Events.Installed.Order(StringComparer.Ordinal));
        FakeAccessors.Run("FlagClear", KantoFlag);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void AModThatFailsToLoadTakesItsEventHooksWithIt()
    {
        FakeAccessors.Reset();
        int raised = 0;
        using var session = ModSession.Load(ModLoadFailurePolicy.SkipFailedMods, mod =>
        {
            var game = ModSession.Attach(mod);
            game.Events.FlagChanged += _ => raised++;
            game.Events.BattleStarted += _ => raised++;
            game.Events.MapEntered += _ => raised++;
            throw new InvalidOperationException("fails after subscribing");
        });

        Assert.Equal("fails after subscribing", Assert.Single(session.Errors).Message);
        Assert.False(ModSession.IsLoaded(session[0]));
        FakeAccessors.BattleInitCommits = true;
        FakeAccessors.Run("FlagSet", KantoFlag);
        FakeAccessors.Run("CB2_InitBattleInternal");
        FakeAccessors.Run("RunOnTransitionMapScript");
        Assert.Equal(0, raised);

        // No wrapper of the failed mod read the flag around the call
        Assert.Equal([$"FlagSet {KantoFlag:X}", "CB2_InitBattleInternal"], FakeAccessors.TakeCalls());
    }

    [Fact]
    public void UnsubscribingStopsTheHandler()
    {
        FakeAccessors.Reset();
        ExpansionGame? game = null;
        int count = 0;
        void Handler(GameEventContext _) => count++;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            game = ModSession.Attach(mod);
            game.Events.NewGame += Handler;
        });

        FakeAccessors.Run("NewGameInitData");
        game!.Events.NewGame -= Handler;
        FakeAccessors.Run("NewGameInitData");
        Assert.Equal(1, count);
    }

    [Fact]
    public void FlagChangedIsRaisedOnlyWhenTheFlagChanges()
    {
        FakeAccessors.Reset();
        ExpansionGame? game = null;
        var changes = new List<string>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            game = ModSession.Attach(mod);
            game.Events.FlagChanged += e =>
            {
                Assert.True(e.Guest.IsCurrent);
                changes.Add($"{e.Function} {e.Name ?? $"0x{e.Id:X4}"} {e.OldValue}->{e.NewValue}");
            };
        });

        FakeAccessors.Run("FlagSet", Badge1);
        FakeAccessors.Run("FlagSet", Badge1);
        FakeAccessors.Run("FlagClear", Badge1);
        FakeAccessors.Run("FlagClear", Badge1);
        FakeAccessors.Run("FlagToggle", 0x0001);
        Assert.Equal(["FlagSet FLAG_BADGE01_GET False->True", "FlagClear FLAG_BADGE01_GET True->False", "FlagToggle FLAG_TEMP_1 False->True"], changes);

        // Saved flags are read from SaveBlock1, so the game sees only its own calls
        Assert.Equal(["FlagSet 867", "FlagSet 867", "FlagClear 867", "FlagClear 867", "FlagToggle 1"], FakeAccessors.TakeCalls());

        // Flags outside SaveBlock1 are read with FlagGet, around the call
        changes.Clear();
        FakeAccessors.Run("FlagSet", KantoFlag);
        FakeAccessors.Run("FlagSet", KantoFlag);
        Assert.Equal([$"FlagSet 0x{KantoFlag:X4} False->True"], changes);
        Assert.Equal(["FlagGet 980", "FlagSet 980", "FlagGet 980", "FlagGet 980", "FlagSet 980", "FlagGet 980"], FakeAccessors.TakeCalls());

        // The SDK's own writes are the game's calls, so they are seen too
        changes.Clear();
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx => game!.Flags.Set(ctx, FreeFlag));
        Assert.Equal(["FlagSet FLAG_UNUSED_0x020 False->True"], changes);

        // Ids the game refuses, flag 0 and saved flags without save blocks: nothing raised and nothing read
        changes.Clear();
        FakeAccessors.TakeCalls();
        FakeAccessors.Run("FlagSet", 0x0960);
        FakeAccessors.Run("FlagSet", 0);
        FakeAccessors.SetSaveBlocks(false);
        FakeAccessors.Run("FlagSet", Badge1);
        Assert.Empty(changes);
        Assert.Equal(["FlagSet 960", "FlagSet 0", "FlagSet 867"], FakeAccessors.TakeCalls());
        Assert.Equal(2, FakeAccessors.Rejections);
    }

    [Fact]
    public void FlagChangedReportsAnAddedTrainersDefeatFlagByIts32BitId()
    {
        // Build 46: FlagSet(u32), and an added trainer's defeat flag is 0x10000 + its index. Cut to 16 bits, 0x10002 would be
        // FLAG_TEMP_2, which the call does not change, so nothing would be raised (or the wrong flag reported).
        FakeAccessors.Reset(layout: FakeGame.Layout);
        try
        {
            FakeAccessors.SetAddedTrainers(3);
            var changes = new List<string>();
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
                SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false).Events.FlagChanged +=
                    e => changes.Add($"{e.Function} 0x{(uint)e.Id:X} {e.Name ?? "unnamed"} {e.OldValue}->{e.NewValue}"));

            FakeAccessors.Run("FlagSet", 0x10002);
            FakeAccessors.Run("FlagSet", 0x10002);
            FakeAccessors.Run("FlagToggle", 0x10002);
            Assert.Equal(["FlagSet 0x10002 unnamed False->True", "FlagToggle 0x10002 unnamed True->False"], changes);

            // Outside SaveBlock1, so read with FlagGet around each call, with the full id
            Assert.Equal(["FlagGet 10002", "FlagSet 10002", "FlagGet 10002", "FlagGet 10002", "FlagSet 10002", "FlagGet 10002",
                "FlagGet 10002", "FlagToggle 10002", "FlagGet 10002"], FakeAccessors.TakeCalls());

            // Past the added trainers the game refuses the id: nothing raised, nothing read
            changes.Clear();
            FakeAccessors.Run("FlagSet", 0x10003);
            Assert.Empty(changes);
            Assert.Equal(["FlagSet 10003"], FakeAccessors.TakeCalls());
            Assert.Equal(1, FakeAccessors.Rejections);
        }
        finally
        {
            FakeAccessors.Reset();
        }
    }

    [Fact]
    public void VarChangedIsRaisedOnlyWhenTheVarChangesAndLeavesVarSetsResult()
    {
        FakeAccessors.Reset();
        var changes = new List<(uint Id, uint Old, uint New)>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => ModSession.Attach(mod).Events.VarChanged += e => changes.Add((e.Id, e.OldValue, e.NewValue)));

        FakeAccessors.Run("VarSet", FreeVar, 5);
        FakeAccessors.Run("VarSet", FreeVar, 5);
        FakeAccessors.Run("VarSet", FreeVar, 6);
        var ctx = FakeAccessors.Run("VarSet", SpecialVar, 9);
        Assert.Equal((1u, 0xBAD1u), (ctx.R0, ctx.R1));
        FakeAccessors.Run("VarSet", 0x4100, 1);
        FakeAccessors.Run("VarSet", 0x0042, 1);

        (uint, uint, uint)[] expected = [(FreeVar, 0, 5), (FreeVar, 5, 6), (SpecialVar, 0, 9)];
        Assert.Equal(expected, changes);
        Assert.Equal(["VarSet 4091", "VarSet 4091", "VarSet 4091", "VarGet 8004", "VarSet 8004", "VarGet 8004", "VarSet 4100", "VarSet 42"], FakeAccessors.TakeCalls());
        Assert.Equal(1, FakeAccessors.Rejections);
    }

    [Fact]
    public void BattleStartedIsRaisedOnceAcrossTheEarlyReturnsOfABattleStart()
    {
        FakeAccessors.Reset();
        var log = new List<string>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = ModSession.Attach(mod);
            game.Events.BattleStarted += e =>
            {
                Assert.True(FakeAccessors.InBattle);
                Assert.True(e.Guest.IsCurrent);
                log.Add("started");
            };
            game.Events.BattleEnded += _ =>
            {
                Assert.False(FakeAccessors.InBattle);
                log.Add("ended");
            };
        });

        // ADMG's state-access check makes the battle start return early and run again next frame
        FakeAccessors.Run("CB2_InitBattleInternal");
        FakeAccessors.Run("CB2_InitBattleInternal");
        Assert.Empty(log);
        FakeAccessors.BattleInitCommits = true;
        Assert.Equal(0xBAD0u, FakeAccessors.Run("CB2_InitBattleInternal").R0);
        FakeAccessors.Run("CB2_InitBattleInternal");
        Assert.Equal(["started"], log);

        FakeAccessors.Run("ReturnFromBattleToOverworld");
        FakeAccessors.Run("ReturnFromBattleToOverworld");
        Assert.Equal(["started", "ended"], log);

        // A link battle starts, but its end is the link controllers' own
        FakeAccessors.Run("CB2_InitBattleInternal");
        FakeAccessors.LinkedPlayersConnected = true;
        FakeAccessors.Run("ReturnFromBattleToOverworld");
        Assert.Equal(["started", "ended", "started"], log);
        Memory.Poke<byte>(FakeAccessors.InBattleByte) = 0;

        // The next battle starts again
        FakeAccessors.Run("CB2_InitBattleInternal");
        Assert.Equal(["started", "ended", "started", "started"], log);
    }

    [Fact]
    public void MonCreatedGetsTheArgumentsCreateBoxMonWasCalledWith()
    {
        FakeAccessors.Reset();
        const uint boxMon = 0x02024000;
        var created = new List<(uint Address, int Species, int Level, uint Personality, uint Written)>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
            ModSession.Attach(mod).Events.MonCreated += e => created.Add((e.BoxMonAddress, e.Species, e.Level, e.Personality, e.Guest.Read32(e.BoxMonAddress))));

        // Only the low 8 bits of the level are the argument's (u8); the species is a whole u32 (see the next test)
        var ctx = FakeAccessors.Run("CreateBoxMon", boxMon, 25, 0x105, 0xDEADBEEF);
        Assert.Equal((boxMon, 25, 5, 0xDEADBEEFu, 0xDEADBEEFu), Assert.Single(created));
        Assert.Equal((0xBAD0u, 0xBAD3u), (ctx.R0, ctx.R3));
    }

    [Fact]
    public void MonCreatedKeepsAll32BitsOfASpeciesWhereTheBuildPassesThem()
    {
        // Build 46: CreateBoxMon(ptr, u32 species, u8 level, ...), so a species the registry adds can be above 0xFFFF
        FakeAccessors.Reset(layout: FakeGame.Layout);
        try
        {
            const uint boxMon = 0x02024000;
            var created = new List<(int Species, int Level)>();
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
                SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false).Events.MonCreated +=
                    e => created.Add((e.Species, e.Level)));

            FakeAccessors.Run("CreateBoxMon", boxMon, 0x10019, 0x105, 0xDEADBEEF);
            Assert.Equal((0x10019, 5), Assert.Single(created));
        }
        finally
        {
            FakeAccessors.Reset();
        }
    }

    [Fact]
    public void MapEnteredReadsTheNewLocationFromSaveBlock1()
    {
        FakeAccessors.Reset();
        var maps = new List<(MapId Map, string? Name)>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => ModSession.Attach(mod).Events.MapEntered += e => maps.Add((e.Map, e.MapName)));

        FakeAccessors.SetLocation(0, 16);
        FakeAccessors.Run("RunOnTransitionMapScript");
        FakeAccessors.SetLocation(0, 9);
        FakeAccessors.Run("RunOnTransitionMapScript");
        FakeAccessors.SetLocation(0x7F, 200);
        FakeAccessors.Run("RunOnTransitionMapScript");

        Assert.Equal([(new MapId(0, 16), "MAP_ROUTE101"), (new MapId(0, 9), "MAP_LITTLEROOT_TOWN"), (new MapId(0x7F, 200), null)], maps);
    }

    [Fact]
    public void EventsCanBeHadWithoutADescriptorAndOnlyEventsThatNeedOneRefuse()
    {
        FakeAccessors.Reset();
        try
        {
            ExpansionSdk.ResetForTests();
            ExpansionGame? game = null;
            Exception? map = null, battle = null, flags = null;
            int newGames = 0;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
            {
                game = SdkTestHost.Attach(ModApiMod.For(mod), null, FakeGame.Game.Binding, isValidatedBuild: false);
                var events = game.Events;   // never throws
                events.NewGame += _ => newGames++;   // functions only: works on any build
                map = Record(() => events.MapEntered += _ => { });
                battle = Record(() => events.BattleStarted += _ => { });
                flags = Record(() => events.FlagChanged += _ => { });
            });

            Assert.Empty(session.Errors);
            Assert.Contains("this build has no API descriptor", Assert.IsType<NotSupportedException>(map).Message);
            Assert.Contains("sdk.events.battle", Assert.IsType<NotSupportedException>(battle).Message);
            Assert.IsType<NotSupportedException>(flags);
            Assert.Equal(["NewGame"], game!.Events.Installed);

            // Nothing of the refused events was hooked
            FakeAccessors.BattleInitCommits = true;
            FakeAccessors.Run("CB2_InitBattleInternal");
            FakeAccessors.Run("FlagSet", 0x0980);
            Assert.Equal(["CB2_InitBattleInternal", "FlagSet 980"], FakeAccessors.TakeCalls());
            FakeAccessors.Run("NewGameInitData");
            Assert.Equal(1, newGames);
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void AnEventsCapabilityIsCheckedBeforeAnythingIsHooked()
    {
        FakeAccessors.Reset();
        try
        {
            ExpansionSdk.ResetForTests();
            ExpansionGame? game = null;
            Exception? refused = null;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
            {
                // A build whose ReturnFromBattleToOverworld is gone: the battle events refuse with the item, and hook nothing
                game = SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, new HidingSurface(FakeGame.Game.Binding, "ReturnFromBattleToOverworld"), isValidatedBuild: false);
                refused = Record(() => game.Events.BattleStarted += _ => { });
            });

            var e = Assert.IsType<InvalidOperationException>(refused);
            Assert.Contains("sdk.events.battle", e.Message);
            Assert.Contains("function ReturnFromBattleToOverworld is missing", e.Message);
            Assert.Empty(game!.Events.Installed);
            FakeAccessors.BattleInitCommits = true;
            FakeAccessors.Run("CB2_InitBattleInternal");
            Assert.Equal(["CB2_InitBattleInternal"], FakeAccessors.TakeCalls());
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void AFailingHandlerStopsTheGameAndIsNeverSilentlyDisabled()
    {
        FakeAccessors.Reset();
        var seen = new List<string>();
        bool fail = true;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = ModSession.Attach(mod);
            game.Events.NewGame += _ =>
            {
                seen.Add("first");
                if (fail)
                {
                    throw new InvalidOperationException("handler failed");
                }
            };
            game.Events.NewGame += _ => seen.Add("second");
        });

        // Fail-stop: the exception leaves the game function, attributed to the subscriber; the next handler does not run
        var e = Assert.Throws<InvalidOperationException>(() => FakeAccessors.Run("NewGameInitData"));
        Assert.True(ModManager.TryFindFaultingMod(e, out string? faulting, out string? where));
        Assert.Equal((session[0].Manifest.Id, "NewGameInitData"), (faulting, where));
        Assert.Equal(["first"], seen);

        // Not disabled: the same handler runs on the next occurrence
        fail = false;
        FakeAccessors.Run("NewGameInitData");
        Assert.Equal(["first", "first", "second"], seen);
    }

    [Fact]
    public void FindFaintedSlotsDetectsTransitionsFromAboveZeroToZero()
    {
        // No change
        Assert.Empty(GameEvents.FindFaintedSlots([50, 40, 0], [50, 40, 0]));

        // One faint
        Assert.Equal([1], GameEvents.FindFaintedSlots([50, 40, 30], [50, 0, 30]));

        // Two at once
        Assert.Equal([0, 2], GameEvents.FindFaintedSlots([50, 40, 30], [0, 40, 0]));

        // A revive back above 0 then fainting again counts again
        int[] afterFaint = [50, 0];
        Assert.Equal([1], GameEvents.FindFaintedSlots([50, 40], afterFaint));
        int[] afterRevive = [50, 25];
        Assert.Empty(GameEvents.FindFaintedSlots(afterFaint, afterRevive));
        int[] afterSecondFaint = [50, 0];
        Assert.Equal([1], GameEvents.FindFaintedSlots(afterRevive, afterSecondFaint));

        // Slot count shrinking does not out-of-bounds or report removed slots
        Assert.Empty(GameEvents.FindFaintedSlots([50, 40, 30], [50, 40]));
        Assert.Equal([1], GameEvents.FindFaintedSlots([50, 40, 30], [50, 0]));
    }

    [Fact]
    public void ClassifyBattleMapsFlagsAndReturnsUnknownWhenFlagsAreUnavailable()
    {
        uint link = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_LINK");
        uint trainer = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_TRAINER");

        Assert.Equal(BattleKind.Wild, GameEvents.ClassifyBattle(0u, link, trainer));
        Assert.Equal(BattleKind.Trainer, GameEvents.ClassifyBattle(trainer, link, trainer));
        Assert.Equal(BattleKind.Link, GameEvents.ClassifyBattle(link | trainer, link, trainer));
        Assert.Equal(BattleKind.Unknown, GameEvents.ClassifyBattle(trainer, null, trainer));
        Assert.Equal(BattleKind.Unknown, GameEvents.ClassifyBattle(link, link, null));
    }

    [Fact]
    public void ResolveWildSourceMapsKindAndPendingMarker()
    {
        Assert.Equal(WildBattleSource.NotWild, GameEvents.ResolveWildSource(BattleKind.Trainer, WildBattleSource.Encounter));
        Assert.Equal(WildBattleSource.NotWild, GameEvents.ResolveWildSource(BattleKind.Link, WildBattleSource.Scripted));
        Assert.Equal(WildBattleSource.NotWild, GameEvents.ResolveWildSource(BattleKind.Unknown, WildBattleSource.Roamer));

        Assert.Equal(WildBattleSource.Unknown, GameEvents.ResolveWildSource(BattleKind.Wild, null));
        Assert.Equal(WildBattleSource.Encounter, GameEvents.ResolveWildSource(BattleKind.Wild, WildBattleSource.Encounter));
        Assert.Equal(WildBattleSource.Scripted, GameEvents.ResolveWildSource(BattleKind.Wild, WildBattleSource.Scripted));
        Assert.Equal(WildBattleSource.Roamer, GameEvents.ResolveWildSource(BattleKind.Wild, WildBattleSource.Roamer));
    }

    [Fact]
    public void CurrentBattleCapturesRegionMapSectionKindAndTypeFlagsAndClearsWhenBattleEnds()
    {
        FakeAccessors.Reset();
        var seen = new List<BattleInfo?>();
        FakeGame.Game.Binding.FindData("gMapHeader", out uint mapHeader);
        FakeGame.Game.Binding.FindData("gBattleTypeFlags", out uint battleTypeFlags);
        uint sectionField = mapHeader + (uint)FakeGame.Layout.Struct("MapHeader")["regionMapSectionId"].Offset;
        uint link = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_LINK");
        uint trainer = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_TRAINER");

        try
        {
            ExpansionGame? trackedOnly = null;
            ExpansionGame? subscribed = null;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
                mod =>
                {
                    subscribed = ModSession.Attach(mod);
                    // Before TrackBattles or subscribing, CurrentBattle returns null
                    Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx => Assert.Null(subscribed.Events.CurrentBattle(ctx)));
                    subscribed.Events.BattleStarted += e => seen.Add(e.Game.Events.CurrentBattle(e.Guest));
                },
                mod =>
                {
                    trackedOnly = ModSession.Attach(mod);
                    trackedOnly.Events.TrackBattles();
                });

            FakeAccessors.BattleInitCommits = true;

            Memory.Poke<byte>(sectionField) = 17;
            Memory.Poke<uint>(battleTypeFlags) = 0;
            FakeAccessors.Run("CB2_InitBattleInternal");
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx =>
            {
                BattleInfo? info = trackedOnly!.Events.CurrentBattle(ctx);
                Assert.NotNull(info);
                Assert.Equal((17, BattleKind.Wild, WildBattleSource.Unknown, 0u), (info.RegionMapSectionId, info.Kind, info.WildSource, info.TypeFlags));
            });

            // Ending the battle via ReturnFromBattleToOverworld clears CurrentBattle
            FakeAccessors.Run("ReturnFromBattleToOverworld");
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx => Assert.Null(subscribed!.Events.CurrentBattle(ctx)));
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx => Assert.Null(trackedOnly!.Events.CurrentBattle(ctx)));

            Memory.Poke<byte>(sectionField) = 42;
            Memory.Poke<uint>(battleTypeFlags) = trainer;
            FakeAccessors.Run("CB2_InitBattleInternal");
            Memory.Poke<byte>(FakeAccessors.InBattleByte) = 0;

            // Even if the previous battle ended without ReturnFromBattleToOverworld, the next battle start replaces it
            Memory.Poke<byte>(sectionField) = 5;
            Memory.Poke<uint>(battleTypeFlags) = link | trainer;
            FakeAccessors.Run("CB2_InitBattleInternal");

            Assert.Equal([
                new BattleInfo(17, BattleKind.Wild, WildBattleSource.Unknown, 0u),
                new BattleInfo(42, BattleKind.Trainer, WildBattleSource.NotWild, trainer),
                new BattleInfo(5, BattleKind.Link, WildBattleSource.NotWild, link | trainer),
            ], seen);
        }
        finally
        {
            Memory.Poke<byte>(sectionField) = 0;
            Memory.Poke<uint>(battleTypeFlags) = 0;
        }
    }

    private static Exception? Record(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    private sealed class HidingSurface(IGameSurface inner, params string[] hidden) : IGameSurface
    {
        public string Description => inner.Description;

        public SymbolLookup FindData(string name, out uint address)
        {
            address = 0;
            return hidden.Contains(name) ? SymbolLookup.Missing : inner.FindData(name, out address);
        }

        public SymbolLookup FindFunction(string name) => hidden.Contains(name) ? SymbolLookup.Missing : inner.FindFunction(name);

        public bool TryGetFunctionAddress(string name, out uint address) => inner.TryGetFunctionAddress(name, out address);

        public string? FunctionAt(uint address) => inner.FunctionAt(address);

        public RecompFunc Function(string name) => inner.Function(name);

        public ref RecompFunc PatchSlot(string name) => ref inner.PatchSlot(name);
    }
}
