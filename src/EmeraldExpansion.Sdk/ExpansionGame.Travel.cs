using EmeraldExpansion.Sdk.Travel;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private FastTravel? _fastTravel;

    /// <summary>Fast-travel Captains and ticket items for your mod (<see cref="Travel.FastTravel"/>).</summary>
    public FastTravel FastTravel => CreateOnce(ref _fastTravel, () => new FastTravel(this));
}
