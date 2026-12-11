using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.BehaviourCheckUnsafe;

/// <summary>Fault injection: an ability whose switch-in writes HP the game's own way and then throws.</summary>
public sealed class BehaviourCheckUnsafeMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        var brittle = game.Content.Add(ExpansionContent.Abilities, "brittle", row => row.CopyFrom("ABILITY_RUN_AWAY").SetText("name", "BRITTLE"));
        game.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_MUDKIP"), row => row
            .Set("abilities", ContentRef.Added(brittle), index: 0)
            .Set("abilities", ContentRef.Added(brittle), index: 1)
            .Set("abilities", ContentRef.Added(brittle), index: 2));
        GameBehaviours.Ability(mod, ContentRef.Added(brittle), new Brittle(mod.Log));
    }

    private sealed class Brittle(ModLog log) : IAbilityBehaviour
    {
        public uint? OnEvent(AbilityEvent e)
        {
            if (e.Case != "ABILITYEFFECT_ON_SWITCHIN")
            {
                return null;
            }

            var battler = Battle.Battler(e.Battler);
            log.Info($"Brittle battler={e.Battler} hp={battler.Hp}: writing HP the game's way, then failing");
            // struct BattlePokemon's hp (offset 64 in this build), written as the game writes memory: it costs cycles
            Guest.Memory.Write16(battler.Address + 64, 1);
            throw new InvalidOperationException("behaviour-check-unsafe's ability fails after a game-visible write (deliberately).");
        }
    }
}
