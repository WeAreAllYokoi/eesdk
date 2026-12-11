namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private GameEvents? _events;
    private ExpansionLink? _link;

    /// <summary>
    /// Moments of the game your mod can listen for: a new game, continuing, the save being read and written, entering a map,
    /// battles starting and ending, Pokémon being created, and flags and vars changing. Each event hooks the game only once your
    /// mod first subscribes to it, and the hook belongs to your mod.
    /// </summary>
    public GameEvents Events => CreateOnce(ref _events, () => new GameEvents(this));

    /// <summary>
    /// Link play: the host's link session and a way to end it, and the moments the game's link trades and battles complete or
    /// fail. Getting it never throws; subscribing to a workflow event checks <see cref="Capabilities.Link"/>.
    /// </summary>
    public ExpansionLink Link => CreateOnce(ref _link, () => new ExpansionLink(this));
}
