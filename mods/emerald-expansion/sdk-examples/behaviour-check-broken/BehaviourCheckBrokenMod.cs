using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.BehaviourCheckBroken;

/// <summary>Fault injection: a throwing accuracy modifier (SCRATCH) and a damage modifier that changes HP, then throws (SPARK CHARM).</summary>
public sealed class BehaviourCheckBrokenMod : IMod
{
    public void Load(Mod mod)
    {
        ExpansionSdk.Attach(mod);
        GameBehaviours.Modifier(mod, BehaviourTarget.Move(ContentRef.Base("MOVE_SCRATCH")), new BrokenAccuracy());
        GameBehaviours.Modifier(mod, BehaviourTarget.Item(ContentRef.Added(new ContentKey("behaviour-check", "spark-charm"))), new HalfDoneDamage());
    }

    private sealed class BrokenAccuracy : IBattleModifier
    {
        public uint ModifyAccuracy(AccuracyQuery query, uint accuracy) =>
            throw new InvalidOperationException("behaviour-check-broken's accuracy modifier fails (deliberately).");
    }

    private sealed class HalfDoneDamage : IBattleModifier
    {
        public int ModifyDamage(DamageQuery query, int damage)
        {
            if (query.ForAi)
            {
                return damage;
            }

            Battle.Battler(query.Attacker).SetHp(1);
            throw new InvalidOperationException("behaviour-check-broken's damage modifier fails after changing the attacker's HP (deliberately).");
        }
    }
}
