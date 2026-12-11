using EmeraldExpansion.Sdk.Maps;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private GameMaps? _maps;

    /// <summary>The game's maps: enumeration, metadata and teleport; maps, tilesets, graphics, sections and heal locations as mod content.</summary>
    public GameMaps Maps => CreateOnce(ref _maps, () => new GameMaps(this));
}
