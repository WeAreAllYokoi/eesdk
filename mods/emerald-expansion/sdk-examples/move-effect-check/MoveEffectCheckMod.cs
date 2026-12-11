using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.MoveEffectCheck;

/// <summary>
/// Verification: a new move effect, <c>move-effect-check:spark-burst</c>, whose battle script is the game's plain hit
/// (canceler, messages, additional effects, move end) with a C# function after the hit that raises the attacker's Speed one stage,
/// and a new move, SPARK BURST (SCRATCH's numbers), that uses it and that Torchic learns first. Every call is logged for the
/// MoveEffectCheck scenario.
/// </summary>
public sealed class MoveEffectCheckMod : IMod
{
    private static readonly ContentKey EffectKey = new("move-effect-check", "spark-burst");
    private static readonly ContentKey MoveKey = new("move-effect-check", "spark-burst");
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private bool _composedLogged;

    public void Load(Mod mod)
    {
        _log = mod.Log;
        var game = ExpansionSdk.Attach(mod);
        _game = game;
        var battle = game.BattleScripts;
        var boost = battle.Native("boost", call =>
        {
            var attacker = call.Battler(call.Attacker);
            int before = attacker.StatStage(BattleStat.Speed);
            attacker.SetStatStage(BattleStat.Speed, Math.Min(12, before + 1));
            Log.Info($"Boost attacker={call.Attacker} target={call.Target} move={call.Move} speed={before} after={attacker.StatStage(BattleStat.Speed)} targetHp={call.Battler(call.Target).Hp}");
        });

        // The game's BattleScript_MoveResolution, with the function between the hit and the move's end
        var script = battle.Build(s => s
            .AttackCanceler()
            .CallNative(boost)
            .GotoMoveEnd());

        var content = game.Content;
        var effect = content.Add(ExpansionContent.MoveEffects, EffectKey.Name, row => row
            .CopyFrom("EFFECT_HIT")
            .SetBattleScript(script, battle));
        var move = content.Add(ExpansionContent.Moves, MoveKey.Name, row => row
            .CopyFrom("MOVE_SCRATCH")
            .SetText("name", "SPARK BURST")
            .Set("effect", ContentRef.Added(effect), kind: ExpansionContent.MoveEffects));

        // Torchic learns it first, so a Torchic the game creates knows it in its first slot
        content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_TORCHIC"), row => row.SetList("levelUpLearnset",
        [
            m => m.Set("move", ContentRef.Added(move)).Set("level", 1),
            m => m.Set("move", "MOVE_SCRATCH").Set("level", 1),
            m => m.Set("move", "MOVE_GROWL").Set("level", 1),
        ]));
        mod.FrameFinished += LogIds;
    }

    private ExpansionGame? _game;

    private uint IdOf(string kind, ContentKey key) =>
        _game?.ContentReport is { } report && report.Added[kind].TryGetValue(key, out uint id) ? id : 0;

    // Once, on the first frame: the composed IDs the scenario needs
    private void LogIds()
    {
        uint effect = IdOf(ExpansionContent.MoveEffects, EffectKey), move = IdOf(ExpansionContent.Moves, MoveKey);
        if (!_composedLogged && effect != 0 && move != 0 && _game?.ContentReport is { } report)
        {
            Log.Info($"Composed effect={effect} move={move} moveEffects={report.Counts[ExpansionContent.MoveEffects]}");
            _composedLogged = true;
        }
    }
}
