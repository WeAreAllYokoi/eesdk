using System.Text;
using System.Text.Json;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Servers;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Battles;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Battle records (game.BattleRecords), EE_R38_VERIFY_FEATURE=c-tests/battle-records/recorder: a trainer battle runs to
    // its end against a fake server the test attaches, and the one record it saves is checked field by field. A second
    // battle runs with no recorded kind and no request and must save nothing.
    private static object VerifyBattleRecords(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var layout = game.Layout;
        FrameHarness? harness = null;
        try
        {
            string path = Path.Combine(Directory.CreateDirectory(Path.Combine(output, "battle-records-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
            var save = NativeSaveGateway.Open(path, layout.Descriptor.Identity.GameId, layout.Descriptor.Identity.RomSha1, layout.Descriptor, owner => owner != "platform:native-section");
            var encoding = ScriptEncoding.For(layout);
            new ContentRegistry(layout.Descriptor, new GameSymbols(binding), ExpansionContent.Kinds(layout.Descriptor), encoding.EncodeText, _ => { }).InstallForSdk(save.Store);
            ScriptRegistry.Install(encoding, _ => { }, Console.WriteLine, ScriptGameFunctions.For(new GameSymbols(binding, layout.Descriptor)));

            var trainer = ContentRef.Added(game.Content.Add(ExpansionContent.Trainers, "records-trainer", r =>
                r.CopyFrom(ContentRef.Base("TRAINER_CALVIN_1")).SetList("party", TrainerTeams.FromShowdown("Blissey\nLevel: 50\n- Pound\n\nWurmple\nLevel: 3\n- Tackle\n- String Shot"))));
            game.Scripts.Define("done", s => s.ReleaseAll().End());
            var battle = game.Scripts.Define("battle", s => s.TrainerBattle(
                new TrainerBattle(trainer) { LocalIdA = 2, DefeatTextA = "TEST DEFEAT", AfterWinScriptA = "done" }).End()).ToString();

            Relocations.Freeze();
            var h = harness = new FrameHarness(game, context);
            h.StartPrivateGame();
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_DRAGON_CLAW");
            // No recorded kind and no request: the battle runs and saves nothing. It goes first, because a scripted wild
            // battle started after the trainer battle's script never gives the player back control, recorded or not
            BattleRecordsHub.ResetForTests();
            var quiet = new FakeBattleRecords(new HashSet<string>(StringComparer.Ordinal));
            BattleRecordsHub.Instance.Attach(quiet);
            _ = game.BattleRecords;

            h.Warp("MAP_ROUTE101", 10, 10);
            h.StartScriptedWildBattle("SPECIES_BLISSEY", 40);
            h.PlayUntilIdle("the unrecorded wild battle", 40_000);
            Assert.Empty(quiet.Saves);

            // Route 102's own trainers are beaten, so none of them sees the player; below Calvin (33,14), facing him
            foreach (string id in new[] { "TRAINER_CALVIN_1", "TRAINER_RICK", "TRAINER_TIANA", "TRAINER_ALLEN" })
                h.Call("FlagSet", h.Named("TRAINER_FLAGS_START") + h.Named(id));
            h.Warp("MAP_ROUTE102", 33, 15);
            for (int i = 0; i < 4; i++) h.Frame(FrameHarness.Up);
            h.Until(h.Idle, "facing Calvin");

            // The server records trainer battles: the battle's one Save is checked in full
            BattleRecordsHub.ResetForTests();
            var recording = new FakeBattleRecords(new HashSet<string>(StringComparer.Ordinal) { "trainer" });
            BattleRecordsHub.Instance.Attach(recording);
            _ = game.BattleRecords;

            h.Until(h.Idle, "an idle field before the recorded battle");
            game.Scripts.Run(context, battle);
            h.Frame();
            h.PlayUntilIdle("the recorded trainer battle", 40_000);

            var record = Assert.Single(recording.Saves);
            // The record as the server would keep it, for reading after the run
            File.WriteAllText(Path.Combine(output, "battle-record.json"), record.Json);
            File.WriteAllText(Path.Combine(output, "battle-record.log"), record.ShowdownLog);
            Assert.Equal("trainer", record.Kind);
            using var parsed = JsonDocument.Parse(record.Json);
            var root = parsed.RootElement;
            Assert.Equal(1, root.GetProperty("version").GetInt32());
            Assert.Equal("trainer", root.GetProperty("kind").GetString());
            Assert.Equal("setting", root.GetProperty("reason").GetString());
            Assert.Equal("singles", root.GetProperty("type").GetString());
            // MAPSEC_ROUTE_102 is in the layout's own mapSections table, not its constants
            Assert.Equal("MAPSEC_ROUTE_102", root.GetProperty("mapSection").GetString());
            // The test's trainer is added content: its content key says which one it is, not the id composition gave it
            var trainers = root.GetProperty("trainers");
            string trainerName = Assert.Single(trainers.EnumerateArray()).GetString()!;
            Assert.False(trainerName.All(char.IsAsciiDigit), $"the added trainer is the bare id {trainerName}");
            var turns = root.GetProperty("turns");
            // Mewtwo knocks Blissey out in one Dragon Claw, then Wurmple comes in: at least a second turn and switch-in
            Assert.True(turns.GetArrayLength() >= 2, "the record has fewer than two turns");
            int turnNumber = 1;
            foreach (var turn in turns.EnumerateArray())
            {
                Assert.Equal(turnNumber++, turn.GetProperty("turn").GetInt32());
                int battlers = turn.GetProperty("battlers").GetArrayLength();
                Assert.True(battlers > 0, "a turn has no battlers");
                var choices = turn.GetProperty("choices").EnumerateArray().ToList();
                Assert.Equal(battlers, choices.Count);
                for (int battler = 0; battler < battlers; battler++)
                    Assert.Contains(choices, choice => choice.GetProperty("battler").GetInt32() == battler);
                // p1 is the even battlers; every turn the player chose a move, as the A presses do
                foreach (var choice in choices.Where(choice => choice.GetProperty("battler").GetInt32() % 2 == 0))
                {
                    Assert.True(choice.GetProperty("usedMove").GetBoolean());
                    Assert.False(string.IsNullOrEmpty(choice.GetProperty("moveName").GetString()));
                }
            }

            // The AI's chosen move is in gChosenMoveByBattler before turn order, as every battler's is
            JsonElement Turn(int number) => turns.EnumerateArray().First(turn => turn.GetProperty("turn").GetInt32() == number);
            JsonElement P2Choice(int number) => Turn(number).GetProperty("choices").EnumerateArray()
                .First(choice => choice.GetProperty("battler").GetInt32() == 1);
            Assert.Equal("Pound", P2Choice(1).GetProperty("moveName").GetString());
            Assert.Contains(P2Choice(2).GetProperty("moveName").GetString()!, new[] { "Tackle", "String Shot" });

            var p1 = root.GetProperty("sides").GetProperty("p1").GetProperty("party");
            var p2 = root.GetProperty("sides").GetProperty("p2").GetProperty("party");
            foreach (string side in new[] { "p1", "p2" })
            {
                var party = root.GetProperty("sides").GetProperty(side).GetProperty("party");
                Assert.True(party.GetArrayLength() > 0, $"{side} has no party");
                foreach (var mon in party.EnumerateArray())
                    Assert.False(string.IsNullOrEmpty(mon.GetProperty("speciesName").GetString()));
            }

            // A battler's active entry names its trainer's party slot
            var active = Turn(1).GetProperty("active");
            Assert.Equal("player", active.EnumerateArray().First(entry => entry.GetProperty("battler").GetInt32() == 0)
                .GetProperty("trainer").GetString());
            Assert.Equal("opponentA", active.EnumerateArray().First(entry => entry.GetProperty("battler").GetInt32() == 1)
                .GetProperty("trainer").GetString());
            Assert.Equal("player", p1[0].GetProperty("trainer").GetString());
            Assert.Equal("opponentA", p2[0].GetProperty("trainer").GetString());

            string outcome = root.GetProperty("outcome").GetString()!;
            Assert.Equal("p1", outcome);

            // The whole log, in SIM-PROTOCOL order: the opening switch-ins before turn 1; turn 1's moves, then Blissey's
            // damage and faint, then Wurmple's replacement switch-in; then turn 2 and Wurmple's faint; then the result.
            // The HP values come from the record itself, since the battle's damage depends on the mon's stats: a switch-in
            // shows the battler's state at the boundary it enters on.
            JsonElement Battler(int turn, int battler) => Turn(turn).GetProperty("battlers").EnumerateArray()
                .First(entry => entry.GetProperty("battler").GetInt32() == battler);
            int MewtwoHp = Battler(1, 0).GetProperty("hp").GetInt32();
            int BlisseyHp = Battler(1, 1).GetProperty("hp").GetInt32();
            int WurmpleHp = Battler(2, 1).GetProperty("hp").GetInt32();
            int MewtwoMax = Battler(1, 0).GetProperty("maxHp").GetInt32();
            int BlisseyMax = Battler(1, 1).GetProperty("maxHp").GetInt32();
            int WurmpleMax = Battler(2, 1).GetProperty("maxHp").GetInt32();
            string expected = $"""
                |player|p1|p1
                |player|p2|p2
                |teamsize|p1|{p1.GetArrayLength()}
                |teamsize|p2|{p2.GetArrayLength()}
                |gen|9
                |gametype|singles
                |start|
                |switch|p1a: Mewtwo|Mewtwo, L100|{MewtwoHp}/{MewtwoMax}
                |switch|p2a: Blissey|Blissey, L50|{BlisseyHp}/{BlisseyMax}
                |turn|1
                |move|p1a: Mewtwo|Dragon Claw|p2a: Blissey
                |-damage|p2a: Blissey|0 fnt
                |faint|p2a: Blissey
                |switch|p2a: Wurmple|Wurmple, L3|{WurmpleHp}/{WurmpleMax}
                |turn|2
                |move|p1a: Mewtwo|Dragon Claw|p2a: Wurmple
                |-damage|p2a: Wurmple|0 fnt
                |faint|p2a: Wurmple
                |win|p1

                """.ReplaceLineEndings("\n");
            Assert.Equal(expected, record.ShowdownLog);
            // Nothing heals in this battle: the player's Mewtwo only earns EVs from Blissey's defeat
            Assert.DoesNotContain("|-heal|", record.ShowdownLog);
            Assert.DoesNotContain(", M|", record.ShowdownLog);
            Assert.DoesNotContain("|poke|", record.ShowdownLog);


            return new
            {
                record = new { saveKind = record.Kind, kind = root.GetProperty("kind").GetString(), turns = turns.GetArrayLength(), outcome },
                showdownLines = record.ShowdownLog.Split('\n').Length - 1,
                unrecorded = quiet.Saves.Count,
            };
        }
        finally
        {
            harness?.FreeAll();
            BattleRecordsHub.ResetForTests();
            ScriptRegistry.Reset();
        }
    }

    private sealed class FakeBattleRecords(IReadOnlySet<string> kinds) : IServerBattleRecords
    {
        public IReadOnlySet<string> RecordedKinds { get; } = kinds;

        public List<(string Kind, string Json, string ShowdownLog)> Saves { get; } = [];

        public void Save(string kind, ReadOnlyMemory<byte> json, string showdownLog) =>
            Saves.Add((kind, Encoding.UTF8.GetString(json.Span), showdownLog));
    }
}
