using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // gRematchTable rows (include/battle_setup.h:15-19): u16 trainerIds[REMATCHES_COUNT = 5], then a 32-bit MapId: 16 bytes.
    // The descriptor does not measure struct RematchTrainer; the row size is checked against known rows below.
    private const uint RematchRowSize = 16, RematchCalvin = 34, RematchWallyVr = 64, RematchNorman = 69, RematchSidney = 73; // constants/rematches.h
    private const uint VsSeekerRechargeSteps = 100; // include/vs_seeker.h:16

    private sealed class VsSeekerFixture(ExpansionGame game, GuestContext context, FrameHarness h)
    {
        public FrameHarness H => h;
        public ushort Flag => game.Config.SlotOf("I_VS_SEEKER_CHARGING");
        public uint Counter
        {
            get => Memory.Read16(h.Save1Field("trainerRematchStepCounter"));
            set => Memory.Write16(h.Save1Field("trainerRematchStepCounter"), (ushort)value);
        }
        public uint Rematch(uint tableId) => Memory.Read8(h.Save1Field("trainerRematches") + tableId);
        public void SetRematch(uint tableId, uint value) => Memory.Write8(h.Save1Field("trainerRematches") + tableId, (byte)value);
        public uint[] Rematches(uint count) => [.. Enumerable.Range(0, (int)count).Select(i => Rematch((uint)i))];
        public bool Signal => game.Flags.Get(context, Flag);
        public uint Trainer(string name) => h.Named(name);
        public void Fought(string trainer) => h.Call("FlagSet", h.Named("TRAINER_FLAGS_START") + Trainer(trainer));
        public uint TableTrainer(uint tableId, int index) => Memory.Read16(h.Address("gRematchTable") + tableId * RematchRowSize + (uint)index * 2);
        public uint TableMap(uint tableId) => Memory.Read32(h.Address("gRematchTable") + tableId * RematchRowSize + 12);
        public int StepCalls;
        public int ChargeDoneSpecials;
        public uint OpponentAtBattle;
        public List<string> WantRematchClears { get; } = [];

        public uint OpponentA() => Memory.Read16(h.Address("gTrainerBattleParameter") + (uint)game.Layout.Struct("_TrainerBattleParameter")["opponentA"].Offset);

        /// <summary>Holds a direction for about <paramref name="steps"/> tiles of walking (16 frames each); returns how many steps the game's per-step VS Seeker update counted.</summary>
        public int Walk(ushort key, int steps)
        {
            int start = StepCalls;
            for (int i = 0; i < 24 * steps + 24 && StepCalls - start < steps; i++) h.Frame(key);
            h.PlayUntilIdle("walking (A clears any message a step starts)", 3000);
            return StepCalls - start;
        }
    }

    private static VsSeekerFixture StartVsSeeker(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        InstallPrivateRegistry(game, binding, output, "vs-seeker");
        game.FeatureBindings.Configure("I_VS_SEEKER_CHARGING", true);
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        var v = new VsSeekerFixture(game, context, h);
        game.Functions.Wrap("UpdateVsSeekerStepCounter", (_, next) => { v.StepCalls++; next(); });
        game.Functions.Wrap("VsSeekerFreezeObjectsAfterChargeComplete", (_, next) => { v.ChargeDoneSpecials++; next(); });
        game.Functions.Wrap("CB2_InitBattle", (_, next) => { v.OpponentAtBattle = v.OpponentA(); next(); });
        game.Functions.Wrap("ClearCurrentTrainerWantRematchVsSeeker", (_, next) =>
        {
            uint before = v.Rematch(RematchCalvin);
            next();
            v.WantRematchClears.Add($"opponentA {v.OpponentA()}: Calvin entry {before} -> {v.Rematch(RematchCalvin)}");
        });
        h.StartPrivateGame();
        Assert.NotEqual(0, v.Flag);
        // A strong lead so the rematch battle is a few A presses
        h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_DRAGON_CLAW"); // no type is immune to it in Calvin's teams (Psychic misses Dark types)
        Assert.NotEqual(0u, h.Call("AddBagItem", h.Named("ITEM_VS_SEEKER"), 1));
        Assert.Equal(1u, h.Call("IsVsSeekerEnabled"));
        // The table layout this fixture assumes, checked against known rows
        Assert.Equal(v.Trainer("TRAINER_ROSE_1"), v.TableTrainer(0, 0));
        Assert.Equal(v.Trainer("TRAINER_ROSE_5"), v.TableTrainer(0, 4));
        Assert.Equal(game.Ids.Maps["MAP_ROUTE118"].Value, v.TableMap(0));
        Assert.Equal(v.Trainer("TRAINER_CALVIN_1"), v.TableTrainer(RematchCalvin, 0));
        Assert.Equal(v.Trainer("TRAINER_NORMAN_1"), v.TableTrainer(RematchNorman, 0));
        Assert.Equal(v.Trainer("TRAINER_SIDNEY"), v.TableTrainer(RematchSidney, 0));
        return v;
    }

    /// <summary>
    /// Route 102's Calvin (gRematchTable row REMATCH_CALVIN) through the game's own paths: the VS Seeker field task with a full
    /// charge (Task_InitVsSeekerAndCheckForTrainersOnScreen, as the item's field callback creates it), then talking to him with A
    /// and playing the rematch battle to its end.
    /// </summary>
    private static object RunCalvinRematch(ExpansionGame game, VsSeekerFixture v)
    {
        var h = v.H;
        v.Fought("TRAINER_CALVIN_1");
        h.Call("FlagSet", h.Named("FLAG_VISITED_LAVARIDGE_TOWN")); // one progress flag: the second team
        uint expected = h.Call("GetRematchTrainerIdVSSeeker", v.Trainer("TRAINER_CALVIN_1"));
        Assert.Equal(v.Trainer("TRAINER_CALVIN_2"), expected);

        h.Warp("MAP_ROUTE102", 33, 15); // the tile below Calvin (33,14), who faces down
        for (int i = 0; i < 4; i++) h.Frame(FrameHarness.Up); // turn to face him (his tile blocks the step)
        h.Until(h.Idle, "facing Calvin");
        Assert.Equal(2u, h.Call("GetPlayerFacingDirection")); // DIR_NORTH (constants/global.h enum Direction)
        uint offset = h.Named("MAP_OFFSET");
        uint calvin = h.Call("GetObjectEventIdByPosition", 33 + offset, 14 + offset, 0);
        Assert.True(calvin < h.Named("OBJECT_EVENTS_COUNT"), "no object on Calvin's tile");
        var objectLayout = game.Layout.Struct("ObjectEvent");
        uint Movement() => objectLayout.Access("movementType").ReadUInt(h.Address("gObjectEvents") + calvin * (uint)objectLayout.Size);
        uint movementBefore = Movement();

        v.Counter = VsSeekerRechargeSteps; // fully charged, no signal
        Assert.False(v.Signal);
        h.Call("CreateTask", h.Address("Task_InitVsSeekerAndCheckForTrainersOnScreen") | 1u, 80);
        for (int i = 0; i < 4; i++) h.Frame(); // the task starts and locks the field
        h.PlayUntilIdle("the VS Seeker", 6000);
        uint counterAfterUse = v.Counter, stored = v.Rematch(RematchCalvin), movementResponding = Movement();
        Assert.True(v.Signal, "the VS Seeker set no rematch signal");
        Assert.Equal(0u, counterAfterUse & 0xFF);   // using it spends the charge (VsSeekerResetInBagStepCounter)
        Assert.Equal(0u, counterAfterUse >> 8);     // and starts the signal timer at 0 (VsSeekerResetChargingStepCounter)
        // The entry holds the chosen team's position in Calvin's row (as SetRematchIdForTrainer stores it), never
        // the 16-bit trainer id, which the u8 entry truncated (328 stored as 72; TRAINER_EDWIN_1 = 512 stored as 0, "not ready")
        uint level = Enumerable.Range(1, 4).Select(j => (uint)j).FirstOrDefault(j => v.TableTrainer(RematchCalvin, (int)j) == expected, 1u);
        Assert.Equal(level, stored);
        Assert.NotEqual(movementBefore, movementResponding);
        Assert.Equal(1u, h.Call("ShouldTryRematchBattleForTrainerId", v.Trainer("TRAINER_CALVIN_1")));
        Assert.Equal(expected, h.Call("GetRematchTrainerId", v.Trainer("TRAINER_CALVIN_1"))); // with the signal set: the VS Seeker choice

        h.Frame(FrameHarness.A); // talk to him
        h.PlayUntilIdle("Calvin's rematch", 40_000);
        uint movementAfter = Movement();
        Assert.Equal(expected, v.OpponentAtBattle); // the rematch team fought is the VS Seeker's choice
        return new
        {
            expectedTeam = expected, opponentAtBattle = v.OpponentAtBattle, counterAfterUse, storedEntry = stored,
            movementBefore, movementResponding, movementAfter, entryAfterBattle = v.Rematch(RematchCalvin), signalAfterBattle = v.Signal,
            wantRematchClears = v.WantRematchClears.ToArray(), frames = h.Frames,
        };
    }

    // vs-seeker/charge-the-vs-seeker: the counter's low byte counts the player's real steps (TryStartStepBasedScript ->
    // UpdateVsSeekerStepCounter) while the bag holds the VS Seeker, saturates at 100, stops without the item, and using it spends
    // the charge. With the rematch signal on, the high byte counts steps and at 100 the signal ends: flag cleared, every
    // trainerRematches entry zeroed and EventScript_VsSeekerChargingDone run.
    private static object VerifyVsSeekerCharge(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var v = StartVsSeeker(game, binding, context, output);
        var h = v.H;
        try
        {
            ushort repel = checked((ushort)game.Ids.Vars["VAR_REPEL_STEP_COUNT"]);
            h.Warp("MAP_ROUTE101", 10, 10);
            game.Vars.Set(context, repel, 250); // the level-100 lead repels wild Pokémon while walking
            v.Counter = 0;
            int steps = v.Walk(FrameHarness.Down, 4) + v.Walk(FrameHarness.Up, 4);
            uint counted = v.Counter;
            Assert.True(steps >= 6, $"only {steps} steps walked");
            Assert.Equal((uint)steps, counted); // one per step

            v.Counter = VsSeekerRechargeSteps - 2;
            int more = v.Walk(FrameHarness.Down, 4);
            Assert.Equal(VsSeekerRechargeSteps, v.Counter); // saturates at VSSEEKER_RECHARGE_STEPS

            Assert.NotEqual(0u, h.Call("RemoveBagItem", h.Named("ITEM_VS_SEEKER"), 1));
            Assert.Equal(0u, h.Call("IsVsSeekerEnabled"));
            v.Counter = 10;
            int withoutItem = v.Walk(FrameHarness.Up, 3);
            Assert.Equal(10u, v.Counter); // no item, no charge
            Assert.NotEqual(0u, h.Call("AddBagItem", h.Named("ITEM_VS_SEEKER"), 1));

            // The signal's own timer: two steps short of expiry, with Calvin's entry marked
            game.Flags.Set(context, v.Flag);
            v.Counter = ((VsSeekerRechargeSteps - 2) << 8) | 50;
            v.SetRematch(RematchCalvin, 5);
            int expirySteps = 0;
            for (int i = 0; i < 6 && v.Signal; i++) expirySteps += v.Walk(i % 2 == 0 ? FrameHarness.Down : FrameHarness.Up, 1);
            h.PlayUntilIdle("EventScript_VsSeekerChargingDone", 3000);
            Assert.False(v.Signal);
            Assert.Equal(2, expirySteps);
            Assert.Equal(0u, v.Counter >> 8);
            Assert.Equal(52u, v.Counter & 0xFF); // the charge kept counting meanwhile
            Assert.All(v.Rematches(100), entry => Assert.Equal(0u, entry));
            Assert.Equal(1, v.ChargeDoneSpecials);

            // Using it: a full charge is spent by the field task
            var rematch = RunCalvinRematch(game, v);
            return new { stepsWalked = steps, counted, saturation = more, withoutItem, expirySteps, chargeDoneScripts = v.ChargeDoneSpecials, use = rematch };
        }
        finally { h.FreeAll(); }
    }

    // vs-seeker/choose-the-rematch-team: GetRematchTrainerIdVSSeeker over real gRematchTable rows (progress flags Lavaridge,
    // Fortree, game clear, Steven; stepping back to the last fought team; gym leaders by GetCurrentGymLeaderRematchLevel; Elite
    // Four excluded), then the team the game actually fights after the VS Seeker and talking to Calvin.
    private static object VerifyVsSeekerRematchTeam(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var v = StartVsSeeker(game, binding, context, output);
        var h = v.H;
        try
        {
            uint Choose(string trainer) => h.Call("GetRematchTrainerIdVSSeeker", v.Trainer(trainer));
            string[] progress = ["FLAG_VISITED_LAVARIDGE_TOWN", "FLAG_VISITED_FORTREE_CITY", "FLAG_SYS_GAME_CLEAR", "FLAG_DEFEATED_METEOR_FALLS_STEVEN"];
            var steps = new List<object>();
            // No progress: the first team (a "rematch" can be the original battle again)
            Assert.Equal(v.Trainer("TRAINER_ROSE_1"), Choose("TRAINER_ROSE_1"));
            steps.Add(new { progress = 0, fought = "none", team = Choose("TRAINER_ROSE_1") });
            h.Call("FlagSet", h.Named(progress[0]));
            Assert.Equal(v.Trainer("TRAINER_ROSE_1"), Choose("TRAINER_ROSE_1")); // ROSE_1 not fought yet: steps back
            v.Fought("TRAINER_ROSE_1");
            Assert.Equal(v.Trainer("TRAINER_ROSE_2"), Choose("TRAINER_ROSE_1"));
            h.Call("FlagSet", h.Named(progress[1]));
            Assert.Equal(v.Trainer("TRAINER_ROSE_2"), Choose("TRAINER_ROSE_1")); // ROSE_2 unfought: stays on the second team
            v.Fought("TRAINER_ROSE_2");
            Assert.Equal(v.Trainer("TRAINER_ROSE_3"), Choose("TRAINER_ROSE_1"));
            h.Call("FlagSet", h.Named(progress[2])); h.Call("FlagSet", h.Named(progress[3]));
            v.Fought("TRAINER_ROSE_3"); v.Fought("TRAINER_ROSE_4");
            Assert.Equal(v.Trainer("TRAINER_ROSE_5"), Choose("TRAINER_ROSE_1"));
            steps.Add(new { progress = 4, fought = "ROSE_1..4", team = Choose("TRAINER_ROSE_1") });
            Assert.Equal(0u, Choose("TRAINER_ROSE_2"));  // only a first-battle id selects a row
            Assert.Equal(h.Call("GetCurrentGymLeaderRematchLevel"), Choose("TRAINER_NORMAN_1")); // rows from REMATCH_WALLY_VR on
            Assert.Equal(0u, Choose("TRAINER_SIDNEY"));  // Elite Four rows: no VS Seeker rematch
            foreach (string flag in progress) h.Call("FlagClear", h.Named(flag));

            // Rematch ids above 255, which a u8 entry would truncate (the entry holds a team position)
            var wide = new List<object>();
            var lost = new List<object>();
            for (uint row = 0; row < RematchWallyVr; row++)
                for (int team = 0; team < 5; team++)
                {
                    uint id = v.TableTrainer(row, team);
                    if (id > 255) wide.Add(new { row, team, id, stored = id & 0xFF });
                    if (id != 0 && (id & 0xFF) == 0) lost.Add(new { row, team, id });
                }

            var rematch = RunCalvinRematch(game, v);
            return new { selection = steps, gymLeaderLevel = h.Call("GetCurrentGymLeaderRematchLevel"), idsAbove255 = wide.Count, idsAbove255Sample = wide.Take(8), idsStoredAsZero = lost, rematch };
        }
        finally { h.FreeAll(); }
    }

    // vs-seeker/reset-after-a-rematch: after the real rematch battle the game clears Calvin's entry (HandleRematchVarsOnBattleEnd ->
    // ClearTrainerWantRematchState by table row) and restores his facing movement (ClearRematchMovementByTrainerId); the u8-vs-u16
    // comparison in ClearCurrentTrainerWantRematchVsSeeker (battle_setup.c:2833-2846) is observed at its call. Leaving the map
    // runs MapResetTrainerRematches: signal flag cleared, every entry zeroed, the signal timer reset.
    private static object VerifyVsSeekerReset(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var v = StartVsSeeker(game, binding, context, output);
        var h = v.H;
        try
        {
            var rematch = RunCalvinRematch(game, v);
            Assert.Equal(0u, v.Rematch(RematchCalvin));       // cleared by table row after the battle
            Assert.NotEmpty(v.WantRematchClears);             // the battle-end clear ran
            uint offset = h.Named("MAP_OFFSET");
            uint calvin = h.Call("GetObjectEventIdByPosition", 33 + offset, 14 + offset, 0);
            var objectLayout = game.Layout.Struct("ObjectEvent");
            uint movement = objectLayout.Access("movementType").ReadUInt(h.Address("gObjectEvents") + calvin * (uint)objectLayout.Size);
            uint[] facing = [h.Named("MOVEMENT_TYPE_FACE_DOWN"), h.Named("MOVEMENT_TYPE_FACE_UP"), h.Named("MOVEMENT_TYPE_FACE_LEFT"), h.Named("MOVEMENT_TYPE_FACE_RIGHT")];
            Assert.Contains(movement, facing);                // the response movement is gone
            Assert.True(v.Signal);                            // the signal itself lasts until it expires or the map changes

            // Another entry still marked, part-way through the signal timer, then a map change
            v.SetRematch(5, 3);
            v.Counter = (40u << 8) | (v.Counter & 0xFF);
            h.Warp("MAP_OLDALE_TOWN", 10, 10);
            Assert.False(v.Signal);
            Assert.Equal(0u, v.Counter >> 8);
            Assert.All(v.Rematches(100), entry => Assert.Equal(0u, entry));
            return new { rematch, movementAfterBattle = movement, afterMapChange = new { signal = v.Signal, counter = v.Counter } };
        }
        finally { h.FreeAll(); }
    }
}
