using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private GameBattleScripts? _battleScripts;

    /// <summary>
    /// Your mod's battle scripts (<see cref="GameBattleScripts"/>): build the battle scripts of the move effects you add
    /// (<see cref="ExpansionContent.MoveEffects"/>) with the curated <see cref="BattleScriptBuilder"/>, and give them C# functions.
    /// </summary>
    /// <exception cref="NotSupportedException">The build has no content registries (the battle script builder is verified against registry-capable builds).</exception>
    /// <exception cref="InvalidOperationException">The build lacks something battle scripts need (<see cref="Capabilities.BattleScripts"/>).</exception>
    public GameBattleScripts BattleScripts => CreateOnce(ref _battleScripts, () =>
    {
        if (SdkHost.Registry is null || !ExpansionContent.IsRegistryCapable(Layout.Descriptor))
        {
            throw new NotSupportedException($"{Surface.Description} has no move effect registry; battle scripts for mods are verified against registry-capable builds.");
        }

        RequireCapability(Capabilities.BattleScripts);
        return new GameBattleScripts(this);
    });
}
