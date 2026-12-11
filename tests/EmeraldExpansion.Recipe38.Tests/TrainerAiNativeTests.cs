using System.Diagnostics;
using ADMG101.ModApi.Content;
using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string MaxAiShowdownTeam = """
        Garchomp @ Life Orb
        Level: 50
        EVs: 252 Atk / 4 SpD / 252 Spe
        Jolly Nature
        - Earthquake
        - Dragon Claw
        - Swords Dance
        - Fire Fang

        Metagross @ Leftovers
        Level: 50
        EVs: 252 HP / 252 Atk / 4 SpD
        Adamant Nature
        - Meteor Mash
        - Zen Headbutt
        - Earthquake
        - Bullet Punch

        Gyarados @ Leftovers
        Level: 50
        EVs: 252 Atk / 4 SpD / 252 Spe
        Jolly Nature
        - Waterfall
        - Dragon Dance
        - Ice Fang
        - Earthquake

        Gengar @ Focus Sash
        Level: 50
        EVs: 252 SpA / 4 SpD / 252 Spe
        Timid Nature
        - Shadow Ball
        - Sludge Bomb
        - Thunderbolt
        - Focus Blast

        Scizor @ Leftovers
        Level: 50
        EVs: 252 HP / 252 Atk / 4 SpD
        Adamant Nature
        - Bullet Punch
        - U-turn
        - Swords Dance
        - Roost

        Tyranitar @ Leftovers
        Level: 50
        EVs: 252 Atk / 4 SpD / 252 Spe
        Jolly Nature
        - Stone Edge
        - Crunch
        - Earthquake
        - Dragon Dance
        """;

    private sealed record AiDecisionTiming(uint Battler, double Microseconds);
    private sealed record EnemyPartyMember(int Slot, uint Species, uint Level);
    private sealed record ConfigReadings(uint PredictSwitchChance, uint SmartSwitchingOmniscient, uint PpStallDisregardMovePercentage);

    private static object VerifyMaxAiTiming(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        string variant = Environment.GetEnvironmentVariable("EE_R38_TRAINER_AI_VARIANT") is { Length: > 0 } value
            ? value
            : "max";
        if (variant is not ("max" or "default" or "size"))
        {
            throw new InvalidOperationException($"Unsupported EE_R38_TRAINER_AI_VARIANT '{variant}'; expected 'max', 'default' or 'size'.");
        }

        InstallPrivateRegistry(game, binding, output, "trainer-ai-" + variant);

        var calvin = ContentRef.Base("TRAINER_CALVIN_1");
        var team = TrainerTeams.FromShowdown(MaxAiShowdownTeam);
        if (variant is "max" or "size")
        {
            game.Content.Patch(ExpansionContent.Trainers, calvin, t => t
                .WithAiFlags(AiFlag.SmartTrainer | AiFlag.PredictSwitch | AiFlag.PredictIncomingMon | AiFlag.PredictMove
                    | AiFlag.TryTo2Hko | AiFlag.HpAware | AiFlag.AcePokemon)
                .SetList("party", team));
            game.Config.ConfigureForTrainer(calvin, "PREDICT_SWITCH_CHANCE", 100);
            game.Config.ConfigureNamedForTrainer(calvin, "SMART_SWITCHING_OMNISCIENT", "TRUE");
            game.Config.ConfigureForTrainer(calvin, "PP_STALL_DISREGARD_MOVE_PERCENTAGE", 100);
            // max: six against six, 25 levels below the player's highest, so the battle runs long enough to time many decisions.
            // size: the party cut to the player's one able Pokémon, keeping the ace.
            TrainerScaling.Scale(game, calvin, variant == "max"
                ? new PartyScaling(LevelRule.PlayerHighest, -25)
                : new PartyScaling(LevelRule.PlayerHighest, MatchPartySize: true));
        }
        else
        {
            game.Content.Patch(ExpansionContent.Trainers, calvin, t => t.SetList("party", team));
        }

        Relocations.Freeze();

        var h = new FrameHarness(game, context);
        try
        {
            // Several battles in one process: the first pays for compiling the AI's code, as a server's first battle does;
            // the later ones show the time a running server sees
            int battleCount = int.TryParse(Environment.GetEnvironmentVariable("EE_R38_TRAINER_AI_BATTLES"), out int n) && n > 0 ? n : 3;
            // Decisions timed per battle; after that the battle is brought to its end (see below)
            const int TimedDecisions = 20;
            var decisions = new List<AiDecisionTiming>();
            var battleFrameMicroseconds = new List<double>();
            ConfigReadings? inBattleConfig = null;
            List<EnemyPartyMember>? enemyParty = null;
            uint playerHighestLevel = 0;

            game.Functions.Wrap("ComputeAiBattlerDecisions", (ctx, next) =>
            {
                if (inBattleConfig is null)
                {
                    inBattleConfig = ReadAiConfig(game, ctx);
                    // The battle's parties as the AI first sees them: by now the game has counted them. A slot holds a
                    // Pokémon when its species is set (scaling zeroes the slots it removes).
                    uint levelData = h.Named("MON_DATA_LEVEL"), speciesData = h.Named("MON_DATA_SPECIES");
                    enemyParty = [];
                    playerHighestLevel = 0;
                    for (uint i = 0; i < h.Named("PARTY_SIZE"); i++)
                    {
                        uint species = game.Functions.Call(ctx, "GetMonData2", h.EnemyMon(i), speciesData).Value;
                        if (species != 0) enemyParty.Add(new EnemyPartyMember((int)i, species, game.Functions.Call(ctx, "GetMonData2", h.EnemyMon(i), levelData).Value));
                        uint playerSpecies = game.Functions.Call(ctx, "GetMonData2", h.PlayerMon(i), speciesData).Value;
                        if (playerSpecies != 0) playerHighestLevel = Math.Max(playerHighestLevel, game.Functions.Call(ctx, "GetMonData2", h.PlayerMon(i), levelData).Value);
                    }
                }

                uint battler = ctx.Argument(0);
                long start = Stopwatch.GetTimestamp();
                next();
                if (decisions.Count < TimedDecisions) decisions.Add(new AiDecisionTiming(battler, Stopwatch.GetElapsedTime(start).TotalMicroseconds));
            });

            game.Functions.Wrap("BattleMainCB2", (_, next) =>
            {
                long start = Stopwatch.GetTimestamp();
                next();
                battleFrameMicroseconds.Add(Stopwatch.GetElapsedTime(start).TotalMicroseconds);
            });

            h.StartPrivateGame();
            // The lead uses Dragon Claw, which nothing on Calvin's team is immune to. max and default give the player a full
            // party of six, so the AI weighs six Pokémon on each side; size gives one, so Calvin keeps only his ace.
            // Battle style SET, so the game doesn't offer a switch (into the party menu) when Calvin's Pokémon faints
            var battleStyle = game.Layout.Access("SaveBlock2", "optionsBattleStyle");
            uint styleByte = battleStyle.AddressIn(Memory.Read32(h.Address("gSaveBlock2Ptr")));
            Memory.Write8(styleByte, (byte)(Memory.Read8(styleByte) | (1 << battleStyle.Field!.BitShift)));
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_DRAGON_CLAW");
            if (variant != "size")
                foreach (string species in new[] { "SPECIES_SWAMPERT", "SPECIES_GARDEVOIR", "SPECIES_BRELOOM", "SPECIES_SALAMENCE", "SPECIES_MILOTIC" })
                    h.GiveMon(species, 100);
            uint calvinId = (uint)game.Ids.Trainers["TRAINER_CALVIN_1"];

            var battles = new List<object>();
            for (int battle = 0; battle < battleCount; battle++)
            {
                decisions.Clear();
                battleFrameMicroseconds.Clear();
                inBattleConfig = null;
                enemyParty = null;
                // Each battle as the first: Calvin unbeaten, the player's party healed
                h.Call("ClearTrainerFlag", calvinId);
                h.Call("HealPlayerParty");
                h.Warp("MAP_ROUTE102", 33, 15);
                for (int i = 0; i < 4; i++) h.Frame(FrameHarness.Up);

                // An unbeaten Calvin spots the player as they turn to him and starts his own approach, which waits for a
                // button; if he hasn't (the field is idle), talking to him starts the battle instead
                long framesBefore = h.Frames;
                long battleStart = Stopwatch.GetTimestamp();
                if (h.Idle()) h.Frame(FrameHarness.A);
                // The player's lead never faints or runs out of Dragon Claw, so no party menu opens and A always picks it.
                // Calvin's steel types resist it and heal, so once the decisions are timed his active Pokémon is held at
                // 1 HP and the battle ends.
                var hp = game.Layout.Access("BattlePokemon", "hp");
                // Gengar's Cursed Body can disable Dragon Claw, which A would then pick forever: the lead's Disable is cleared
                var disabled = game.Layout.Struct("Volatiles")["disabledMove"];
                uint disabledOffset = (uint)(game.Layout.Struct("BattlePokemon")["volatiles"].Offset + disabled.Offset);
                uint disabledMask = ((1u << disabled.BitCount) - 1) << disabled.BitShift;
                h.PlayUntilIdle("Calvin's battle", 60_000, () =>
                {
                    if (!h.OnCallback("BattleMainCB2")) return;
                    uint lead = h.BattleMon(0);
                    Memory.Write16(hp.AddressIn(lead), (ushort)h.BattleMonField(0, "maxHP"));
                    Memory.Write8(game.Layout.Access("BattlePokemon", "pp").ElementAddress(lead, 0), 15);
                    Memory.Write32(lead + disabledOffset, Memory.Read32(lead + disabledOffset) & ~disabledMask);
                    if (decisions.Count >= TimedDecisions && h.BattleMonField(1, "hp") > 1) Memory.Write16(hp.AddressIn(h.BattleMon(1)), 1);
                });
                double battleSeconds = Stopwatch.GetElapsedTime(battleStart).TotalSeconds;
                long battleFrames = h.Frames - framesBefore;

                var afterBattleConfig = ReadAiConfig(game, context);
                uint outcome = Memory.Read8(h.Address("gBattleOutcome"));

                Assert.NotEmpty(decisions);
                Assert.NotEqual(0u, outcome);
                Assert.NotNull(enemyParty);
                Assert.Equal(100u, playerHighestLevel);
                if (variant is "max" or "size")
                {
                    Assert.Equal(new ConfigReadings(100, 1, 100), inBattleConfig);
                    Assert.Equal(new ConfigReadings(50, 0, 50), afterBattleConfig);
                }
                else
                {
                    Assert.Equal(new ConfigReadings(50, 0, 50), inBattleConfig);
                }

                if (variant == "size")
                {
                    Assert.Single(enemyParty!);
                    Assert.Equal(100u, enemyParty![0].Level);
                    Assert.Equal((uint)game.Ids.Species["SPECIES_TYRANITAR"], enemyParty[0].Species); // the ace, last, is kept
                }
                else
                {
                    Assert.Equal(6, enemyParty!.Count);
                    // max: the player's highest, 100, less 25; default: the level the team is written at
                    Assert.All(enemyParty, mon => Assert.Equal(variant == "max" ? 75u : 50u, mon.Level));
                }

                battles.Add(new
                {
                    battle = battle + 1,
                    decisionCount = decisions.Count,
                    decisionMicroseconds = SummarizeMicroseconds([.. decisions.Select(d => d.Microseconds)]),
                    decisions = decisions.Select(d => new { battler = d.Battler, microseconds = d.Microseconds }).ToArray(),
                    battleMainCb2Microseconds = SummarizeMicroseconds([.. battleFrameMicroseconds]),
                    configDuringBattle = inBattleConfig,
                    configAfterBattle = afterBattleConfig,
                    enemyParty = new { count = enemyParty.Count, playerHighestLevel, members = enemyParty },
                    outcome,
                    frames = battleFrames,
                    seconds = battleSeconds,
                });
            }

            return new { variant, battles };
        }
        finally
        {
            h.FreeAll();
        }
    }

    private static ConfigReadings ReadAiConfig(ExpansionGame game, ADMG101.ModApi.Guest.GuestContext context) => new(
        game.Config.Current(context, "PREDICT_SWITCH_CHANCE"),
        game.Config.Current(context, "SMART_SWITCHING_OMNISCIENT"),
        game.Config.Current(context, "PP_STALL_DISREGARD_MOVE_PERCENTAGE"));

    private static object SummarizeMicroseconds(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return new { count = 0, mean = 0.0, p50 = 0.0, p95 = 0.0, max = 0.0 };
        }

        double[] sorted = [.. values.Order()];
        return new
        {
            count = values.Count,
            mean = sorted.Average(),
            p50 = Percentile(sorted, 0.50),
            p95 = Percentile(sorted, 0.95),
            max = sorted[^1],
        };
    }

    private static double Percentile(double[] sorted, double p)
    {
        int index = Math.Clamp((int)Math.Ceiling(p * sorted.Length) - 1, 0, sorted.Length - 1);
        return sorted[index];
    }
}
