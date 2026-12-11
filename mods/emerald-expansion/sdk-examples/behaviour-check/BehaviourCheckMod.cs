using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.BehaviourCheck;

/// <summary>
/// Verification: OVERCLOCK, an added ability (Speed +1 on switching in, 1.5x damage), SPARK CHARM, an added held item
/// (Attack +1 on switching in), Torchic with OVERCLOCK and a mod evolution method (level up holding SPARK CHARM), and an AI
/// scorer that makes HOWL the AI's choice.
/// </summary>
public sealed class BehaviourCheckMod : IMod
{
    private ContentKey _charm;
    private bool _composedLogged;
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");

    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        _game = game;
        _log = mod.Log;
        var content = game.Content;
        var overclock = content.Add(ExpansionContent.Abilities, "overclock", row => row.CopyFrom("ABILITY_RUN_AWAY").SetText("name", "OVERCLOCK"));
        _charm = content.Add(ExpansionContent.Items, "spark-charm", row => row.CopyFrom("ITEM_NUGGET").SetText("name", "SPARK CHARM"));
        ushort method = GameBehaviours.EvolutionMethod(mod, ModKey.Parse("behaviour-check:evolution/holding-spark-charm"), new HoldingCharm(this));
        content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_TORCHIC"), row => row
            .Set("abilities", ContentRef.Added(overclock), index: 0)
            .Set("abilities", ContentRef.Added(overclock), index: 1)
            .Set("abilities", ContentRef.Added(overclock), index: 2)
            .SetList("evolutions", [e => e.Set("method", method).Set("param", 0).Set("targetSpecies", "SPECIES_COMBUSKEN")]));

        GameBehaviours.Ability(mod, ContentRef.Added(overclock), new Overclock(Log));
        GameBehaviours.Modifier(mod, BehaviourTarget.Ability(ContentRef.Added(overclock)), new OverclockDamage(this));
        GameBehaviours.HeldItem(mod, ContentRef.Added(_charm), new SparkCharm(Log));
        GameBehaviours.AiScorer(mod, BehaviourTarget.Move(ContentRef.Base("MOVE_HOWL")), new PreferHowl(Log, "behaviour-check"));
        mod.FrameFinished += LogIds;
    }

    private static readonly ContentKey OverclockKey = new("behaviour-check", "overclock");
    private static readonly ContentKey CharmKey = new("behaviour-check", "spark-charm");

    private ExpansionGame? _game;

    private uint IdOf(string kind, ContentKey key) =>
        _game?.ContentReport is { } report && report.Added[kind].TryGetValue(key, out uint id) ? id : 0;

    private uint CharmId => IdOf(ExpansionContent.Items, CharmKey);

    // Once, on the first frame: the composed IDs the scenario needs
    private void LogIds()
    {
        if (!_composedLogged && CharmId != 0)
        {
            Log.Info($"Composed charm={CharmId} overclock={IdOf(ExpansionContent.Abilities, OverclockKey)}");
            _composedLogged = true;
        }
    }

    private sealed class Overclock(ModLog log) : IAbilityBehaviour
    {
        public uint? OnEvent(AbilityEvent e)
        {
            if (e.Case != "ABILITYEFFECT_ON_SWITCHIN")
            {
                return null;
            }

            // Once per switch-in: the stage goes from unchanged to +1, never further
            var battler = Battle.Battler(e.Battler);
            if (battler.StatStage(BattleStat.Speed) == 6)
            {
                battler.SetStatStage(BattleStat.Speed, 7);
                log.Info($"Overclock battler={e.Battler} speed=7");
            }

            return 0;
        }
    }

    // Modifiers run for every participant with the claimed ability: this one changes only the attacker's damage
    private sealed class OverclockDamage(BehaviourCheckMod mod) : IBattleModifier
    {
        public int ModifyDamage(DamageQuery query, int damage)
        {
            if (Battle.Battler(query.Attacker).Ability != mod.IdOf(ExpansionContent.Abilities, OverclockKey))
            {
                return damage;
            }

            int changed = damage * 3 / 2;
            if (!query.ForAi)
            {
                mod.Log.Info($"Damage attacker={query.Attacker} move={query.Move} game={damage} changed={changed}");
            }

            return changed;
        }
    }

    private sealed class SparkCharm(ModLog log) : IHeldItemBehaviour
    {
        public int? OnEvent(ItemEvent e)
        {
            if (e.Timing != "IsOnSwitchInActivation")
            {
                return null;
            }

            var battler = Battle.Battler(e.ItemBattler);
            if (battler.StatStage(BattleStat.Attack) == 6)
            {
                battler.SetStatStage(BattleStat.Attack, 7);
                log.Info($"Charm battler={e.ItemBattler} attack=7");
            }

            return 0;
        }
    }

    // A level-up method: the game checks level-up evolutions as EVO_MODE_NORMAL in the overworld and EVO_MODE_BATTLE_ONLY after a battle
    private sealed class HoldingCharm(BehaviourCheckMod mod) : IEvolutionMethod
    {
        public bool Matches(EvolutionQuery query)
        {
            bool matches = query.Mode is "EVO_MODE_NORMAL" or "EVO_MODE_BATTLE_ONLY" && query.HeldItem != 0 && query.HeldItem == mod.CharmId;
            if (matches)
            {
                mod.Log.Info($"Evolution species={query.Species} level={query.Level} target={query.TargetSpecies} evolving={query.Evolving}");
            }

            return matches;
        }
    }
}

/// <summary>An AI scorer that puts HOWL far above every other move.</summary>
public sealed class PreferHowl(ModLog log, string owner) : IAiScorer
{
    private int _logged;

    public int AdjustScore(AiScoreQuery query, int score)
    {
        if (_logged++ < 4)
        {
            log.Info($"Score owner={owner} attacker={query.Attacker} move={query.Move} game={score} changed={score + 100}");
        }

        return score + 100;
    }
}
