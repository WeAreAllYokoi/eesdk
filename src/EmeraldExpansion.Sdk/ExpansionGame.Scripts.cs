using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private GameScripts? _scripts;
    private GameTrainerScripts? _trainerScripts;
    private GameTrainerSlides? _trainerSlides;
    private GameBattleAi? _battleAi;

    /// <summary>Temporary AI for one battle (<see cref="GameBattleAi"/>): a move scorer or a switching callback.</summary>
    /// <exception cref="InvalidOperationException">The build lacks the setters.</exception>
    public GameBattleAi BattleAi => CreateOnce(ref _battleAi, () => new GameBattleAi(this));

    /// <summary>Trainer slides (<see cref="GameTrainerSlides"/>): messages a trainer slides in with at battle events.</summary>
    /// <exception cref="InvalidOperationException">The build lacks the slide provider.</exception>
    public GameTrainerSlides TrainerSlides => CreateOnce(ref _trainerSlides, () => new GameTrainerSlides(this));

    /// <summary>
    /// Trainer battle composition (<see cref="GameTrainerScripts"/>): change the steps every trainer battle runs. The battles themselves
    /// are <see cref="ScriptBuilder.TrainerBattle"/> commands.
    /// </summary>
    /// <exception cref="InvalidOperationException">The build lacks the composition hook.</exception>
    public GameTrainerScripts TrainerScripts => CreateOnce(ref _trainerScripts, () => new GameTrainerScripts(this));

    /// <summary>
    /// Your mod's event scripts (<see cref="GameScripts"/>): define scripts with the curated <see cref="ScriptBuilder"/>, call C#
    /// from them, call other mods' scripts by key, and run them at the field boundary.
    /// </summary>
    /// <exception cref="NotSupportedException">The build has no scripts for mods (the SDK verified script encoding only for registry-capable builds).</exception>
    /// <exception cref="InvalidOperationException">The build lacks something scripts need (<see cref="Capabilities.Scripts"/>).</exception>
    public GameScripts Scripts => CreateOnce(ref _scripts, () =>
    {
        var registry = ScriptRegistry.Current
            ?? throw new NotSupportedException($"{Surface.Description} has no scripts for mods; the SDK's script builder is verified against registry-capable builds.");
        RequireCapability(Capabilities.Scripts);
        return new GameScripts(this, registry);
    });
}
