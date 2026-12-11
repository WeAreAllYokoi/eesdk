using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The SDK's helpers over game functions (random numbers, trainer AI and pools, battle start, text speed, the fishing chain,
/// night music), driven on the fake game the way the game's own code calls those functions. Hook chains live for the whole
/// test run, so each function is wrapped by one test only.
/// </summary>
public sealed class GameWrapperTests
{
    private static ExpansionGame Attach(LibRecomp.Mods.Mod mod) => SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);

    private static RecompContext Registers() => new() { R13 = 0x03007E00 };

    private static void SetRng(uint a, uint b, uint c, uint counter)
    {
        Guest.U32(FakeGame.RngValue, a);
        Guest.U32(FakeGame.RngValue + 4, b);
        Guest.U32(FakeGame.RngValue + 8, c);
        Guest.U32(FakeGame.RngValue + 12, counter);
    }

    private static byte[] Rng() => Guest.At(FakeGame.RngValue, 16).ToArray();

    // src/random.c's SFC32 step, independently of the fake game
    private static uint Next(ref (uint A, uint B, uint C, uint Counter) s)
    {
        uint result = s.A + s.B + s.Counter;
        s = (s.B ^ (s.B >> 9), s.C * 9, result + ((s.C << 21) | (s.C >> 11)), s.Counter + 1);
        return result;
    }

    [Fact]
    public void DrawsComeFromTheGamesGeneratorAndASeededDrawRepeatsAndLeavesTheGamesStreamAlone()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        SetRng(0x11111111, 0x22222222, 0x33333333, 7);
        var expected = (0x11111111u, 0x22222222u, 0x33333333u, 7u);
        uint first = 0, second = 0;
        (uint, uint) seeded = default, again = default, other = default;
        byte[] before = [];
        Threads.InContext(Registers(), ctx =>
        {
            first = game.Functions.Call(ctx, "Random32").AsUInt32();
            second = game.Functions.Call(ctx, "Random32").AsUInt32();

            before = Rng();
            seeded = GameRandom.WithSeed(game, ctx, 42, next => (next(), next()));
            again = GameRandom.WithSeed(game, ctx, 42, next => (next(), next()));
            other = GameRandom.WithSeed(game, ctx, 43, next => (next(), next()));
        });

        Assert.Equal(Next(ref expected), first);
        Assert.Equal(Next(ref expected), second);
        Assert.Equal(seeded, again);
        Assert.NotEqual(seeded, other);
        var fromSeed = (0u, 0u, 42u, 1u);
        Assert.Equal((Next(ref fromSeed), Next(ref fromSeed)), seeded);
        Assert.Equal(before, Rng()); // the game's own state is back
    }

    [Fact]
    public void AWeightedIndexPassesTheWeightsToTheGameAndRefusesWeightsItCannotUse()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        FakeGame.Game.Log.Clear();
        byte index = 0;
        Threads.InContext(Registers(), ctx =>
        {
            index = GameRandom.WeightedIndex(game, ctx, [1, 9, 3]);
            Assert.Throws<ArgumentException>(() => GameRandom.WeightedIndex(game, ctx, []));
            Assert.Throws<ArgumentException>(() => GameRandom.WeightedIndex(game, ctx, [0, 0]));
            Assert.Throws<ArgumentException>(() => GameRandom.WeightedIndex(game, ctx, new byte[256]));
        });

        Assert.Equal(1, index);
        Assert.Equal(["weights 1,9,3"], FakeGame.Game.Log);
    }

    [Fact]
    public void ASeededPoolPicksTheSameMembersEveryTimeAndTheGamesStreamContinuesAsItWas()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.B));
        TrainerPools.UseSeed(game, _ => 7);
        FakeGame.Game.Log.Clear();
        SetRng(5, 6, 7, 8);
        byte[] before = Rng();

        FakeAccessors.Run("DoTrainerPartyPool");
        FakeAccessors.Run("DoTrainerPartyPool");

        var seeded = (0u, 0u, 7u, 1u);
        string draw = "pool draw " + Next(ref seeded);
        Assert.Equal([draw, draw], FakeGame.Game.Log);
        Assert.Equal(before, Rng());
    }

    [Fact]
    public void AModChoosesTheAceAndScoresMovesForTheTrainerItGaveADynamicScorer()
    {
        using var content = new ComposedContent(); // the registry the trainer flag is declared to
        var game = Attach(ModApiMod.RuntimeOf(TestMods.B));
        TrainerAi.AceSlot(game, (_, battler, slot) => battler == 1 && slot == 2 ? true : slot == 5 ? false : null);
        AiScoreQuery? seen = null;
        TrainerAi.UseDynamicScorer(game, ContentRef.Base("TRAINER_ROXANNE_1"), (query, score) =>
        {
            seen = query;
            return query.Move == 33 ? score + 5 : score;
        });
        content.Compose();

        // The trainer's row carries AI_FLAG_DYNAMIC_FUNC, so its battles call AI_DynamicFunc
        Assert.Equal((ulong)AiFlag.DynamicFunc, content.Game.Trainers["TRAINER_ROXANNE_1"].AiFlags & (ulong)AiFlag.DynamicFunc);

        Assert.Equal(1u, FakeAccessors.Run("IsAceMon", 1, 2).R0);  // the mod's ace
        Assert.Equal(0u, FakeAccessors.Run("IsAceMon", 1, 5).R0);  // the game would say 5
        Assert.Equal(0u, FakeAccessors.Run("IsAceMon", 1, 3).R0);  // left to the game
        Assert.Equal(0u, FakeAccessors.Run("IsAceMon", 0, 5).R0);  // slot 5 refused for every battler

        Assert.Equal(105u, FakeAccessors.Run("AI_DynamicFunc", 1, 0, 33, 100).R0);
        Assert.Equal(new AiScoreQuery(1, 0, 33, -1), seen);
        Assert.Equal(100u, FakeAccessors.Run("AI_DynamicFunc", 1, 0, 52, 100).R0);
    }

    [Fact]
    public void StartingStatusesAreQueuedByTheirNamesWithTheBuildsValues()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        FakeGame.Game.Log.Clear();
        Threads.InContext(Registers(), ctx =>
        {
            BattleStart.QueueStartingStatus(game, ctx, "STARTING_STATUS_ELECTRIC_TERRAIN");
            BattleStart.QueueStartingStatus(game, ctx, ["weatherRain", "STARTING_STATUS_TRICK_ROOM", "STARTING_STATUS_TOXIC_SPIKES_OPPONENT_L2"]);
            Assert.Throws<KeyNotFoundException>(() => BattleStart.QueueStartingStatus(game, ctx, ["weatherRain", "STARTING_STATUS_NOT_A_STATUS"]));
            Assert.Throws<ArgumentNullException>(() => BattleStart.QueueStartingStatus(game, ctx, (IEnumerable<string>)null!));
            Assert.Throws<ArgumentNullException>(() => BattleStart.QueueStartingStatus(game, null!, ["weatherRain"]));
        });

        // Electric Terrain is the first of the enum; Trick Room follows the 8 terrains; rain is 48 in the pinned source's order
        Assert.Equal(["starting status 0", "starting status 48", "starting status 8", "starting status 39"], FakeGame.Game.Log);
    }

    [Fact]
    public void StatStagesAreSetOnABattlersFirstEntranceOfEachBattle()
    {
        const uint BattleMons = 0x02030000; // where BehaviourTests bind the battlers too
        FakeAccessors.Reset();
        BattleLayout.Bind(ApiDescriptors.Load(Target.GameId), BattleMons);
        var game = Attach(ModApiMod.RuntimeOf(TestMods.B));
        BattleStart.StatStages(game, battler => battler == 1 ? new Dictionary<BattleStat, int> { [BattleStat.Attack] = 8, [BattleStat.Speed] = 4 } : null);
        FakeGame.Game.Log.Clear();

        // The opening Pokémon: as the events before the first turn start, before any of them runs
        Memory.Write8(FakeGame.BattlersCount, 2);
        FakeAccessors.Run("TryDoEventsBeforeFirstTurn");
        Assert.Equal((8, 4, 0), (Battle.Battler(1).StatStage(BattleStat.Attack), Battle.Battler(1).StatStage(BattleStat.Speed), Battle.Battler(0).StatStage(BattleStat.Attack)));

        // Once per battle: later frames of the first turn's events and a switch back in keep what the battle did
        Battle.Battler(1).SetStatStage(BattleStat.Attack, 6);
        FakeAccessors.Run("TryDoEventsBeforeFirstTurn");
        FakeAccessors.Run("SwitchInClearSetData", 1, 0);
        Assert.Equal(6, Battle.Battler(1).StatStage(BattleStat.Attack));

        // The battle ends; in the next one, a battler that switches in gets them then
        Memory.Write8(FakeAccessors.InBattleByte, 0x02);
        FakeAccessors.Run("ReturnFromBattleToOverworld");
        Battle.Battler(1).SetStatStage(BattleStat.Attack, 6);
        FakeAccessors.Run("SwitchInClearSetData", 1, 0);
        Assert.Equal(8, Battle.Battler(1).StatStage(BattleStat.Attack));
        Assert.Equal(["first turn", "first turn", "switch in 1", "switch in 1"], FakeGame.Game.Log);
    }

    [Fact]
    public void AForcedTextSpeedReachesTheGettersAndTheirTablesUntilTheModStops()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        int? forced = null;
        TextSpeed.Force(game, _ => forced);

        // As in build 46, the getters reach the speed through GetPlayerTextSpeed.part.0, not GetPlayerTextSpeed (TestSupport)
        (uint, uint, uint, uint, uint) Read() => (FakeAccessors.Run("GetPlayerTextSpeed").R0, FakeAccessors.Run("GetPlayerTextSpeedDelay").R0,
            FakeAccessors.Run("GetPlayerTextSpeedModifier").R0, FakeAccessors.Run("GetPlayerTextScrollSpeed").R0, FakeAccessors.Run("IsPlayerTextSpeedInstant").R0);

        Assert.Equal((1u, 4u, 2u, 2u, 0u), Read()); // the player's speed
        forced = 3;
        Assert.Equal((3u, 0u, 8u, 6u, 1u), Read()); // instant: the tables' entries for it
        forced = 0;
        Assert.Equal((0u, 8u, 1u, 1u, 0u), Read());
        forced = null;
        Assert.Equal((1u, 4u, 2u, 2u, 0u), Read());
        Assert.Throws<ArgumentOutOfRangeException>(() => { forced = 4; FakeAccessors.Run("GetPlayerTextSpeedDelay"); });
    }

    [Fact]
    public void SpriteTextIsPrintedByTheGamesPrinterInTheCharmap()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        FakeGame.Game.Log.Clear();
        bool printed = false;
        Threads.InContext(Registers(), ctx =>
        {
            printed = game.SpriteText.Print(ctx, spriteId: 7, fontId: 1, "Hi!", x: 4, y: 2);
            Assert.Throws<ArgumentOutOfRangeException>(() => game.SpriteText.Print(ctx, 300, 1, "x"));
        });
        Assert.True(printed);
        // "Hi!" in the charmap is C2 DD AB; speed 0 prints at once, so no callback
        Assert.Equal(["sprite text 7 1 at 4,2 speed 0 callback 0 text C2 DD AB"], FakeGame.Game.Log);
    }

    [Fact]
    public void TheFishingStreakIsReadAndEachAdvanceReported()
    {
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        var seen = new List<int>();
        FishingChain.OnAdvanced(game, (_, streak) => seen.Add(streak));
        Guest.U8(FakeGame.FishingStreak, 19);
        Assert.Equal(19, FishingChain.Streak(game));

        FakeAccessors.Run("UpdateChainFishingStreak");
        Guest.U8(FakeGame.FishingStreak, 255);
        FakeAccessors.Run("UpdateChainFishingStreak"); // the game saturates at 255
        Guest.U8(FakeGame.FishingStreak, 0);           // a reset is a direct write: no report

        Assert.Equal([20, 255], seen);
        Assert.Equal(0, FishingChain.Streak(game));
    }

    [Fact]
    public void AMapGivenANightSongPlaysItOnlyAtNight()
    {
        const uint Warp = 0x02020240;
        var game = Attach(ModApiMod.RuntimeOf(TestMods.A));
        var music = NightMusic.Use(game).Set(new MapId(0, 9), 0x150).Set(new MapId(0, 10), 0x151).Set(new MapId(0, 10), 0);
        Guest.U32(Warp + (uint)FakeGame.Layout.Struct("WarpData")["mapId"].Offset, new MapId(0, 9).Value);   // one 32-bit mapId

        Guest.U8(FakeGame.TimeOfDay, 3); // TIME_NIGHT
        Assert.Equal(0x150u, FakeAccessors.Run("GetLocationMusic", Warp).R0);
        Guest.U8(FakeGame.TimeOfDay, 1); // TIME_DAY
        Assert.Equal(0x100u, FakeAccessors.Run("GetLocationMusic", Warp).R0);

        // A map without a night song, and one whose song was taken back, keep the game's
        Guest.U8(FakeGame.TimeOfDay, 3);
        Guest.U32(Warp + (uint)FakeGame.Layout.Struct("WarpData")["mapId"].Offset, new MapId(0, 10).Value);
        Assert.Equal(0x100u, FakeAccessors.Run("GetLocationMusic", Warp).R0);
        Assert.Throws<ArgumentOutOfRangeException>(() => music.Set(new MapId(0, 9), 0x10000));
    }
}
