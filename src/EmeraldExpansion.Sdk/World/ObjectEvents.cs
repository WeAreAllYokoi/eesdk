using System.Collections;
using System.Globalization;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// The game's object events, <c>gObjectEvents</c>: the player, NPCs, followers and the like on the loaded maps, by slot. Slots
/// whose object is gone stay in the table with <see cref="ObjectEvent.IsActive"/> false. Members read the game when you read them.
/// </summary>
/// <example>
/// <code>
/// if (game.ObjectEvents.PlayerObject is { } player)
/// {
///     mod.Log.Info($"The player stands at ({player.MapX}, {player.MapY}), elevation {player.Elevation}.");
/// }
/// </code>
/// </example>
public sealed class ObjectEventTable : IReadOnlyList<ObjectEvent>
{
    private readonly ExpansionGame _game;
    private readonly uint _playerAvatar;
    private readonly int _stride;

    internal ObjectEventTable(ExpansionGame game)
    {
        _game = game;
        var table = game.Layout.Table("gObjectEvents");
        if (table.Element is not { } element || table.Dimensions.Count != 1)
        {
            throw new InvalidDataException($"gObjectEvents is not a one-dimensional table in the {game.Layout.Identity.GameId} layout.");
        }

        Address = game.Symbols.Address("gObjectEvents");
        Count = table.Dimensions[0];
        _stride = game.Layout.Struct(element).Size;
        _playerAvatar = game.Symbols.Address("gPlayerAvatar");
    }

    /// <summary>Where <c>gObjectEvents</c> is.</summary>
    public uint Address { get; }

    /// <summary>How many slots the table has (<c>OBJECT_EVENTS_COUNT</c>).</summary>
    public int Count { get; }

    /// <summary>The object event in <paramref name="slot"/>, active or not.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such slot.</exception>
    public ObjectEvent this[int slot]
    {
        get
        {
            if ((uint)slot >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, $"gObjectEvents has {Count} slots, 0 to {Count - 1}.");
            }

            return new ObjectEvent(_game, slot, Address + (uint)(slot * _stride));
        }
    }

    /// <summary>The objects that are active now.</summary>
    public IEnumerable<ObjectEvent> Active => this.Where(objectEvent => objectEvent.IsActive);

    /// <summary><c>gPlayerAvatar</c>, which says which slot is the player's.</summary>
    public PlayerAvatarView PlayerAvatar => new(_playerAvatar);

    /// <summary>
    /// The player's object: the slot <c>gPlayerAvatar.objectEventId</c> names, or null when it names none or that slot is not
    /// active (before the overworld has set the player up).
    /// </summary>
    public ObjectEvent? PlayerObject
    {
        get
        {
            int slot = PlayerAvatar.ObjectEventId;
            return slot < Count && this[slot] is { IsActive: true } player ? player : null;
        }
    }

    /// <summary>
    /// The following Pokémon: the active object with local id <c>OBJ_EVENT_ID_FOLLOWER</c>, or null. The game's own followers
    /// are off by default (<c>OW_FOLLOWERS_ENABLED</c> is FALSE), so there is one only when a mod turns them on or spawns one.
    /// </summary>
    public ObjectEvent? Follower => FindByLocalId(_game.Ids.ObjectEventIds["OBJ_EVENT_ID_FOLLOWER"]);

    /// <summary>
    /// The first active object with <paramref name="localId"/> on any map, as the game's <c>GetObjectEventIdByLocalId</c> finds
    /// it, or null. The game looks objects up this way for the ids from <c>OBJ_EVENT_ID_DYNAMIC_BASE</c> up (the player and
    /// the followers).
    /// </summary>
    public ObjectEvent? FindByLocalId(int localId)
    {
        foreach (var objectEvent in this)
        {
            if (objectEvent.IsActive && objectEvent.LocalId == localId)
            {
                return objectEvent;
            }
        }

        return null;
    }

    /// <summary>
    /// The active object with <paramref name="localId"/> from <paramref name="map"/>'s events, or null: the search
    /// <c>GetObjectEventIdByLocalIdAndMap</c> makes for a map's own objects (ids below <c>OBJ_EVENT_ID_DYNAMIC_BASE</c>).
    /// </summary>
    public ObjectEvent? FindByLocalId(int localId, MapId map)
    {
        foreach (var objectEvent in this)
        {
            if (objectEvent.IsActive && objectEvent.LocalId == localId && objectEvent.Map == map)
            {
                return objectEvent;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public IEnumerator<ObjectEvent> GetEnumerator()
    {
        for (int slot = 0; slot < Count; slot++)
        {
            yield return this[slot];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// One slot of <c>gObjectEvents</c>, <c>struct ObjectEvent</c>, read in place: every property reads the game now. Every member of
/// the C struct is on <see cref="View"/>.
/// </summary>
public readonly struct ObjectEvent : IEquatable<ObjectEvent>
{
    private readonly ExpansionGame _game;

    internal ObjectEvent(ExpansionGame game, int slot, uint address)
    {
        _game = game;
        Slot = slot;
        Address = address;
    }

    /// <summary>Its slot in <c>gObjectEvents</c> (the object event id the game's functions take).</summary>
    public int Slot { get; }

    /// <summary>Where it is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct ObjectEvent</c>.</summary>
    public ObjectEventView View => new(Address);

    /// <summary>Whether the slot holds an object.</summary>
    public bool IsActive => View.Active != 0;

    /// <summary>Its local id: its number in its map's events, or an <c>OBJ_EVENT_ID_</c> such as <c>OBJ_EVENT_ID_PLAYER</c>.</summary>
    public int LocalId => View.LocalId;

    /// <summary>The map whose events it belongs to.</summary>
    public MapId Map => new MapField(_game.Layout, "ObjectEvent").Read(Address);

    /// <summary>What it looks like (<c>OBJ_EVENT_GFX_</c>, or a species with <c>OBJ_EVENT_MON</c> bits for Pokémon).</summary>
    public int GraphicsId => View.GraphicsId;

    /// <summary>How it moves (<c>MOVEMENT_TYPE_</c>; <see cref="GameIds.MovementTypes"/> has the names).</summary>
    public int MovementType => View.MovementType;

    /// <summary>The x coordinate it stands on, as the game stores it: map coordinates plus <c>MAP_OFFSET</c>.</summary>
    public int X => View.CurrentCoords.X;

    /// <summary>The y coordinate it stands on, as the game stores it: map coordinates plus <c>MAP_OFFSET</c>.</summary>
    public int Y => View.CurrentCoords.Y;

    /// <summary>The x coordinate on the map, the one <see cref="PlayerLocation.X"/> and scripts use.</summary>
    public int MapX => X - MapOffset;

    /// <summary>The y coordinate on the map, the one <see cref="PlayerLocation.Y"/> and scripts use.</summary>
    public int MapY => Y - MapOffset;

    /// <summary>The elevation it stands at (<c>currentElevation</c>, 4 bits).</summary>
    public int Elevation => View.CurrentElevation;

    /// <summary>The direction it faces (<c>DIR_</c>).</summary>
    public int FacingDirection => View.FacingDirection;

    /// <summary>Whether it is hidden from view (<c>invisible</c>).</summary>
    public bool IsInvisible => View.Invisible != 0;

    /// <summary>Whether it is the player's object (<c>isPlayer</c>).</summary>
    public bool IsPlayer => View.IsPlayer != 0;

    /// <summary>Whether the game has frozen it (<c>FreezeObjectEvent</c>).</summary>
    public bool IsFrozen => View.Frozen != 0;

    /// <summary>Its sprite, an index into <c>gSprites</c>.</summary>
    public int SpriteId => View.SpriteId;

    private int MapOffset => checked((int)_game.Layout.Constant("MAP_OFFSET"));

    /// <summary>Whether both are the same slot.</summary>
    public static bool operator ==(ObjectEvent left, ObjectEvent right) => left.Equals(right);

    /// <summary>Whether they are different slots.</summary>
    public static bool operator !=(ObjectEvent left, ObjectEvent right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(ObjectEvent other) => Address == other.Address;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ObjectEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)Address;

    /// <inheritdoc/>
    public override string ToString() => IsActive
        ? string.Create(CultureInfo.InvariantCulture, $"object event {Slot}: local id {LocalId}, graphics 0x{GraphicsId:X4} at ({MapX}, {MapY})")
        : string.Create(CultureInfo.InvariantCulture, $"object event {Slot}: inactive");
}
