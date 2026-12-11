using System.Collections;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Data;

/// <summary>
/// The build's wild Pokémon, <c>gWildMonHeaders</c>: one header per map that has wild encounters, in the game's order, up to the
/// marker row the layout names (<c>mapId</c> is <c>MAP_UNDEFINED</c> from build 37; <c>mapGroup</c> is
/// <c>MAP_GROUP(MAP_UNDEFINED)</c> before it), which ends the table. Headers read the cartridge in place. The
/// Battle Pike and Battle Pyramid tables are not here.
/// </summary>
/// <example>
/// <code>
/// if (game.WildEncounters.Find(game.Ids.Maps["MAP_ROUTE101"]) is { } route101 &amp;&amp; route101.Default.Land is { } grass)
/// {
///     foreach (var slot in grass.Slots)
///     {
///         mod.Log.Info($"{game.Species[slot.Species].Name} Lv{slot.MinLevel}-{slot.MaxLevel}");
///     }
/// }
/// </code>
/// </example>
public sealed class WildEncounterTable : IReadOnlyList<WildEncounterHeader>
{
    private const string Symbol = "gWildMonHeaders";

    private readonly DataContext _data;
    private readonly int _stride;
    private readonly FieldAccess _endField;
    private readonly string _endFieldName;
    private readonly ulong _endValue;
    private readonly uint _originalAddress;
    private uint _countAddress;
    private int? _count;

    internal WildEncounterTable(DataContext data)
    {
        _data = data;
        var table = data.Layout.Table(Symbol);
        if (table.Element is not { } element || table.Until is not { Field: { } endField } until)
        {
            throw new InvalidDataException($"{Symbol} is not a table that ends at a marker row in the {data.Layout.Identity.GameId} layout.");
        }

        var header = data.Layout.Struct(element);
        _stride = header.Size;
        _endField = header.Access(endField);
        _endFieldName = endField;
        _endValue = (ulong)until.Value;
        _originalAddress = data.Game.Symbols.Address(Symbol);
    }

    /// <summary>Where the table starts in the running build.</summary>
    public uint Address => Guest.Machine.Relocations.Contains(Symbol) ? Guest.Machine.Relocations.AddressOf(Symbol) : _originalAddress;

    /// <summary>How many headers precede the terminator in the current table. Recomputed when content composition relocates it.</summary>
    /// <exception cref="InvalidDataException">The table has no end row within <c>MAP_GROUPS_COUNT * 256</c> rows.</exception>
    public int Count
    {
        get
        {
            uint address = Address;
            if (_count is null || _countAddress != address) { _count = CountHeaders(); _countAddress = address; }
            return _count.Value;
        }
    }

    /// <summary>The header at <paramref name="index"/>, in the game's order (the index <c>GetCurrentMapWildMonHeaderId</c> returns).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no header <paramref name="index"/>.</exception>
    public WildEncounterHeader this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{Symbol} has {Count} headers, 0 to {Count - 1}.");
            }

            return new WildEncounterHeader(_data, index, Address + (uint)(index * _stride));
        }
    }

    /// <summary>
    /// The first header for <paramref name="map"/>, as the game finds it, or null when the map has no wild Pokémon. The Altering
    /// Cave has several headers in a row; the game picks among them with <c>VAR_ALTERING_CAVE_WILD_SET</c>, and this returns the first.
    /// </summary>
    public WildEncounterHeader? Find(MapId map)
    {
        for (int i = 0; i < Count; i++)
        {
            var header = this[i];
            if (header.Map == map)
            {
                return header;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public IEnumerator<WildEncounterHeader> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private int CountHeaders()
    {
        // Each header is for one map, so there are fewer than one per map group and number; a table without an end row
        // before that is not what the layout says it is
        int limit = _data.Constant("MAP_GROUPS_COUNT") * 256;
        if (Guest.Machine.NativeMemory.InRange(Address))
        {
            var allocation = Guest.Machine.NativeMemory.Allocations.Single(block => block.Address == Address);
            limit = checked((int)(allocation.Size / (uint)_stride));
        }
        for (int i = 0; i < limit; i++)
        {
            uint header = Address + (uint)(i * _stride);
            if (!Guest.Memory.TryGetSpan(header, _stride, out _))
            {
                break;
            }

            if (_endField.ReadUInt64(header) == _endValue)
            {
                return i;
            }
        }

        throw new InvalidDataException($"{Symbol} at 0x{Address:X8} has no end row ({_endFieldName} {_endValue}) within {limit} rows.");
    }
}

/// <summary>
/// The wild Pokémon of one map, <c>struct WildPokemonHeader</c>: an encounter set for each time of day, read from the cartridge in
/// place.
/// </summary>
public readonly struct WildEncounterHeader : IEquatable<WildEncounterHeader>
{
    private readonly DataContext _data;

    internal WildEncounterHeader(DataContext data, int index, uint address)
    {
        _data = data;
        Index = index;
        Address = address;
    }

    /// <summary>Its index in <c>gWildMonHeaders</c>.</summary>
    public int Index { get; }

    /// <summary>Where the header is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct WildPokemonHeader</c>.</summary>
    public WildPokemonHeaderView View => new(Address);

    /// <summary>The map whose wild encounters the header holds.</summary>
    public MapId Map => new MapField(_data.Layout, "WildPokemonHeader").Read(Address);

    /// <summary>The build's name for the map, like <c>MAP_ROUTE101</c>, or null if the source names none.</summary>
    public string? MapName => _data.Ids.Maps.NameOf(Map);

    /// <summary>How many encounter sets it has, one per time of day (<c>TIMES_OF_DAY_COUNT</c>).</summary>
    public int TimesOfDay => _data.Layout.Struct("WildPokemonHeader")["encounterTypes"].Dimensions[0];

    /// <summary>
    /// The encounter set for time of day 0 (<c>TIME_OF_DAY_DEFAULT</c>), the only one the game reads while
    /// <c>OW_TIME_OF_DAY_ENCOUNTERS</c> is off.
    /// </summary>
    public WildEncounterSet Default => Encounters(0);

    /// <summary>The encounter set for a time of day (<c>enum TimeOfDay</c>, from 0).</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such time of day.</exception>
    public WildEncounterSet Encounters(int timeOfDay) => new(_data, View.EncounterTypes(timeOfDay).Address);

    /// <summary>Whether both are the same header.</summary>
    public static bool operator ==(WildEncounterHeader left, WildEncounterHeader right) => left.Equals(right);

    /// <summary>Whether they are different headers.</summary>
    public static bool operator !=(WildEncounterHeader left, WildEncounterHeader right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(WildEncounterHeader other) => Address == other.Address;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is WildEncounterHeader other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)Address;

    /// <inheritdoc/>
    public override string ToString() => $"wild Pokémon of {MapName ?? (Map.IsAdded ? $"added map {Map.Value}" : $"map {Map.Group}.{Map.Num}")} at 0x{Address:X8}";
}

/// <summary>Where on a map a wild Pokémon is met.</summary>
public enum WildArea
{
    /// <summary>Grass and caves (<c>landMonsInfo</c>, <c>NUM_LAND_MONS_ENCOUNTER_SLOTS</c> slots).</summary>
    Land,

    /// <summary>Surfing (<c>waterMonsInfo</c>).</summary>
    Water,

    /// <summary>Rock Smash (<c>rockSmashMonsInfo</c>).</summary>
    RockSmash,

    /// <summary>Fishing with any rod (<c>fishingMonsInfo</c>); the game gives each rod its own range of slots.</summary>
    Fishing,

    /// <summary>Hidden Pokémon (<c>hiddenMonsInfo</c>).</summary>
    Hidden,
}

/// <summary>The encounters of one map at one time of day, <c>struct WildEncounterTypes</c>. An area the map lacks is null.</summary>
public readonly struct WildEncounterSet
{
    private readonly DataContext _data;

    internal WildEncounterSet(DataContext data, uint address)
    {
        _data = data;
        Address = address;
    }

    /// <summary>Where the set is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct WildEncounterTypes</c>.</summary>
    public WildEncounterTypesView View => new(Address);

    /// <summary>Grass and caves, or null.</summary>
    public WildEncounterArea? Land => Area(WildArea.Land);

    /// <summary>Surfing, or null.</summary>
    public WildEncounterArea? Water => Area(WildArea.Water);

    /// <summary>Rock Smash, or null.</summary>
    public WildEncounterArea? RockSmash => Area(WildArea.RockSmash);

    /// <summary>Fishing, or null.</summary>
    public WildEncounterArea? Fishing => Area(WildArea.Fishing);

    /// <summary>Hidden Pokémon, or null.</summary>
    public WildEncounterArea? Hidden => Area(WildArea.Hidden);

    /// <summary>One area, or null when the map has none there.</summary>
    public WildEncounterArea? Area(WildArea area)
    {
        var view = View;
        (uint info, string slots) = area switch
        {
            WildArea.Land => (view.LandMonsInfo, "NUM_LAND_MONS_ENCOUNTER_SLOTS"),
            WildArea.Water => (view.WaterMonsInfo, "NUM_WATER_MONS_ENCOUNTER_SLOTS"),
            WildArea.RockSmash => (view.RockSmashMonsInfo, "NUM_ROCK_SMASH_MONS_ENCOUNTER_SLOTS"),
            WildArea.Fishing => (view.FishingMonsInfo, "NUM_FISHING_MONS_ENCOUNTER_SLOTS"),
            WildArea.Hidden => (view.HiddenMonsInfo, "NUM_HIDDEN_MONS_ENCOUNTER_SLOTS"),
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
        };
        return info == 0 ? null : new WildEncounterArea(area, info, _data.Constant(slots));
    }
}

/// <summary>The encounters of one area, <c>struct WildPokemonInfo</c>: how often they happen and what each slot holds.</summary>
public sealed class WildEncounterArea
{
    private readonly int _slotCount;

    internal WildEncounterArea(WildArea area, uint address, int slotCount)
    {
        Area = area;
        Address = address;
        _slotCount = slotCount;
    }

    /// <summary>Which area it is.</summary>
    public WildArea Area { get; }

    /// <summary>Where the <c>struct WildPokemonInfo</c> is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct WildPokemonInfo</c>.</summary>
    public WildPokemonInfoView View => new(Address);

    /// <summary>The encounter rate; the higher, the more often.</summary>
    public int EncounterRate => View.EncounterRate;

    /// <summary>The slots, in the game's order (its encounter odds go by slot); empty when the area lists no Pokémon.</summary>
    public IReadOnlyList<WildSlot> Slots
    {
        get
        {
            uint list = View.WildPokemon;
            if (list == 0)
            {
                return [];
            }

            var slots = new WildSlot[_slotCount];
            for (int i = 0; i < slots.Length; i++)
            {
                var mon = WildPokemonView.ElementAt(list, i);
                slots[i] = new WildSlot(i, checked((int)mon.Species), mon.MinLevel, mon.MaxLevel);
            }

            return slots;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Area} encounters at 0x{Address:X8}";
}

/// <summary>One wild Pokémon slot, <c>struct WildPokemon</c>.</summary>
/// <param name="Index">The slot's place in its area.</param>
/// <param name="Species">The species, a <c>SPECIES_</c> id.</param>
/// <param name="MinLevel">The lowest level it is met at.</param>
/// <param name="MaxLevel">The highest level it is met at.</param>
public readonly record struct WildSlot(int Index, int Species, int MinLevel, int MaxLevel);
