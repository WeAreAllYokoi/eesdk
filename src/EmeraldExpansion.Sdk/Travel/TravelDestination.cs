namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// One destination offered by a <see cref="TravelCaptain"/>: its menu label, where the player lands, and the gate that
/// decides when it is open.
/// </summary>
public sealed record TravelDestination
{
    /// <summary>The destination's name, unique within its Captain, using only lowercase ASCII letters, digits and hyphens (<c>[a-z0-9-]</c>).</summary>
    public required string Name { get; init; }

    /// <summary>The label shown in the Captain's destination menu, at most 16 characters.</summary>
    public required string MenuName { get; init; }

    /// <summary>Where the player stands after the trip.</summary>
    public required TravelSpot LandsAt { get; init; }

    /// <summary>When this destination is open to the player. Defaults to <see cref="TravelGate.Champion"/>.</summary>
    public TravelGate Opens { get; init; } = TravelGate.Champion;

    /// <summary>Optional journey override for this destination; defaults to the Captain's <see cref="TravelCaptain.Journey"/>.</summary>
    public ITravelJourney? Journey { get; init; }

    /// <summary>
    /// The id of the cluster's game server the player travels to, or null to stay on this server (the default). On a game
    /// server the trip saves, hands the character over through the server's travel service, and the destination plays the
    /// arrival; when the server refuses, the Captain says <see cref="TravelLines.Unavailable"/> and gives the ticket back.
    /// In single player the trip is a warp, since the game has every map. On a game server whose cluster has no such
    /// server, the server refuses the trip and the Captain says Unavailable.
    /// </summary>
    public string? Server { get; init; }
}
