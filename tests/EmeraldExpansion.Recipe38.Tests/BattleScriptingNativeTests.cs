using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using LibRecomp.Mods;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Battle scripting (dynamic-trainers, battle-types, slides, nameboxes, dynamic-ai, ai-flags, custom-moves): every feature
    // runs the game's own field and battle code on a private save, started from a mod script the SDK built, and played with A
    // presses to the end. Texts are test strings only.
    private static readonly string[] BattleScriptingFeatures =
    [
        "dynamic-trainers/trainer-introduction-and-music", "dynamic-trainers/face-and-reveal-actions", "dynamic-trainers/battle-and-rematch-steps",
        "dynamic-trainers/healing-and-post-battle-actions", "dynamic-trainers/compose-and-retain-script-steps",
        "battle-types/multi-battles", "battle-types/one-against-two-battles", "battle-types/two-against-one-battles",
        "slides/opening-battle-message", "slides/reaction-to-a-hit", "slides/message-before-a-transformation", "slides/custom-slide-conditions",
        "nameboxes/npc-trainer-and-pokenav-variants",
        "dynamic-ai/per-battle-move-scorer", "dynamic-ai/per-battle-switching-callback", "dynamic-ai/reset-temporary-ai-behavior",
        "ai-flags/add-an-ai-behavior",
        "custom-moves/two-turn-attacks", "custom-moves/semi-invulnerable-attack-phases",
    ];

    private const int Route102CalvinLocalId = 2;          // data/maps/Route102/map.json: the second object (33,14), facing down, sight 3
    private const uint DirSouth = 1, DirNorth = 2;          // include/constants/global.h enum Direction

    // What the mod defines before the game starts, and what the run records
    private sealed class BattleScripting(ExpansionGame game, ExpansionGame other, string feature)
    {
        public ExpansionGame Game => game;
        public ExpansionGame Other => other;
        public string Feature => feature;
        public Dictionary<string, ContentKey> Trainers { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ContentKey> Content { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Scripts { get; } = new(StringComparer.Ordinal);
        public List<string> Events { get; } = [];
        public List<string> FlagChanges { get; } = [];
        public List<(TrainerScriptKind Kind, string[] Before, string[] After, string? Refusal)> Compositions { get; } = [];
        public List<uint> Songs { get; } = [];
        public List<object> Battles { get; } = [];
        public List<string> Slides { get; } = [];
        public Dictionary<string, object?> Facts { get; } = new(StringComparer.Ordinal);
        public BattleAiRequest? Scorer, Switching;
        public List<BattleAiScoreQuery> Queries { get; } = [];
        public List<BattleAiSwitchQuery> SwitchQueries { get; } = [];
        public AiFlag ModFlag;

        public ContentKey AddTrainer(string name, string copyOf, string team, AiFlag flags = AiFlag.None, string? trainerName = null)
        {
            var key = game.Content.Add(ExpansionContent.Trainers, name, r =>
            {
                r.CopyFrom(ContentRef.Base(copyOf)).SetList("party", TrainerTeams.FromShowdown(team));
                if (flags != AiFlag.None) r.WithAiFlags(flags);
                if (trainerName is not null) r.SetText("trainerName", trainerName);
            });
            Trainers[name] = key;
            return key;
        }

        public ContentRef Trainer(string name) => ContentRef.Added(Trainers[name]);

        public string Define(string name, Action<ScriptBuilder> build) => Scripts[name] = game.Scripts.Define(name, build).ToString();

        /// <summary>A talk battle against <paramref name="trainer"/> through Calvin's object, ending with the field released after a win.</summary>
        public TrainerBattle Battle(ContentRef trainer) => new(trainer) { LocalIdA = Route102CalvinLocalId, DefeatTextA = "TEST DEFEAT", AfterWinScriptA = "done" };

        public ScriptNative Mark(string label) => game.Scripts.Native("mark-" + label, _ => Events.Add("script:" + label));
    }

    private static object VerifyBattleScripting(ExpansionGame game, ExpansionGame other, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var layout = game.Layout;
        FrameHarness? harness = null;
        try
        {
            // The content registry, with the game's text encoding for the added trainers' names and texts
            string path = Path.Combine(Directory.CreateDirectory(Path.Combine(output, "battle-scripting-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
            var save = NativeSaveGateway.Open(path, layout.Descriptor.Identity.GameId, layout.Descriptor.Identity.RomSha1, layout.Descriptor, owner => owner != "platform:native-section");
            var encoding = ScriptEncoding.For(layout);
            new ContentRegistry(layout.Descriptor, new GameSymbols(binding), ExpansionContent.Kinds(layout.Descriptor), encoding.EncodeText, _ => { }).InstallForSdk(save.Store);
            // Scripts compose after content (as the host installs them), so trainerbattle can name added trainers
            ScriptRegistry.Install(encoding, _ => { }, Console.WriteLine, ScriptGameFunctions.For(new GameSymbols(binding, layout.Descriptor)));

            var t = new BattleScripting(game, other, feature);
            DefineBattleScripting(t);
            Relocations.Freeze();
            var h = harness = new FrameHarness(game, context);
            ObserveBattleScripting(t, h);
            h.StartPrivateGame();
            object result;
            try
            {
                result = RunBattleScripting(t, h, context);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // What the run saw before it failed, beside the failure
                Console.WriteLine($"events: {string.Join(", ", t.Events)}");
                Console.WriteLine($"compositions: {string.Join(" | ", t.Compositions.Select(c => $"{c.Kind} [{string.Join(",", c.Before)}] -> [{string.Join(",", c.After)}] refusal={c.Refusal}"))}");
                Console.WriteLine($"battle records: {System.Text.Json.JsonSerializer.Serialize(t.Battles)}");
                Console.WriteLine($"battles: {t.Battles.Count}, slides: {string.Join(" | ", t.Slides)}, frames: {h.Frames}, asserts: {string.Join(" | ", h.Asserts)}");
                throw;
            }
            Assert.Empty(h.Asserts);
            return new { result, events = t.Events, compositions = t.Compositions.Select(c => new { kind = c.Kind.ToString(), before = c.Before, after = c.After, refusal = c.Refusal }),
                songs = t.Songs, battles = t.Battles, slides = t.Slides, facts = t.Facts, frames = h.Frames };
        }
        finally
        {
            harness?.FreeAll();
            ScriptRegistry.Reset();
        }
    }

    // Test-only teams: weak opponents a level-100 Mewtwo beats in a few A presses, unless a feature needs a battle that lasts
    private const string WeakTeam = "Wurmple\nLevel: 3\n- Tackle\n- String Shot";
    private const string GrowlTeam = "Zigzagoon\nLevel: 20\n- Tackle\n- Growl";
    private const string TwoMonTeam = "Wurmple\nLevel: 3\n- Tackle\n\nPoochyena\nLevel: 3\n- Tackle";
    private const string SturdyTeam = "Blissey\nLevel: 100\n- Growl\n- Tail Whip";

    private static void DefineBattleScripting(BattleScripting t)
    {
        var game = t.Game;
        var scripts = game.Scripts;
        t.Define("done", s => s.ReleaseAll().End());
        switch (t.Feature)
        {
            case "dynamic-trainers/trainer-introduction-and-music":
                t.AddTrainer("intro", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("quiet", "TRAINER_CALVIN_1", WeakTeam);
                t.Define("intro", s => s.TrainerBattle(t.Battle(t.Trainer("intro")) with { IntroTextA = "TEST INTRO A" }).End());
                t.Define("quiet", s => s.TrainerBattle(t.Battle(t.Trainer("quiet")) with { PlayMusicA = false }).End());
                game.TrainerScripts.Compose(_ => { }); // observes the game's own steps, changes nothing
                // Build 46 sets an added trainer's defeat flag (0x10000 and up) with FlagSet(u32): FlagChanged reports that id
                game.Events.FlagChanged += e => t.FlagChanges.Add($"{e.Function} 0x{e.Id:X} {e.Name ?? "-"} {e.OldValue}->{e.NewValue}");
                game.TrainerScripts.Composed += (kind, before, c) => t.Compositions.Add((kind, [.. before.Select(s => s.ToString())], [.. c.Steps.Select(s => s.ToString())], c.Refusal));
                break;
            case "dynamic-trainers/face-and-reveal-actions":
                t.AddTrainer("faces", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("still", "TRAINER_CALVIN_1", WeakTeam);
                t.Define("wave", s => s.CallNative(t.Mark("wave")).Return());
                t.Define("faces", s => s.TrainerBattle(t.Battle(t.Trainer("faces"))).End());
                t.Define("still", s => s.TrainerBattle(t.Battle(t.Trainer("still")) with { FacePlayer = false }).End());
                // After the reveal (talk) or the walk up (approach), a step of the mod's own runs
                game.TrainerScripts.Compose(c =>
                {
                    if (c.Has(TrainerSnippet.RevealTrainer)) c.InsertAfter(TrainerSnippet.RevealTrainer, "wave");
                    else if (c.Has(TrainerSnippet.TrainerApproach)) c.InsertAfter(TrainerSnippet.TrainerApproach, "wave");
                });
                game.TrainerScripts.Composed += (kind, before, c) => t.Compositions.Add((kind, [.. before.Select(s => s.ToString())], [.. c.Steps.Select(s => s.ToString())], c.Refusal));
                break;
            case "dynamic-trainers/battle-and-rematch-steps":
                t.AddTrainer("beaten", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("replaced", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("pair", "TRAINER_CALVIN_1", WeakTeam);
                t.Define("special-battle", s => s.CallNative(t.Mark("special-battle")).Return());
                // Continuation (already beaten): what runs instead of a battle
                t.Define("beaten", s => s.TrainerBattle(t.Battle(t.Trainer("beaten")))
                    .CallNative(t.Mark("beaten-talk")).ReleaseAll().End());
                t.Define("replaced", s => s.TrainerBattle(t.Battle(t.Trainer("replaced"))).End());
                t.Define("rematch", s => s.TrainerBattle(t.Battle(ContentRef.Base("TRAINER_CALVIN_1")) with { Rematch = true })
                    .CallNative(t.Mark("not-ready")).ReleaseAll().End());
                t.Define("double", s => s.TrainerBattle(t.Battle(t.Trainer("pair")) with { Double = true, CannotBattleText = "TEST TOO FEW" }).End());
                game.TrainerScripts.Compose(c =>
                {
                    uint opponent = game.Layout.Access("_TrainerBattleParameter", "opponentA").ReadUInt(game.Symbols.Address("gTrainerBattleParameter"));
                    if (c.Has(TrainerSnippet.DoTrainerBattle) && opponent == ResolveTrainer(t, "replaced")) c.Replace(TrainerSnippet.DoTrainerBattle, "special-battle");
                });
                game.TrainerScripts.Composed += (kind, before, c) => t.Compositions.Add((kind, [.. before.Select(s => s.ToString())], [.. c.Steps.Select(s => s.ToString())], c.Refusal));
                break;
            case "dynamic-trainers/healing-and-post-battle-actions":
                t.AddTrainer("healer", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("continues", "TRAINER_CALVIN_1", WeakTeam);
                t.Define("heal", s => s.MsgBox("TEST HEAL").CallGameScript("Common_EventScript_OutOfCenterPartyHeal").Return());
                t.Define("after-win", s => s.CallNative(t.Mark("after-win")).CallGameScript("Common_EventScript_OutOfCenterPartyHeal").ReleaseAll().End());
                t.Define("healer", s => s.TrainerBattle(t.Battle(t.Trainer("healer")) with { AfterWinScriptA = "after-win" }).End());
                t.Define("continues", s => s.TrainerBattle(t.Battle(t.Trainer("continues")) with { ContinueScript = true })
                    .CallNative(t.Mark("continuation")).ReleaseAll().End());
                game.TrainerScripts.Compose(c =>
                {
                    if (c.Kind == TrainerScriptKind.Talk && c.Has(TrainerSnippet.DoTrainerBattle)) c.InsertBefore(TrainerSnippet.DoTrainerBattle, "heal");
                });
                game.TrainerScripts.Composed += (kind, before, c) => t.Compositions.Add((kind, [.. before.Select(s => s.ToString())], [.. c.Steps.Select(s => s.ToString())], c.Refusal));
                break;
            case "dynamic-trainers/compose-and-retain-script-steps":
            {
                t.AddTrainer("composed", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("deep", "TRAINER_CALVIN_1", WeakTeam);
                t.Define("first", s => s.CallNative(t.Mark("first")).Return());
                t.Other.Scripts.Define("second", s => s.CallNative(t.Other.Scripts.Native("mark-second", _ => t.Events.Add("script:second"))).Return());
                t.Define("composed", s => s.TrainerBattle(t.Battle(t.Trainer("composed"))).End());
                // A battle started 12 calls deep: its 7 steps fill the context (19), so a step more does not fit
                t.Define("deep-battle", s => s.TrainerBattle(t.Battle(t.Trainer("deep")) with { PlayMusicA = true }).End());
                for (int depth = 11; depth >= 0; depth--)
                {
                    string next = depth == 11 ? "deep-battle" : $"deep-{depth + 1}";
                    t.Define($"deep-{depth}", s => s.Call(next).ReleaseAll().End());
                }

                // Mod A inserts after the lock; mod B, moved above A in the list, sees A's step and inserts before the battle
                game.TrainerScripts.Compose(c =>
                {
                    if (c.Has(TrainerSnippet.DoTrainerBattle)) c.InsertAfter(TrainerSnippet.Lock, "first");
                });
                ModManager.SetIndex(t.Other.Mod.Manifest.Id, 0); // before B's composer goes in: B's wraps A's
                t.Other.TrainerScripts.Compose(c =>
                {
                    t.Facts["secondComposerSawFirst"] = c.Steps.Any(s => s.Script?.ToString() == t.Scripts["first"]);
                    if (c.Has(TrainerSnippet.DoTrainerBattle)) c.InsertBefore(TrainerSnippet.DoTrainerBattle, "native-proof-b:second");
                });
                // Each mod sees its own composition: A's (inner, first) then B's (outer, the final steps)
                game.TrainerScripts.Composed += (kind, before, c) => t.Compositions.Add((kind, [.. before.Select(s => s.ToString())], [.. c.Steps.Select(s => s.ToString())], c.Refusal));
                t.Other.TrainerScripts.Composed += (kind, before, c) => t.Compositions.Add((kind, [.. before.Select(s => s.ToString())], [.. c.Steps.Select(s => s.ToString())], c.Refusal));
                break;
            }
            case "battle-types/multi-battles":
                t.AddTrainer("multi-a", "TRAINER_CALVIN_1", TwoMonTeam);
                t.AddTrainer("multi-b", "TRAINER_ROSE_1", TwoMonTeam);
                t.Define("multi", s => s.LockAll().StartMultiBattle(new MultiBattle(MultiBattleFormat.TwoVsTwo, t.Trainer("multi-a"), Partner(game, "PARTNER_STEVEN"))
                    { OpponentB = t.Trainer("multi-b"), DefeatTextA = "TEST DEFEAT A", DefeatTextB = "TEST DEFEAT B" }, s.Label("refused"))
                    .CopyVar("VAR_TEMP_1", "VAR_RESULT").ReleaseAll().End()
                    .Mark(s.Label("refused")).CopyVar("VAR_TEMP_2", "VAR_RESULT").ReleaseAll().End());
                t.Define("multi-no-partner", s => s.LockAll().StartMultiBattle(new MultiBattle(MultiBattleFormat.TwoVsTwo, t.Trainer("multi-a"), 0) { OpponentB = t.Trainer("multi-b") }, s.Label("refused"))
                    .SetVar("VAR_TEMP_1", 0x0BAD).ReleaseAll().End()
                    .Mark(s.Label("refused")).CopyVar("VAR_TEMP_2", "VAR_RESULT").ReleaseAll().End());
                t.Define("multi-one-opponent", s => s.LockAll().StartMultiBattle(new MultiBattle(MultiBattleFormat.TwoVsTwo, t.Trainer("multi-a"), Partner(game, "PARTNER_STEVEN")), s.Label("refused"))
                    .SetVar("VAR_TEMP_1", 0x0BAD).ReleaseAll().End()
                    .Mark(s.Label("refused")).CopyVar("VAR_TEMP_2", "VAR_RESULT").ReleaseAll().End());
                break;
            case "battle-types/two-against-one-battles":
                t.AddTrainer("solo", "TRAINER_CALVIN_1", TwoMonTeam);
                t.AddTrainer("extra", "TRAINER_ROSE_1", TwoMonTeam);
                t.Define("two-vs-one", s => s.LockAll().StartMultiBattle(new MultiBattle(MultiBattleFormat.TwoVsOne, t.Trainer("solo"), Partner(game, "PARTNER_STEVEN")) { DefeatTextA = "TEST DEFEAT" }, s.Label("refused"))
                    .CopyVar("VAR_TEMP_1", "VAR_RESULT").ReleaseAll().End()
                    .Mark(s.Label("refused")).CopyVar("VAR_TEMP_2", "VAR_RESULT").ReleaseAll().End());
                t.Define("two-vs-one-with-b", s => s.LockAll().StartMultiBattle(new MultiBattle(MultiBattleFormat.TwoVsOne, t.Trainer("solo"), Partner(game, "PARTNER_STEVEN")) { OpponentB = t.Trainer("extra") }, s.Label("refused"))
                    .SetVar("VAR_TEMP_1", 0x0BAD).ReleaseAll().End()
                    .Mark(s.Label("refused")).CopyVar("VAR_TEMP_2", "VAR_RESULT").ReleaseAll().End());
                break;
            case "battle-types/one-against-two-battles":
                t.AddTrainer("left", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("right", "TRAINER_ROSE_1", WeakTeam);
                t.Define("one-vs-two", s => s.TrainerBattle(t.Battle(t.Trainer("left")) with { TrainerB = t.Trainer("right"), DefeatTextB = "TEST DEFEAT B" }).End());
                break;
            case "slides/opening-battle-message":
                t.AddTrainer("opener", "TRAINER_CALVIN_1", WeakTeam);
                t.AddTrainer("silent", "TRAINER_CALVIN_1", WeakTeam);
                game.TrainerSlides.Register(t.Trainer("opener"), TrainerSlideKind.BeforeFirstTurn, "TEST OPENING");
                t.Define("opener", s => s.TrainerBattle(t.Battle(t.Trainer("opener"))).End());
                t.Define("silent", s => s.TrainerBattle(t.Battle(t.Trainer("silent"))).End());
                break;
            case "slides/reaction-to-a-hit":
                t.AddTrainer("target", "TRAINER_CALVIN_1", SturdyTeam);
                game.TrainerSlides.Register(t.Trainer("target"), TrainerSlideKind.DefenderTakesFirstSuperEffectiveHit, "TEST SUPER EFFECTIVE");
                // A narrowing condition that never holds (on an event every trainer battle has): asked, no slide
                game.TrainerSlides.Register(t.Trainer("target"), TrainerSlideKind.BeforeFirstTurn, "TEST NOT SHOWN",
                    when: c => { t.Events.Add("when:opening"); return false; });
                t.Define("target", s => s.TrainerBattle(t.Battle(t.Trainer("target"))).End());
                break;
            case "slides/message-before-a-transformation":
                t.AddTrainer("mega", "TRAINER_CALVIN_1", "Gardevoir @ Gardevoirite\nLevel: 40\n- Growl");
                game.TrainerSlides.Register(t.Trainer("mega"), TrainerSlideKind.SelfMegaEvolution, "TEST MEGA");
                t.Define("mega", s => s.TrainerBattle(t.Battle(t.Trainer("mega"))).End());
                break;
            case "slides/custom-slide-conditions":
                t.AddTrainer("custom", "TRAINER_CALVIN_1", GrowlTeam);
                game.TrainerSlides.RegisterCondition("below-half", t.Trainer("custom"), c => c.Hp * 2 < c.MaxHp, "TEST BELOW HALF");
                game.TrainerSlides.RegisterCondition("never", t.Trainer("custom"), c => { t.Events.Add("when:never"); return false; }, "TEST NEVER");
                t.Define("custom", s => s.TrainerBattle(t.Battle(t.Trainer("custom"))).End());
                break;
            case "nameboxes/npc-trainer-and-pokenav-variants":
                game.Config.ConfigureNamed("OW_NAME_BOX_NPC_TRAINER", "TRUE");
                t.AddTrainer("named", "TRAINER_CALVIN_1", WeakTeam, trainerName: "TESTER");
                t.Define("named", s => s.TrainerBattle(t.Battle(t.Trainer("named")) with { IntroTextA = "TEST INTRO" }).End());
                t.Define("call-inline", s => s.LockAll().PokenavCall($"{{SPEAKER {(int)SpeakerName.Player}}}TEST CALL").WaitMessage().ReleaseAll().End());
                t.Define("call-speaker", s => s.LockAll().SetSpeaker("TEST CALLER").PokenavCall("TEST CALL TWO").WaitMessage().ReleaseAll().End());
                break;
            case "dynamic-ai/per-battle-move-scorer":
            case "dynamic-ai/reset-temporary-ai-behavior":
            {
                t.AddTrainer("scored", "TRAINER_CALVIN_1", GrowlTeam);
                t.AddTrainer("plain", "TRAINER_CALVIN_1", GrowlTeam);
                uint growl = (uint)game.Ids.Moves["MOVE_GROWL"];
                var arm = scripts.Native("arm-scorer", call => t.Scorer = game.BattleAi.UseScorer(call.Context, (q, score) =>
                {
                    t.Queries.Add(q);
                    return q.IsPrediction ? score : q.Move == growl ? score + 100 : score - 100;
                }));
                var armAndCancel = scripts.Native("arm-and-cancel", call =>
                {
                    var request = game.BattleAi.UseScorer(call.Context, (q, score) => { t.Events.Add("cancelled-scorer-called"); return score; });
                    t.Facts["cancelled"] = request.Cancel(call.Context);
                    t.Facts["cancelledState"] = request.State.ToString();
                });
                t.Define("scored", s => s.CallNative(arm).TrainerBattle(t.Battle(t.Trainer("scored"))).End());
                t.Define("plain", s => s.CallNative(armAndCancel).TrainerBattle(t.Battle(t.Trainer("plain"))).End());
                break;
            }
            case "dynamic-ai/per-battle-switching-callback":
            {
                t.AddTrainer("switcher", "TRAINER_CALVIN_1", "Zigzagoon\nLevel: 30\n- Growl\n\nPoochyena\nLevel: 30\n- Growl");
                var arm = scripts.Native("arm-switching", call => t.Switching = game.BattleAi.UseSwitching(call.Context, q =>
                {
                    t.SwitchQueries.Add(q);
                    return !q.IsPrediction && q.Battler == 1 && t.SwitchQueries.Count(x => !x.IsPrediction) == 1 ? BattleAiSwitchDecision.SwitchTo(1) : BattleAiSwitchDecision.NativeRules;
                }));
                t.Define("switcher", s => s.CallNative(arm).TrainerBattle(t.Battle(t.Trainer("switcher"))).End());
                break;
            }
            case "ai-flags/add-an-ai-behavior":
            {
                uint growl = (uint)game.Ids.Moves["MOVE_GROWL"];
                t.ModFlag = AiBehaviours.Claim(game, "native-proof-a:ai-flag/prefer-growl", (q, score) =>
                {
                    t.Queries.Add(new BattleAiScoreQuery(q.Attacker, q.Defender, q.Move, false));
                    return q.Move == growl ? score + 100 : score - 100;
                });
                t.AddTrainer("flagged", "TRAINER_CALVIN_1", GrowlTeam, flags: AiFlag.CheckBadMove | t.ModFlag);
                t.AddTrainer("unflagged", "TRAINER_CALVIN_1", GrowlTeam);
                t.Define("flagged", s => s.TrainerBattle(t.Battle(t.Trainer("flagged"))).End());
                t.Define("unflagged", s => s.TrainerBattle(t.Battle(t.Trainer("unflagged"))).End());
                break;
            }
            case "custom-moves/two-turn-attacks":
            case "custom-moves/semi-invulnerable-attack-phases":
            {
                bool semi = t.Feature.EndsWith("phases", StringComparison.Ordinal);
                var effect = game.Content.Add(ExpansionContent.MoveEffects, semi ? "test-dig" : "test-charge", r => r.CopyFrom(ContentRef.Base("EFFECT_HIT")).SetTwoTurn(semi));
                t.Content["effect"] = effect;
                int stringId = (int)game.Layout.Descriptor.Constant(semi ? "STRINGID_PKMNDUGHOLE" : "STRINGID_PKMNTOOKSUNLIGHT");
                t.Content["move"] = game.Content.Add(ExpansionContent.Moves, semi ? "test-dig" : "test-charge", r =>
                {
                    r.CopyFrom(ContentRef.Base("MOVE_TACKLE")).Set("effect", ContentRef.Added(effect), kind: ExpansionContent.MoveEffects).Set("power", 40).Set("accuracy", 100);
                    if (semi) r.SetSemiInvulnerableAttack(game, stringId, SemiInvulnerablePhase.Underground);
                    else r.SetTwoTurnAttack(stringId);
                });
                break;
            }
            default:
                throw new InvalidOperationException("No battle scripting test for " + t.Feature);
        }
    }

    private static int Partner(ExpansionGame game, string name) => (int)game.Layout.Descriptor.Constant(name);

    private static uint ResolveTrainer(BattleScripting t, string name) => t.Game.ContentId(ExpansionContent.Trainers, t.Trainer(name));

    // Records what the game does while the scripts run: the battle specials, music, the battle's set-up and end, slides shown
    private static void ObserveBattleScripting(BattleScripting t, FrameHarness h)
    {
        var game = t.Game;
        foreach (string special in new[] { "PlayTrainerEncounterMusic", "ShowTrainerIntroSpeech", "SetTrainerFacingDirection", "BattleSetup_StartTrainerBattle",
                     "BattleSetup_StartRematchBattle", "HealPlayerParty", "ShowTrainerCantBattleSpeech", "DoTrainerApproach" })
            game.Functions.Wrap(special, (_, next) => { t.Events.Add(special); next(); });
        game.Functions.Wrap("PlayNewMapMusic", (c, next) => { t.Songs.Add(c.Argument(0)); next(); });
        uint parameter = h.Address("gTrainerBattleParameter");
        var p = game.Layout.Struct("_TrainerBattleParameter");
        uint Param(string field) => game.Layout.Access("_TrainerBattleParameter", field).ReadUInt(parameter);
        // A trainer's name as the game resolves its row (ADMG_TryGetTrainerRow, normal difficulty): the bytes, for the record
        uint rowOut = h.Allocate(4, "trainer-row");
        string TrainerName(GuestContext c, uint trainer)
        {
            if (h.CallIn(c, "ADMG_TryGetTrainerRow", trainer, 0, rowOut) == 0) return "(no row)";
            uint name = Memory.Read32(rowOut) + (uint)game.Layout.Struct("Trainer")["trainerName"].Offset;
            return string.Join(" ", Enumerable.Range(0, 11).Select(i => Memory.Read8(name + (uint)i).ToString("X2")));
        }
        game.Functions.Wrap("CB2_InitBattle", (c, next) =>
        {
            uint flags = Memory.Read32(h.Address("gBattleTypeFlags"));
            uint party = h.Address("gParties"), size = (uint)game.Layout.Struct("Pokemon").Size * h.Named("PARTY_SIZE");
            uint Species(uint trainer, uint slot) => h.CallIn(((LibRecomp.Guest.GuestContext)c), "GetMonData2", party + trainer * size + slot * (uint)game.Layout.Struct("Pokemon").Size, h.Named("MON_DATA_SPECIES"));
            t.Events.Add("CB2_InitBattle");
            t.Battles.Add(new
            {
                flags, opponentA = Param("opponentA"), opponentB = Param("opponentB"), partner = Memory.Read16(h.Address("gPartnerTrainerId")),
                nameA = TrainerName(((LibRecomp.Guest.GuestContext)c), Param("opponentA")), nameB = TrainerName(((LibRecomp.Guest.GuestContext)c), Param("opponentB")),
                opponentASpecies = new[] { Species(h.Named("B_TRAINER_OPPONENT_A"), 0), Species(h.Named("B_TRAINER_OPPONENT_A"), 1) },
                opponentBSpecies = new[] { Species(h.Named("B_TRAINER_OPPONENT_B"), 0), Species(h.Named("B_TRAINER_OPPONENT_B"), 1) },
                partnerSpecies = Species(h.Named("B_TRAINER_PARTNER"), 0),
                playerHp = h.CallIn(((LibRecomp.Guest.GuestContext)c), "GetMonData2", h.PlayerMon(0), h.Named("MON_DATA_HP")), playerMaxHp = h.CallIn(((LibRecomp.Guest.GuestContext)c), "GetMonData2", h.PlayerMon(0), h.Named("MON_DATA_MAX_HP")),
            });
            next();
        });
        foreach (string end in new[] { "CB2_EndTrainerBattle", "CB2_EndSpecialTrainerBattle", "CB2_EndRematchBattle" })
            game.Functions.Wrap(end, (_, next) => { t.Events.Add($"{end}:{Memory.Read8(h.Address("gBattleOutcome"))}"); next(); });
        game.Functions.Wrap("ShouldDoTrainerSlide", (c, next) =>
        {
            uint battler = c.Argument(0), kind = c.Argument(1);
            next();
            if (c.Result == 0) return;
            uint battle = Memory.Read32(h.Address("gBattleStruct"));
            uint text = game.Layout.Access("BattleStruct", "trainerSlideMsg").ReadUInt(battle);
            t.Slides.Add($"battler {battler} kind {kind} target {c.Result}: {ReadGameText(game, text)}");
        });
        game.Functions.Wrap("ADMG_StateAccessRejected", (c, next) => { t.Events.Add($"rejected:{ReadCString(c.Argument(1))}#{c.Argument(0):X}"); next(); });
    }

    private static string ReadCString(uint address)
    {
        var text = new System.Text.StringBuilder();
        for (uint at = address; at != 0 && Memory.Read8(at) != 0 && text.Length < 80; at++) text.Append((char)Memory.Read8(at));
        return text.ToString();
    }

    // Game text back to characters, as far as the SDK's charmap knows them (A-Z, space, digits); enough for the test strings
    private static string ReadGameText(ExpansionGame game, uint address)
    {
        if (address == 0) return "(null)";
        var encoding = ScriptEncoding.For(game.Layout);
        var reverse = new Dictionary<byte, char>();
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 !.")
        {
            byte[] bytes = encoding.EncodeText(c.ToString());
            reverse.TryAdd(bytes[0], c);
        }

        var text = new System.Text.StringBuilder();
        for (uint at = address; Memory.Read8(at) != 0xFF && text.Length < 120; at++)
        {
            byte b = Memory.Read8(at);
            text.Append(reverse.TryGetValue(b, out char c) ? c : $"[{b:X2}]");
        }

        return text.ToString();
    }

    private static bool TextAt(ExpansionGame game, uint address, string expected)
    {
        byte[] bytes = ScriptEncoding.For(game.Layout).EncodeText(expected);
        for (int i = 0; i < bytes.Length; i++)
            if (Memory.Read8(address + (uint)i) != bytes[i]) return false;
        return true;
    }

    private static object RunBattleScripting(BattleScripting t, FrameHarness h, GuestContext context)
    {
        var game = t.Game;
        // The player: two level-100 Mewtwo (doubles and multi battles field two), with a move no test opponent is immune to
        string lead = t.Feature switch
        {
            "slides/reaction-to-a-hit" => "MOVE_KARATE_CHOP",                  // super effective on Blissey, which survives it
            "custom-moves/two-turn-attacks" or "custom-moves/semi-invulnerable-attack-phases" => "MOVE_TACKLE",
            // 40 damage a turn: the level 20 Zigzagoon survives the first and makes one move of its own, which the AI chose
            "dynamic-ai/per-battle-move-scorer" or "ai-flags/add-an-ai-behavior" => "MOVE_DRAGON_RAGE",
            // Below half after the first hit (the condition's turn), fainted after the second
            "slides/custom-slide-conditions" => "MOVE_DRAGON_RAGE",
            "slides/message-before-a-transformation" => "MOVE_IRON_HEAD",           // Mega Gardevoir is Fairy: Dragon moves do not touch it
            _ => "MOVE_DRAGON_CLAW",
        };
        h.GiveMon("SPECIES_MEWTWO", t.Feature == "slides/reaction-to-a-hit" || t.Feature == "slides/custom-slide-conditions" ? 40u : 100u, lead);
        if (t.Feature.StartsWith("custom-moves/", StringComparison.Ordinal))
        {
            uint move = game.ContentId(ExpansionContent.Moves, ContentRef.Added(t.Content["move"]));
            h.Call("SetMonMoveSlot", h.PlayerMon(0), move, 0);
            for (uint slot = 1; slot < 4; slot++) h.Call("SetMonMoveSlot", h.PlayerMon(0), 0, slot);
            t.Facts["move"] = move;
            return RunTwoTurnMove(t, h, context, move);
        }

        if (t.Feature != "dynamic-trainers/battle-and-rematch-steps") h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_DRAGON_CLAW");
        // Route 102's own trainers are beaten, so none of them sees the player (the approach case below wakes Calvin again)
        foreach (string trainer in new[] { "TRAINER_CALVIN_1", "TRAINER_RICK", "TRAINER_TIANA", "TRAINER_ALLEN" })
            h.Call("FlagSet", h.Named("TRAINER_FLAGS_START") + h.Named(trainer));
        // Below Calvin (33,14), facing him (the VsSeekerNativeTests tile)
        h.Warp("MAP_ROUTE102", 33, 15);
        for (int i = 0; i < 4; i++) h.Frame(FrameHarness.Up);
        h.Until(h.Idle, "facing Calvin");
        uint calvin = h.Call("GetObjectEventIdByLocalIdAndMap", Route102CalvinLocalId, h.MapId());
        var objects = game.Layout.Struct("ObjectEvent");
        uint CalvinObject() => h.Address("gObjectEvents") + calvin * (uint)objects.Size;
        uint CalvinFacing() => objects.Access("facingDirection").ReadUInt(CalvinObject());

        void Run(string script, string what, int limit = 40_000, Action? perFrame = null)
        {
            h.Until(h.Idle, "an idle field before " + what);
            t.Events.Add("run:" + script);
            game.Scripts.Run(context, t.Scripts[script]);
            h.Frame();
            h.PlayUntilIdle(what, limit, perFrame);
            t.Events.Add("idle:" + script);
        }
        uint VarResult(string var) => h.Call("VarGet", (uint)game.Scripts.Encoding.Var(var));
        int Index(string e) => t.Events.IndexOf(e);
        bool Defeated(string name) => h.Call("HasTrainerBeenFought", ResolveTrainer(t, name)) != 0;
        string[] Steps(int i) => t.Compositions[i].After;
        string Label(TrainerSnippet s) => s.ToString();

        switch (t.Feature)
        {
            case "dynamic-trainers/trainer-introduction-and-music":
            {
                uint introText = 0;
                game.Functions.Wrap("ShowFieldMessage", (c, next) => { introText = c.Argument(0); next(); });
                Run("intro", "the intro battle");
                Assert.Single(t.Battles);
                string[] steps = Steps(0);
                Assert.Equal([Label(TrainerSnippet.Lock), Label(TrainerSnippet.FacePlayer), Label(TrainerSnippet.RevealTrainer), Label(TrainerSnippet.PlayEncounterMusic),
                    Label(TrainerSnippet.SetFacingDirection), Label(TrainerSnippet.ShowIntroMessage), Label(TrainerSnippet.DoTrainerBattle), Label(TrainerSnippet.EndTrainerBattle)], steps);
                Assert.True(Index("PlayTrainerEncounterMusic") < Index("ShowTrainerIntroSpeech") && Index("ShowTrainerIntroSpeech") < Index("BattleSetup_StartTrainerBattle"));
                Assert.Contains(h.Named("MUS_ENCOUNTER_MALE"), t.Songs); // the row copied Calvin's encounterMusic (Male)
                Assert.True(introText != 0 && TextAt(game, introText, "TEST INTRO A"), "the intro message is the script's text: " + ReadGameText(game, introText));
                Assert.True(Defeated("intro"));
                // The win set the added trainer's 32-bit defeat flag, and FlagChanged reported it by its full id (not a low flag)
                uint defeatFlag = h.Named("ADMG_ADDED_TRAINER_FLAGS_START") + (ResolveTrainer(t, "intro") - h.Named("FIRST_ADDED_TRAINER"));
                Assert.True(defeatFlag >= 0x10000);
                Assert.Equal([$"FlagSet 0x{defeatFlag:X} - False->True"], t.FlagChanges.Where(c => c.Contains($" 0x{defeatFlag:X} ", StringComparison.Ordinal)));
                Assert.DoesNotContain(t.FlagChanges, c => c.StartsWith($"FlagSet 0x{defeatFlag & 0xFFFF:X} ", StringComparison.Ordinal));
                Assert.Equal(FlagVarKind.SavedExtended, game.Flags.Kind(defeatFlag));
                Assert.Equal(1u, h.Call("FlagGet", defeatFlag));
                t.Facts["defeatFlag"] = $"0x{defeatFlag:X}";
                t.Facts["flagChanges"] = t.FlagChanges.ToArray();
                int songsBefore = t.Songs.Count;
                Run("quiet", "the quiet battle");
                Assert.Equal(2, t.Battles.Count);
                Assert.DoesNotContain(Label(TrainerSnippet.PlayEncounterMusic), Steps(1));
                Assert.DoesNotContain(Label(TrainerSnippet.ShowIntroMessage), Steps(1));
                Assert.Equal(1, t.Events.Count(e => e == "PlayTrainerEncounterMusic"));
                Assert.Equal(1, t.Events.Count(e => e == "ShowTrainerIntroSpeech"));
                Assert.DoesNotContain(h.Named("MUS_ENCOUNTER_MALE"), t.Songs.Skip(songsBefore));
                return new { introSteps = Steps(0), quietSteps = Steps(1), music = h.Named("MUS_ENCOUNTER_MALE") };
            }
            case "dynamic-trainers/face-and-reveal-actions":
            {
                // Calvin turned away (north); facing the player turns him back south, to the player below him
                h.Call("SetObjectEventDirection", CalvinObject(), DirNorth);
                Assert.Equal(DirNorth, CalvinFacing());
                uint facedAtBattle = 0;
                game.Functions.Wrap("BattleSetup_StartTrainerBattle", (_, next) => { facedAtBattle = CalvinFacing(); next(); });
                Run("faces", "the facing battle");
                Assert.Equal(DirSouth, facedAtBattle);
                Assert.Contains(Label(TrainerSnippet.FacePlayer), Steps(0));
                Assert.True(Index("script:wave") > Index("run:faces") && Index("script:wave") < Index("BattleSetup_StartTrainerBattle"));
                int revealAt = Array.IndexOf(Steps(0), Label(TrainerSnippet.RevealTrainer));
                Assert.Equal(t.Scripts["wave"], Steps(0)[revealAt + 1]);

                // Calvin faces south again (a new object state after a warp), then a battle without facing the player
                h.Call("SetObjectEventDirection", CalvinObject(), DirNorth);
                Run("still", "the still battle");
                Assert.Equal(DirNorth, facedAtBattle); // not turned
                Assert.DoesNotContain(Label(TrainerSnippet.FacePlayer), Steps(1));
                Assert.DoesNotContain(Label(TrainerSnippet.SetFacingDirection), Steps(1));

                // The approach builder: Calvin unbeaten sees the player walk into his sight (3 tiles below him, row 17; rows 18 and 19 of
                // his column are impassable, so the player walks in from the west) and walks up
                h.Call("FlagClear", h.Named("TRAINER_FLAGS_START") + h.Named("TRAINER_CALVIN_1"));
                h.Warp("MAP_ROUTE102", 31, 17);
                int composed = t.Compositions.Count, waves = t.Events.Count(e => e == "script:wave");
                for (int i = 0; i < 160 && t.Compositions.Count == composed; i++) h.Frame(FrameHarness.Right); // two tiles at 16 frames each, then his sight
                h.PlayUntilIdle("Calvin's approach battle", 40_000);
                uint pos = h.Save1Field("pos");
                Assert.True(t.Compositions.Count > composed, $"Calvin never saw the player (at {Memory.Read16(pos)}, {Memory.Read16(pos + 2)}; Calvin defeated {h.Call("FlagGet", h.Named("TRAINER_FLAGS_START") + h.Named("TRAINER_CALVIN_1"))}; events {string.Join(",", t.Events.Skip(t.Events.LastIndexOf("idle:still") + 1))})");
                var approach = t.Compositions[composed];
                Assert.Equal(TrainerScriptKind.Approach, approach.Kind);
                Assert.Equal([Label(TrainerSnippet.StartTrainerApproach), Label(TrainerSnippet.PlayEncounterMusic), Label(TrainerSnippet.TrainerApproach), t.Scripts["wave"],
                    Label(TrainerSnippet.ShowIntroMessage), Label(TrainerSnippet.DoTrainerBattle), Label(TrainerSnippet.EndTrainerBattle)], approach.After);
                Assert.Equal(waves + 1, t.Events.Count(e => e == "script:wave"));
                Assert.True(t.Events.LastIndexOf("DoTrainerApproach") < t.Events.LastIndexOf("script:wave"));
                Assert.Equal(3, t.Battles.Count);
                return new { talk = Steps(0), withoutFacing = Steps(1), approach = approach.After, facedAtBattle };
            }
            case "dynamic-trainers/battle-and-rematch-steps":
            {
                // (1) Already beaten: no battle, the continuation runs (GotoPostBattleScript)
                h.Call("SetTrainerFlag", ResolveTrainer(t, "beaten"));
                Assert.True(Defeated("beaten"));
                Run("beaten", "the already-beaten talk");
                Assert.Equal([Label(TrainerSnippet.Lock), Label(TrainerSnippet.FacePlayer), Label(TrainerSnippet.RevealTrainer), Label(TrainerSnippet.GotoPostBattleScript)], Steps(0));
                Assert.Contains("script:beaten-talk", t.Events);
                Assert.Empty(t.Battles);
                // (2) The battle step replaced by a mod script: it runs, no battle starts
                Run("replaced", "the replaced battle");
                Assert.Contains(t.Scripts["special-battle"], Steps(1));
                Assert.DoesNotContain(Label(TrainerSnippet.DoTrainerBattle), Steps(1));
                Assert.Contains("script:special-battle", t.Events);
                Assert.Empty(t.Battles);
                // (3) A rematch not ready: the post-battle continuation
                Run("rematch", "the not-ready rematch");
                Assert.Equal(Label(TrainerSnippet.GotoPostBattleScript), Steps(2)[^1]);
                Assert.Contains("script:not-ready", t.Events);
                // (4) A ready rematch: Calvin's VS Seeker entry set (team position 1), the rematch step and team
                Memory.Write8(h.Save1Field("trainerRematches") + RematchCalvin, 1);
                Run("rematch", "the ready rematch");
                Assert.Contains(Label(TrainerSnippet.DoRematchTrainerBattle), Steps(3));
                Assert.Contains("BattleSetup_StartRematchBattle", t.Events);
                Assert.Single(t.Battles);
                // (5) A double battle with one usable Pokémon: the cannot-battle step ends it
                Run("double", "the too-few double");
                Assert.Equal(Label(TrainerSnippet.NotEnoughMonsForDoubleBattle), Steps(4)[^1]);
                Assert.Contains("ShowTrainerCantBattleSpeech", t.Events);
                Assert.Single(t.Battles);
                return new { beaten = Steps(0), replaced = Steps(1), notReady = Steps(2), ready = Steps(3), tooFew = Steps(4), rematchBattle = t.Battles[0] };
            }
            case "dynamic-trainers/healing-and-post-battle-actions":
            {
                uint lead0 = h.PlayerMon(0);
                h.Call("SetMonData", lead0, h.Named("MON_DATA_HP"), PlaceWord(h, 1));
                Run("healer", "the healed battle");
                Assert.Contains("script:" + "after-win", t.Events);
                Assert.Contains(t.Scripts["heal"], Steps(0));
                Assert.True(Array.IndexOf(Steps(0), t.Scripts["heal"]) == Array.IndexOf(Steps(0), Label(TrainerSnippet.DoTrainerBattle)) - 1);
                dynamic battle = t.Battles[0];
                Assert.Equal((uint)battle.playerMaxHp, (uint)battle.playerHp); // healed before the battle
                int heals = t.Events.Count(e => e == "HealPlayerParty");
                Assert.Equal(2, heals); // before (the inserted step) and after (the after-win script)
                Assert.True(Index("script:after-win") > Index("CB2_InitBattle"));
                Run("continues", "the continuing battle");
                Assert.Equal(Label(TrainerSnippet.GotoPostBattleScript), Steps(1)[^1]);
                Assert.True(t.Events.IndexOf("script:continuation") > t.Events.LastIndexOf("CB2_InitBattle"));
                return new { healer = Steps(0), continues = Steps(1), heals };
            }
            case "dynamic-trainers/compose-and-retain-script-steps":
            {
                Run("composed", "the composed battle");
                string first = t.Scripts["first"], second = "native-proof-b:second";
                Assert.Equal([Label(TrainerSnippet.Lock), first, Label(TrainerSnippet.FacePlayer), Label(TrainerSnippet.RevealTrainer), Label(TrainerSnippet.PlayEncounterMusic),
                    Label(TrainerSnippet.SetFacingDirection), second, Label(TrainerSnippet.DoTrainerBattle), Label(TrainerSnippet.EndTrainerBattle)], t.Compositions[1].After);
                Assert.Equal(true, t.Facts["secondComposerSawFirst"]);
                Assert.True(Index("script:first") < Index("script:second") && Index("script:second") < Index("CB2_InitBattle"));
                uint firstAddress = game.Scripts.AddressOf("first");
                // Retained: the same placed step again in the next battle (12 calls deep, so the second step no longer fits: refused)
                Run("deep-0", "the deep battle");
                var deep = t.Compositions[^1];
                Assert.NotNull(deep.Refusal);
                Assert.Single(t.Battles);
                Assert.Contains(t.Events, e => e.StartsWith("rejected:ADMG_FinishTrainerBattleScript#", StringComparison.Ordinal));
                Assert.Equal(firstAddress, game.Scripts.AddressOf("first"));
                Assert.True(game.IsFieldIdle(context));
                return new { composed = t.Compositions[1].After, deepRefusal = deep.Refusal, deepBefore = deep.Before };
            }
            case "battle-types/multi-battles":
            {
                Run("multi-no-partner", "the refused multi (no partner)");
                Assert.Equal((uint)MultiBattleRefusal.InvalidPartner, VarResult("VAR_TEMP_2"));
                Run("multi-one-opponent", "the refused multi (one opponent)");
                Assert.Equal((uint)MultiBattleRefusal.InvalidOpponent, VarResult("VAR_TEMP_2"));
                Assert.Empty(t.Battles);
                Assert.Equal(2u, h.Call("CalculatePlayerPartyCount")); // restored after each refusal
                Run("multi", "the multi battle", 60_000);
                dynamic b = Assert.Single(t.Battles);
                uint flags = b.flags;
                uint want = h.Named("BATTLE_TYPE_TRAINER") | h.Named("BATTLE_TYPE_DOUBLE") | h.Named("BATTLE_TYPE_TWO_OPPONENTS") | h.Named("BATTLE_TYPE_MULTI") | h.Named("BATTLE_TYPE_INGAME_PARTNER");
                Assert.Equal(want, flags & want);
                Assert.Equal(h.Named("TRAINER_PARTNER_STEVEN"), (uint)b.partner);
                Assert.Equal(ResolveTrainer(t, "multi-a"), (uint)b.opponentA);
                Assert.Equal(ResolveTrainer(t, "multi-b"), (uint)b.opponentB);
                Assert.NotEqual(0u, (uint)b.partnerSpecies);
                Assert.NotEqual(0u, ((uint[])b.opponentBSpecies)[0]);
                Assert.Equal(h.Named("B_OUTCOME_WON"), VarResult("VAR_TEMP_1"));
                Assert.Contains($"CB2_EndSpecialTrainerBattle:{h.Named("B_OUTCOME_WON")}", t.Events);
                return new { battle = b, refusedPartner = (uint)MultiBattleRefusal.InvalidPartner, refusedOpponent = (uint)MultiBattleRefusal.InvalidOpponent };
            }
            case "battle-types/two-against-one-battles":
            {
                Run("two-vs-one-with-b", "the refused 2 vs 1 (two opponents)");
                Assert.Equal((uint)MultiBattleRefusal.InvalidOpponent, VarResult("VAR_TEMP_2"));
                Run("two-vs-one", "the 2 vs 1 battle", 60_000);
                dynamic b = Assert.Single(t.Battles);
                uint flags = b.flags;
                uint want = h.Named("BATTLE_TYPE_TRAINER") | h.Named("BATTLE_TYPE_DOUBLE") | h.Named("BATTLE_TYPE_MULTI") | h.Named("BATTLE_TYPE_INGAME_PARTNER");
                Assert.Equal(want, flags & want);
                Assert.Equal(0u, flags & h.Named("BATTLE_TYPE_TWO_OPPONENTS"));
                Assert.Equal(0xFFFFu, (uint)b.opponentB);   // BATTLE_TWO_VS_ONE_OPPONENT
                Assert.Equal(0u, ((uint[])b.opponentBSpecies)[0]); // opponent B's party is not created: A fields both
                Assert.Equal(h.Named("B_OUTCOME_WON"), VarResult("VAR_TEMP_1"));
                return new { battle = b };
            }
            case "battle-types/one-against-two-battles":
            {
                Run("one-vs-two", "the 1 vs 2 battle", 60_000);
                dynamic b = Assert.Single(t.Battles);
                uint flags = b.flags;
                uint want = h.Named("BATTLE_TYPE_TRAINER") | h.Named("BATTLE_TYPE_DOUBLE") | h.Named("BATTLE_TYPE_TWO_OPPONENTS");
                Assert.Equal(want, flags & want);
                Assert.Equal(0u, flags & (h.Named("BATTLE_TYPE_MULTI") | h.Named("BATTLE_TYPE_INGAME_PARTNER")));
                Assert.Equal(ResolveTrainer(t, "right"), (uint)b.opponentB);
                Assert.NotEqual(0u, ((uint[])b.opponentBSpecies)[0]);
                Assert.True(Defeated("left") && Defeated("right"), "both trainers' defeat flags are set after the win");
                Assert.Contains($"CB2_EndTrainerBattle:{h.Named("B_OUTCOME_WON")}", t.Events);
                return new { battle = b };
            }
            case "slides/opening-battle-message":
            {
                bool shown = false;
                Run("opener", "the opening slide battle", perFrame: () => shown |= TextAt(game, h.Address("gDisplayedStringBattle"), "TEST OPENING"));
                uint kind = h.Named("TRAINER_SLIDE_BEFORE_FIRST_TURN");
                Assert.Single(t.Slides, s => s.Contains($"kind {kind} ", StringComparison.Ordinal));
                Assert.Contains(t.Slides, s => s.EndsWith("TEST OPENING", StringComparison.Ordinal));
                Assert.True(shown, "the slide's text reached the battle message window");
                int slides = t.Slides.Count;
                Run("silent", "the battle of a trainer with no slides");
                Assert.Equal(slides, t.Slides.Count);
                Assert.DoesNotContain(t.Events, e => e.StartsWith("rejected:GetTrainerSlideArray", StringComparison.Ordinal)); // added trainers are not refused
                return new { t.Slides };
            }
            case "slides/reaction-to-a-hit":
            {
                bool shown = false;
                Run("target", "the super-effective battle", 60_000, () => shown |= TextAt(game, h.Address("gDisplayedStringBattle"), "TEST SUPER EFFECTIVE"));
                uint kind = h.Named("TRAINER_SLIDE_DEFENDER_TAKES_FIRST_SUPER_EFFECTIVE_HIT");
                Assert.Single(t.Slides, s => s.Contains($"kind {kind} ", StringComparison.Ordinal) && s.EndsWith("TEST SUPER EFFECTIVE", StringComparison.Ordinal));
                Assert.True(shown);
                Assert.DoesNotContain(t.Slides, s => s.EndsWith("TEST NOT SHOWN", StringComparison.Ordinal));
                Assert.Contains("when:opening", t.Events); // the narrowing condition was asked and said no
                return new { t.Slides };
            }
            case "slides/message-before-a-transformation":
            {
                Run("mega", "the Mega Evolution battle", 60_000);
                uint kind = h.Named("TRAINER_SLIDE_SELF_MEGA_EVOLUTION");
                Assert.Single(t.Slides, s => s.Contains($"kind {kind} ", StringComparison.Ordinal) && s.EndsWith("TEST MEGA", StringComparison.Ordinal));
                return new { t.Slides };
            }
            case "slides/custom-slide-conditions":
            {
                bool shown = false;
                Run("custom", "the custom slide battle", 60_000, () => shown |= TextAt(game, h.Address("gDisplayedStringBattle"), "TEST BELOW HALF"));
                uint kind = h.Named("TRAINER_SLIDE_ADMG_CUSTOM");
                Assert.Single(t.Slides, s => s.Contains($"kind {kind} ", StringComparison.Ordinal) && s.EndsWith("TEST BELOW HALF", StringComparison.Ordinal));
                Assert.True(shown);
                Assert.Contains("when:never", t.Events);
                Assert.DoesNotContain(t.Slides, s => s.EndsWith("TEST NEVER", StringComparison.Ordinal));
                return new { t.Slides };
            }
            case "nameboxes/npc-trainer-and-pokenav-variants":
            {
                uint speaker = h.Address("gSpeakerName");
                var seen = new List<string>();
                void Watch(string label)
                {
                    uint window = h.Call("GetNameboxWindowId");
                    if (window >= 0xFF) return;
                    uint name = Memory.Read32(speaker);
                    var w = game.Layout.Struct("Window");
                    uint palette = game.Layout.Access("WindowTemplate", "paletteNum").ReadUInt(h.Address("gWindows") + window * (uint)w.Size + (uint)w["window"].Offset);
                    string entry = $"{label}: '{ReadGameText(game, name)}' palette {palette} matchCall {h.Call("IsMatchCallTaskActive")}";
                    if (!seen.Contains(entry)) seen.Add(entry);
                }
                Run("named", "the named trainer's battle", perFrame: () => Watch("trainer"));
                Assert.Contains(seen, s => s.StartsWith("trainer: 'TESTER'", StringComparison.Ordinal));
                // {SPEAKER n} with a speaker number (the game encodes and bounds it)
                Run("call-inline", "the PokéNav call with an inline speaker", 6000, () => Watch("inline"));
                Assert.Contains(seen, s => s.StartsWith("inline:", StringComparison.Ordinal) && s.Contains("palette 14 matchCall 1", StringComparison.Ordinal));
                Run("call-speaker", "the PokéNav call after setspeaker", 6000, () => Watch("setspeaker"));
                Assert.Contains(seen, s => s.StartsWith("setspeaker: 'TEST CALLER' palette 14 matchCall 1", StringComparison.Ordinal));
                return new { seen };
            }
            case "dynamic-ai/per-battle-move-scorer":
            {
                uint growl = (uint)game.Ids.Moves["MOVE_GROWL"];
                var used = MovesUsedBy(t, h, 1);
                Run("scored", "the scored battle");
                Assert.NotNull(t.Scorer);
                Assert.Equal(BattleAiRequestState.Completed, t.Scorer!.State);
                Assert.Contains(t.Queries, q => q.Attacker == 1 && !q.IsPrediction);
                Assert.Equal([growl], used.Distinct().ToArray()); // only the move the scorer favoured
                Assert.Equal(0u, h.Call("ADMG_GetDynamicAiScoreFunc"));
                return new { queries = t.Queries.Count, used };
            }
            case "dynamic-ai/reset-temporary-ai-behavior":
            {
                Run("scored", "the scored battle");
                Assert.Equal(BattleAiRequestState.Completed, t.Scorer!.State);
                Assert.Equal(0u, h.Call("ADMG_GetDynamicAiScoreFunc"));
                Assert.Equal(0u, h.Call("ADMG_GetDynamicAiSwitchFunc"));
                int calls = t.Scorer.Calls;
                // The next battle has no scorer: the completed one is not asked again
                Run("plain", "the battle after the reset");
                Assert.Equal(calls, t.Scorer.Calls);
                Assert.Equal(true, t.Facts["cancelled"]);
                Assert.Equal(nameof(BattleAiRequestState.Cancelled), t.Facts["cancelledState"]);
                Assert.DoesNotContain("cancelled-scorer-called", t.Events);
                // In a battle the setters refuse; the field installs again after it
                h.WriteField("Main", "inBattle", h.Address("gMain"), 1);
                var inBattle = game.BattleAi.UseScorer(context, (q, s) => s);
                Assert.Equal(BattleAiRequestState.Refused, inBattle.State);
                Assert.Equal(0u, h.Call("ADMG_GetDynamicAiScoreFunc"));
                h.WriteField("Main", "inBattle", h.Address("gMain"), 0);
                return new { completedCalls = calls, refusedInBattle = inBattle.State.ToString() };
            }
            case "dynamic-ai/per-battle-switching-callback":
            {
                uint indexes = h.Address("gBattlerPartyIndexes");
                var opponentSlots = new HashSet<uint>();
                Run("switcher", "the switching battle", perFrame: () => { if (h.OnCallback("BattleMainCB2")) opponentSlots.Add(Memory.Read8(indexes + 1)); });
                Assert.NotNull(t.Switching);
                Assert.Contains(t.SwitchQueries, q => q.Battler == 1 && !q.IsPrediction && (q.EligiblePartyMask & 0b10) != 0);
                Assert.Contains(1u, opponentSlots); // the opponent switched to its second Pokémon
                Assert.Equal(BattleAiRequestState.Completed, t.Switching!.State);
                return new { queries = t.SwitchQueries, opponentSlots };
            }
            case "ai-flags/add-an-ai-behavior":
            {
                uint growl = (uint)game.Ids.Moves["MOVE_GROWL"];
                var used = MovesUsedBy(t, h, 1);
                int bit = System.Numerics.BitOperations.TrailingZeroCount((ulong)t.ModFlag);
                Assert.Equal(h.Named("ADMG_AI_FLAG_MOD_FIRST"), (uint)bit);
                Run("flagged", "the flagged trainer's battle");
                Assert.Contains(t.Queries, q => q.Attacker == 1);
                Assert.Equal([growl], used.Distinct().ToArray());
                int queries = t.Queries.Count;
                used.Clear();
                Run("unflagged", "the unflagged trainer's battle");
                Assert.Equal(queries, t.Queries.Count); // no flag, no behaviour
                return new { bit, queries, used };
            }
            default:
                throw new InvalidOperationException("No run for " + t.Feature);
        }
    }

    // The moves a battler starts, as Cmd_attackcanceler begins each one (gBattlerAttacker, gCurrentMove)
    private static List<uint> MovesUsedBy(BattleScripting t, FrameHarness h, uint battler)
    {
        var used = new List<uint>();
        t.Game.Functions.Wrap("Cmd_attackcanceler", (_, next) =>
        {
            if (Memory.Read8(h.Address("gBattlerAttacker")) == battler) used.Add(Memory.Read16(h.Address("gCurrentMove")));
            next();
        });
        return used;
    }

    private static uint PlaceWord(FrameHarness h, uint value)
    {
        uint at = h.Allocate(4, "word");
        Memory.Write32(at, value);
        return at;
    }

    // A wild battle where the player's only move is the added two-turn move: the charging turn, then the hit
    private static object RunTwoTurnMove(BattleScripting t, FrameHarness h, GuestContext context, uint move)
    {
        var game = t.Game;
        bool semi = t.Feature.EndsWith("phases", StringComparison.Ordinal);
        h.Warp("MAP_ROUTE101", 10, 10);
        uint charging = h.Address("BattleScript_TwoTurnMoveCharging");
        int charges = 0;
        var states = new List<uint>();
        var hits = new List<uint>();
        uint chargeString = 0, aiTwoTurn = uint.MaxValue;
        game.Functions.Wrap("BattleScriptCall", (c, next) => { if ((c.Argument(0) & ~1u) == charging && Memory.Read16(h.Address("gCurrentMove")) == move) charges++; next(); });
        game.Functions.Wrap("Cmd_twoturnmoveschargestringandanimation", (c, next) =>
        {
            next();
            chargeString = game.Layout.Access("BattleScripting", "savedStringId").ReadUInt(h.Address("gBattleScripting"));
        });
        uint enemyHpBefore = 0;
        h.StartScriptedWildBattle("SPECIES_BLISSEY", 40);
        h.PlayUntilIdle("the two-turn move battle", 40_000, () =>
        {
            if (!h.OnCallback("BattleMainCB2")) return;
            if (aiTwoTurn == uint.MaxValue && Memory.Read32(h.Address("gAiLogicData")) != 0) aiTwoTurn = h.Call("IsTwoTurnNotSemiInvulnerableMove", 0, move);
            uint state = game.Layout.Access("Volatiles", "semiInvulnerable").ReadUInt(h.BattleMon(0) + (uint)game.Layout.Struct("BattlePokemon")["volatiles"].Offset);
            if (states.Count == 0 || states[^1] != state) states.Add(state);
            uint hp = h.BattleMonField(1, "hp");
            if (enemyHpBefore != 0 && hp < enemyHpBefore) hits.Add(enemyHpBefore - hp);
            enemyHpBefore = hp;
        });
        Assert.True(charges > 0, "the added move never charged");
        Assert.Equal((uint)game.Layout.Descriptor.Constant(semi ? "STRINGID_PKMNDUGHOLE" : "STRINGID_PKMNTOOKSUNLIGHT"), chargeString);
        Assert.NotEmpty(hits);
        if (semi)
        {
            uint underground = h.Named("STATE_UNDERGROUND");
            Assert.Contains(underground, states);              // charging: underground
            Assert.Equal(0u, states[^1]);                     // fired: back
        }
        else Assert.DoesNotContain(states, s => s != 0);       // never semi-invulnerable
        // The AI sees it as a two-turn move (by the effect's flags, not its ID)
        Assert.Equal(semi ? 0u : 1u, aiTwoTurn);
        return new { move, charges, chargeString, states, hits, aiTwoTurn };
    }
}
