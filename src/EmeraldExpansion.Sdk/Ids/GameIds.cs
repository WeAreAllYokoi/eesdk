using System.Collections;
using System.Collections.Frozen;
using System.Text.Json;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// The build's own names for its ids, with the values its compiler gives them: <c>SPECIES_PIKACHU</c>, <c>MOVE_TACKLE</c>,
/// <c>FLAG_SYS_POKEDEX_GET</c>, <c>MAP_LITTLEROOT_TOWN</c> and so on. They are data of the running build, read from its layout,
/// so a mod never compiles a number in.
/// </summary>
public sealed class GameIds
{
    private readonly FrozenDictionary<string, IdTable> _tables;

    private GameIds(FrozenDictionary<string, IdTable> tables, MapIdTable maps)
    {
        _tables = tables;
        Maps = maps;
    }

    /// <summary><c>SPECIES_</c> enumerators of <c>enum Species</c>.</summary>
    public IdTable Species => _tables["species"];

    /// <summary><c>MOVE_</c> enumerators of <c>enum Move</c>.</summary>
    public IdTable Moves => _tables["moves"];

    /// <summary><c>ITEM_</c> enumerators of <c>enum Item</c>.</summary>
    public IdTable Items => _tables["items"];

    /// <summary><c>ABILITY_</c> enumerators of <c>enum Ability</c>.</summary>
    public IdTable Abilities => _tables["abilities"];

    /// <summary><c>TYPE_</c> enumerators of <c>enum Type</c>.</summary>
    public IdTable Types => _tables["types"];

    /// <summary><c>NATURE_</c> macros below <c>NUM_NATURES</c>.</summary>
    public IdTable Natures => _tables["natures"];

    /// <summary>The Hoenn <c>TRAINER_</c> macros of <c>constants/opponents.h</c>, below <c>TRAINERS_COUNT</c>.</summary>
    public IdTable Trainers => _tables["trainers"];

    /// <summary>Every <c>FLAG_</c> macro, lowercase ones like <c>FLAG_UNUSED_0x020</c> included.</summary>
    public IdTable Flags => _tables["flags"];

    /// <summary>Every <c>VAR_</c> macro, lowercase ones like <c>VAR_UNUSED_0x404E</c> included.</summary>
    public IdTable Vars => _tables["vars"];

    /// <summary><c>MOVEMENT_TYPE_</c> macros.</summary>
    public IdTable MovementTypes => _tables["movementTypes"];

    /// <summary><c>MAP_TYPE_</c> enumerators of <c>enum MapType</c>.</summary>
    public IdTable MapTypes => _tables["mapTypes"];

    /// <summary><c>OBJ_EVENT_ID_</c> macros (<c>OBJ_EVENT_ID_PLAYER</c>, <c>OBJ_EVENT_ID_FOLLOWER</c>...).</summary>
    public IdTable ObjectEventIds => _tables["objectEventIds"];

    /// <summary><c>MAP_</c> map ids, as map group and map number.</summary>
    public MapIdTable Maps { get; }

    /// <summary>Every table by its layout name (<c>species</c>, <c>flags</c>, <c>maps</c>...). The map table's values are <c>group &lt;&lt; 8 | num</c>.</summary>
    public IReadOnlyDictionary<string, IdTable> Tables => _tables;

    internal static GameIds Read(JsonElement ids)
    {
        var tables = new Dictionary<string, IdTable>(StringComparer.Ordinal);
        foreach (var table in ids.EnumerateObject())
        {
            var names = table.Value.GetProperty("names").EnumerateObject().Select(p => KeyValuePair.Create(p.Name, p.Value.GetInt32())).ToList();
            tables.Add(table.Name, new IdTable(table.Name, names));
        }

        foreach (string required in (string[])["species", "moves", "items", "abilities", "types", "natures", "trainers", "flags", "vars", "maps", "movementTypes", "mapTypes", "objectEventIds"])
        {
            if (!tables.TryGetValue(required, out var table) || table.Count == 0)
            {
                throw new InvalidDataException($"The layout has no {required} names.");
            }
        }

        return new GameIds(tables.ToFrozenDictionary(StringComparer.Ordinal), new MapIdTable(tables["maps"]));
    }
}

/// <summary>Names and values of one kind of id, in the order the build's source defines them.</summary>
public sealed class IdTable : IReadOnlyCollection<KeyValuePair<string, int>>
{
    private readonly List<KeyValuePair<string, int>> _entries;
    private readonly FrozenDictionary<string, int> _byName;
    private readonly FrozenDictionary<int, string> _byValue;

    internal IdTable(string name, List<KeyValuePair<string, int>> entries)
    {
        Name = name;
        _entries = entries;
        _byName = entries.ToFrozenDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal);
        var byValue = new Dictionary<int, string>();
        foreach (var (key, value) in entries)
        {
            byValue.TryAdd(value, key);
        }

        _byValue = byValue.ToFrozenDictionary();
    }

    /// <summary>The table's name in the layout (<c>species</c>).</summary>
    public string Name { get; }

    /// <summary>How many names the table has.</summary>
    public int Count => _entries.Count;

    /// <summary>The value of a name, like <c>Ids.Species["SPECIES_PIKACHU"]</c>.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such name.</exception>
    public int this[string name] => _byName.TryGetValue(name, out int value) ? value : throw new KeyNotFoundException($"This build has no {Name} name {name}.");

    /// <summary>The value of a name, if the build has it.</summary>
    public bool TryGetValue(string name, out int value) => _byName.TryGetValue(name, out value);

    /// <summary>Whether the build has the name.</summary>
    public bool Contains(string name) => _byName.ContainsKey(name);

    /// <summary>The first name the source gives a value (aliases come after it), or null if none does.</summary>
    public string? NameOf(int value) => _byValue.GetValueOrDefault(value);

    /// <summary>Every name with a value, in source order.</summary>
    public IEnumerable<string> NamesOf(int value) => _entries.Where(e => e.Value == value).Select(e => e.Key);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => _entries.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// A map's identity: one 32-bit value, as the game's <c>MapId</c>. The build's own maps keep their source values,
/// <c>MAP_GROUP(map) &lt;&lt; 8 | MAP_NUM(map)</c>; maps added at run time start at <see cref="FirstAdded"/> and have no group or
/// number.
/// </summary>
/// <param name="Value">The MapId.</param>
public readonly record struct MapId(uint Value)
{
    /// <summary>The first value of a map added at run time (<c>FIRST_ADDED_MAP</c>).</summary>
    public const uint FirstAdded = 0x10000;

    /// <summary>One of the build's own maps, by its group and its number in the group.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The group or the number is not 0-255.</exception>
    public MapId(int group, int num)
        : this(group is >= 0 and <= 0xFF && num is >= 0 and <= 0xFF
            ? (uint)(group << 8 | num)
            : throw new ArgumentOutOfRangeException(nameof(group), $"A base map's group and number are 0-255, not {group} and {num}."))
    {
    }

    /// <summary>Whether this is a map added at run time rather than one of the build's own.</summary>
    public bool IsAdded => Value >= FirstAdded;

    /// <summary>The map group of one of the build's own maps (<c>MAP_GROUP(map)</c>).</summary>
    /// <exception cref="InvalidOperationException">The map was added at run time and has no group.</exception>
    public int Group => IsAdded ? throw new InvalidOperationException($"{this} was added at run time and has no group.") : (int)(Value >> 8);

    /// <summary>The number in its group of one of the build's own maps (<c>MAP_NUM(map)</c>).</summary>
    /// <exception cref="InvalidOperationException">The map was added at run time and has no number.</exception>
    public int Num => IsAdded ? throw new InvalidOperationException($"{this} was added at run time and has no number.") : (int)(Value & 0xFF);

    /// <summary>The map of a source value.</summary>
    public static MapId FromValue(int value) => new(unchecked((uint)value));

    /// <summary>The map as the Gen III field readers (<see cref="ADMG101.Gen3Field.FieldPresentation"/>) name it: the same value.</summary>
    public static implicit operator ADMG101.Gen3Field.Gen3MapId(MapId map) => new(map.Value);

    /// <summary>A map the Gen III field readers report, as the SDK names it: the same value.</summary>
    public static explicit operator MapId(ADMG101.Gen3Field.Gen3MapId map) => new(map.Value);

    /// <inheritdoc/>
    public override string ToString() => IsAdded
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"map 0x{Value:X}")
        : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"map {Value >> 8}.{Value & 0xFF}");
}

/// <summary>The build's <c>MAP_</c> names.</summary>
public sealed class MapIdTable : IReadOnlyCollection<KeyValuePair<string, MapId>>
{
    private readonly IdTable _values;

    internal MapIdTable(IdTable values)
    {
        _values = values;
    }

    /// <summary>How many map names the build has.</summary>
    public int Count => _values.Count;

    /// <summary>A map by name, like <c>Ids.Maps["MAP_ROUTE101"]</c>.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such map.</exception>
    public MapId this[string name] => MapId.FromValue(_values[name]);

    /// <summary>A map by name, if the build has it.</summary>
    public bool TryGetValue(string name, out MapId map)
    {
        bool found = _values.TryGetValue(name, out int value);
        map = found ? MapId.FromValue(value) : default;
        return found;
    }

    /// <summary>The name of a map, or null for a group and number no name has.</summary>
    public string? NameOf(MapId map) => map.Value <= int.MaxValue ? _values.NameOf((int)map.Value) : null;

    /// <summary>The name of a map, or null for a group and number no name has.</summary>
    public string? NameOf(int group, int num) => NameOf(new MapId(group, num));

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, MapId>> GetEnumerator() => _values.Select(e => KeyValuePair.Create(e.Key, MapId.FromValue(e.Value))).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
