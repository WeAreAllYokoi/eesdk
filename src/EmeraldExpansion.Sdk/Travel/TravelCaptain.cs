namespace EmeraldExpansion.Sdk.Travel;

/// <summary>A tile on a map where a fast-travel Captain stands or where the player lands after a trip.</summary>
/// <param name="Map">The map: a base map (<c>MAP_</c>) or one a mod added (<c>mod-id:name</c>).</param>
/// <param name="X">The x coordinate on <paramref name="Map"/>.</param>
/// <param name="Y">The y coordinate on <paramref name="Map"/>.</param>
public readonly record struct TravelSpot(ContentRef Map, int X, int Y);

/// <summary>Which way a fast-travel Captain faces before the player talks to them.</summary>
public enum TravelFacing
{
    /// <summary>Facing south (<c>MOVEMENT_TYPE_FACE_DOWN</c>).</summary>
    Down,

    /// <summary>Facing north (<c>MOVEMENT_TYPE_FACE_UP</c>).</summary>
    Up,

    /// <summary>Facing west (<c>MOVEMENT_TYPE_FACE_LEFT</c>).</summary>
    Left,

    /// <summary>Facing east (<c>MOVEMENT_TYPE_FACE_RIGHT</c>).</summary>
    Right,
}

/// <summary>
/// A fast-travel Captain NPC: where they stand, how they look, the ticket and dialogue they use, and the 1 to 8
/// destinations their menu offers.
/// </summary>
public sealed record TravelCaptain
{
    /// <summary>The Captain's name, unique in your mod, using only lowercase ASCII letters, digits and hyphens (<c>[a-z0-9-]</c>).</summary>
    public required string Name { get; init; }

    /// <summary>Where the Captain NPC stands.</summary>
    public required TravelSpot Spot { get; init; }

    /// <summary>Which way the Captain faces before being spoken to.</summary>
    public TravelFacing Facing { get; init; } = TravelFacing.Down;

    /// <summary>The Captain's object-event graphics: a base <c>OBJ_EVENT_GFX_</c> name or graphics a mod added.</summary>
    public ContentRef Graphics { get; init; } = ContentRef.Base("OBJ_EVENT_GFX_CAPTAIN");

    /// <summary>
    /// The Captain's local ID on <see cref="Spot"/>'s map (1 to 239, excluding 127 / <c>LOCALID_CAMERA</c>), or 0 to let the
    /// SDK pick an ID from 220 down that none of this mod's other Captains on that map uses.
    /// </summary>
    public int LocalId { get; init; }

    /// <summary>How much a ticket costs, or 0 for free travel that needs no ticket.</summary>
    public uint Price { get; init; }

    /// <summary>The ticket item required and sold when <see cref="Price"/> is above 0; ignored when <see cref="Price"/> is 0.</summary>
    public ContentRef? Ticket { get; init; }

    /// <summary>What the Captain says at each step. Defaults to <see cref="TravelLines.Default"/>.</summary>
    public TravelLines Lines { get; init; } = TravelLines.Default;

    /// <summary>The destinations this Captain offers (1 to 8).</summary>
    public required IReadOnlyList<TravelDestination> Destinations { get; init; }

    /// <summary>Animated journey replacing the plain warp, or null for a plain warp.</summary>
    public ITravelJourney? Journey { get; init; }
}
