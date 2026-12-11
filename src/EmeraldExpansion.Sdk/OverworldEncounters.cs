
namespace EmeraldExpansion.Sdk;

/// <summary>Which live native encounter objects to count. These are SDK names, not guest enum ordinals.</summary>
public enum OverworldEncounterKind
{
    /// <summary>Every live overworld encounter object, generated or manual (<c>OWE_ANY</c>).</summary>
    All,

    /// <summary>Encounter objects the game spawned itself (<c>OWE_GENERATED</c>).</summary>
    Generated,

    /// <summary>Encounter objects placed on the map as manual encounters (<c>OWE_MANUAL</c>).</summary>
    Manual
}

/// <summary>
/// Select retained overworld encounter behavior before startup. Native generation still needs a loaded eligible map,
/// encounter data, free object/sprite/palette capacity and its ordinary player, Repel, DexNav and script conditions.
/// Existing generated objects use the normal ObjectEvent lifecycle; selecting a policy creates no saved state.
/// </summary>
public sealed partial class GameOverworldEncounters
{
    private readonly ExpansionGame _game;
    /// <summary>The retained query surface. Activation also requires the independent policy's measured identity.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_OverworldEncountersAvailable()->u32", "ADMG_OverworldEncountersEnabled()->u32", "GetNumberOfActiveOWEs(u32)->u32"],
        constants: ["OWE_ANY", "OWE_GENERATED", "OWE_MANUAL"]);
    internal GameOverworldEncounters(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "overworld wild encounters");
    }
    /// <summary>Whether the target retained the required Pokémon object graphics implementation.</summary>
    public bool IsAvailable(GuestContext context) => Boolean(_game.Functions.Call(context, "ADMG_OverworldEncountersAvailable").Value);
    /// <summary>Whether automatic generation is selected and its compiled prerequisite is present. Field conditions may still prevent a spawn.</summary>
    public bool IsAutomaticSelected(GuestContext context) => Boolean(_game.Functions.Call(context, "ADMG_OverworldEncountersEnabled").Value);
    /// <summary>Count active native objects; manually placed encounters remain queryable when automatic generation is disabled.</summary>
    public uint Count(GuestContext context, OverworldEncounterKind kind = OverworldEncounterKind.All) =>
        _game.Functions.Call(context, "GetNumberOfActiveOWEs", Kind(kind)).Value;
    /// <summary>
    /// Remove generated encounters synchronously at an idle field boundary and return how many were removed.
    /// This preserves manually placed encounters. Call from RunAtFieldBoundary work; it does not enqueue or claim deferred success.
    /// </summary>
    public uint RemoveGenerated(GuestContext context)
    {
        if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("Remove generated encounters at an idle field boundary.");
        _game.Validator.Require(Requirements.Create(functions: ["DespawnAllOverworldWildEncounters(u32,u32)->void"]), "remove generated overworld encounters");
        uint before = Count(context, OverworldEncounterKind.Generated);
        _game.Functions.Call(context, "DespawnAllOverworldWildEncounters", Kind(OverworldEncounterKind.Generated), 0);
        uint after = Count(context, OverworldEncounterKind.Generated);
        if (after > before) throw new InvalidDataException("The native encounter count increased during synchronous cleanup.");
        return before - after;
    }
    private uint Kind(OverworldEncounterKind kind)
    {
        string name = kind switch { OverworldEncounterKind.All => "OWE_ANY", OverworldEncounterKind.Generated => "OWE_GENERATED", OverworldEncounterKind.Manual => "OWE_MANUAL", _ => throw new ArgumentOutOfRangeException(nameof(kind)) };
        if (!_game.Layout.Descriptor.TryGetNamedValue(name, out long value) || value < 0 || value > uint.MaxValue)
            throw new InvalidDataException($"The target has no measured {name} encounter identity.");
        return (uint)value;
    }
    private static bool Boolean(uint value) => value <= 1 ? value != 0 : throw new InvalidDataException("The native encounter query returned a non-Boolean value.");
}

public sealed partial class ExpansionGame
{
    private GameOverworldEncounters? _overworldEncounters;
    /// <summary>The native visible encounter controls, live counts and field cleanup operation.</summary>
    public GameOverworldEncounters OverworldEncounters => CreateOnce(ref _overworldEncounters, () => new GameOverworldEncounters(this));
}
