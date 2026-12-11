using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.BehaviourCheckRival;

/// <summary>
/// Verification: a damage modifier for OVERCLOCK that must lose and an AI scorer for HOWL beside behaviour-check's. This
/// mod asks to load below behaviour-check (<c>load_below</c>), so behaviour-check's claims win.
/// </summary>
public sealed class BehaviourCheckRivalMod : IMod
{
    public void Load(Mod mod)
    {
        ExpansionSdk.Attach(mod);
        var overclock = ContentRef.Added(new ContentKey("behaviour-check", "overclock"));
        GameBehaviours.Modifier(mod, BehaviourTarget.Ability(overclock), new TenTimes(mod.Log));
        GameBehaviours.AiScorer(mod, BehaviourTarget.Move(ContentRef.Base("MOVE_HOWL")), new RivalHowl(mod.Log));
    }

    private sealed class TenTimes(ModLog log) : IBattleModifier
    {
        public int ModifyDamage(DamageQuery query, int damage)
        {
            log.Info($"Rival damage applied: {damage * 10}");
            return damage * 10;
        }
    }

    private sealed class RivalHowl(ModLog log) : IAiScorer
    {
        private int _logged;

        public int AdjustScore(AiScoreQuery query, int score)
        {
            if (_logged++ < 4)
            {
                log.Info($"Score owner=behaviour-check-rival attacker={query.Attacker} move={query.Move} game={score} changed={score + 100}");
            }

            return score + 100;
        }
    }
}
