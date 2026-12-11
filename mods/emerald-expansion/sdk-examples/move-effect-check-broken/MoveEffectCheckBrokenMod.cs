using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.MoveEffectCheckBroken;

/// <summary>
/// Verification of a failing battle script function: the move effect <c>move-effect-check-broken:fizzle</c> runs the plain
/// hit, then a function that sets the attacker's Speed stage and throws. The move FIZZLE uses it. The game must stop naming this
/// mod rather than go on with the battle from a half-done call.
/// </summary>
public sealed class MoveEffectCheckBrokenMod : IMod
{
    private static readonly ContentKey MoveKey = new("move-effect-check-broken", "fizzle");
    private bool _composedLogged;

    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        var battle = game.BattleScripts;
        var fail = battle.Native("fail", call =>
        {
            call.Battler(call.Attacker).SetStatStage(BattleStat.Speed, 12);
            throw new InvalidOperationException("move-effect-check-broken fails on purpose after changing the attacker's Speed");
        });

        var script = battle.Build(s => s
            .AttackCanceler()
            .CallNative(fail)
            .GotoMoveEnd());

        var content = game.Content;
        var effect = content.Add(ExpansionContent.MoveEffects, "fizzle", row => row.CopyFrom("EFFECT_HIT").SetBattleScript(script, battle));
        var move = content.Add(ExpansionContent.Moves, MoveKey.Name, row => row
            .CopyFrom("MOVE_SCRATCH")
            .SetText("name", "FIZZLE")
            .Set("effect", ContentRef.Added(effect), kind: ExpansionContent.MoveEffects));
        content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_TORCHIC"), row => row.SetList("levelUpLearnset",
        [
            m => m.Set("move", ContentRef.Added(move)).Set("level", 1),
            m => m.Set("move", "MOVE_SCRATCH").Set("level", 1),
        ]));
        mod.FrameFinished += () =>
        {
            if (!_composedLogged && game.ContentReport is { } report && report.Added[ExpansionContent.Moves].TryGetValue(MoveKey, out uint move))
            {
                mod.Log.Info($"Composed move={move}");
                _composedLogged = true;
            }
        };
    }
}
