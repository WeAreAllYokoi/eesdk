using EmeraldExpansion.Sdk.Data;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// The loaded map's header, <c>gMapHeader</c>: the game copies the current map's header here when it loads the map. Every
/// property reads the game now; every member of the C struct is on <see cref="View"/>.
/// </summary>
public sealed class MapHeaderInfo
{
    private readonly GameIds _ids;

    internal MapHeaderInfo(ExpansionGame game)
    {
        _ids = game.Ids;
        Address = game.Symbols.Address("gMapHeader");
    }

    /// <summary>Where <c>gMapHeader</c> is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct MapHeader</c>.</summary>
    public MapHeaderView View => new(Address);

    /// <summary>The kind of map (<c>MAP_TYPE_</c>: town, city, route, indoor...).</summary>
    public int MapType => View.MapType;

    /// <summary>The build's name for <see cref="MapType"/>, like <c>MAP_TYPE_INDOOR</c>, or null if the source names none.</summary>
    public string? MapTypeName => _ids.MapTypes.NameOf(MapType);

    /// <summary>The map layout (<c>LAYOUT_</c>; 32-bit from build 37, whose added layouts start at 0x10000).</summary>
    public uint MapLayoutId => View.MapLayoutId;

    /// <summary>The map's music (<c>MUS_</c>).</summary>
    public int Music => View.Music;

    /// <summary>The region map section the map belongs to (<c>MAPSEC_</c>).</summary>
    public int RegionMapSectionId => checked((int)View.RegionMapSectionId);

    /// <summary>The map's weather (<c>WEATHER_</c>).</summary>
    public int Weather => View.Weather;

    /// <summary>The map's floor number (<c>floorNumber</c>).</summary>
    public int FloorNumber => View.FloorNumber;

    /// <summary>The battle scene the map's battles use (<c>MAP_BATTLE_SCENE_</c>).</summary>
    public int BattleType => View.BattleType;

    /// <summary>Whether the player may ride a bike here.</summary>
    public bool AllowCycling => View.AllowCycling;

    /// <summary>Whether Escape Rope and Dig work here.</summary>
    public bool AllowEscaping => View.AllowEscaping;

    /// <summary>Whether the player may run here.</summary>
    public bool AllowRunning => View.AllowRunning;

    /// <summary>Whether the game shows the map's name on entering it.</summary>
    public bool ShowMapName => View.ShowMapName;

    /// <summary>Whether the map is a cave (<c>cave</c>).</summary>
    public bool IsCave => View.Cave;

    /// <inheritdoc/>
    public override string ToString() => $"gMapHeader: {MapTypeName ?? MapType.ToString(System.Globalization.CultureInfo.InvariantCulture)}, layout {MapLayoutId}";
}
