using System.Collections;
using ADMG101.GameState;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Data;

/// <summary>
/// One of the build's read-only data tables (<c>gSpeciesInfo</c>, <c>gMovesInfo</c>...), indexed by id. The address is the
/// loaded build's, the length and entry size are its layout's, and an id outside the table throws instead of reading whatever
/// follows it. Entries read the cartridge in place when you read a member, which costs the game no cycles.
/// </summary>
/// <typeparam name="T">What one entry is.</typeparam>
/// <example>
/// <code>
/// var pikachu = game.Species["SPECIES_PIKACHU"];
/// mod.Log.Info($"{pikachu.Name}: {pikachu.BaseHP} HP, {game.Types[pikachu.Type1].Name}");
/// </code>
/// </example>
public sealed class DataTable<T> : IReadOnlyList<T>
    where T : struct
{
    private readonly Func<int, uint, T> _create;
    private readonly IdTable? _names;
    private Func<uint>? _address;
    private readonly uint _originalAddress;

    internal DataTable(string symbol, uint address, int count, int stride, IdTable? names, Func<int, uint, T> create)
    {
        Symbol = symbol;
        _originalAddress = address;
        Count = count;
        Stride = stride;
        _names = names;
        _create = create;
    }

    /// <summary>The table's symbol, like <c>gSpeciesInfo</c>.</summary>
    public string Symbol { get; }

    /// <summary>Where the table starts in the running build.</summary>
    public uint Address => _address?.Invoke() ?? _originalAddress;

    /// <summary>How many entries the table has: its declared length in this build. Ids run from 0 to <c>Count - 1</c>.</summary>
    public int Count { get; }

    /// <summary>The size of one entry in bytes.</summary>
    public int Stride { get; }

    /// <summary>
    /// A view including the rows installed mods added. Request it after content composition; the ordinary view retains
    /// its declared build count. Added IDs are numeric or resolved content keys, not new base-game constant names.
    /// </summary>
    /// <exception cref="InvalidOperationException">Content has not composed.</exception>
    /// <exception cref="NotSupportedException">This table is not a single-row registry table.</exception>
    public DataTable<T> WithComposedContent()
    {
        if (SdkHost.Registry is not { Report: { } report } registry)
        {
            throw new InvalidOperationException("Content must be composed before requesting a composed table view.");
        }

        var kind = registry.Kinds.Values.SingleOrDefault(k => k.Table == Symbol && !k.AddedRowsOnly && k.Copies == 1)
            ?? throw new NotSupportedException($"{Symbol} is not a single-row content registry table.");
        return new DataTable<T>(Symbol, Address, checked((int)report.Counts[kind.Name]), Stride, _names, _create)
        {
            _address = () => Guest.Machine.Relocations.AddressOf(Symbol),
        };
    }

    /// <summary>The entry for <paramref name="id"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no entry <paramref name="id"/>.</exception>
    public T this[int id] => _create(id, AddressOf(id));

    /// <summary>The entry for one of the build's names, like <c>game.Species["SPECIES_PIKACHU"]</c>.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The name's value is outside the table (a count such as <c>MOVES_COUNT</c>).</exception>
    /// <exception cref="NotSupportedException">The layout has no names for this table's ids.</exception>
    public T this[string name]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(name);
            var names = _names ?? throw new NotSupportedException($"The layout has no names for the ids of {Symbol}; use the numeric id.");
            return this[names[name]];
        }
    }

    /// <summary>Whether the table has an entry <paramref name="id"/>.</summary>
    public bool Contains(int id) => (uint)id < (uint)Count;

    /// <summary>Where the entry for <paramref name="id"/> is.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no entry <paramref name="id"/>.</exception>
    public uint AddressOf(int id)
    {
        if (!Contains(id))
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, $"{Symbol} has {Count} entries, 0 to {Count - 1}.");
        }

        return checked(Address + checked((uint)id * (uint)Stride));
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        for (int id = 0; id < Count; id++)
        {
            yield return this[id];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>A table of one-dimensional layout table <paramref name="symbol"/>, at its address in the loaded game.</summary>
    internal static DataTable<T> Create(DataContext data, string symbol, IdTable? names, Func<int, uint, T> create)
    {
        var table = data.Layout.Table(symbol);
        if (table.Element is not { } element || table.Dimensions.Count != 1)
        {
            throw new InvalidDataException($"{symbol} is not a one-dimensional table in the {data.Layout.Identity.GameId} layout.");
        }

        return new DataTable<T>(symbol, data.Game.Symbols.Address(symbol), table.Dimensions[0], data.Layout.Struct(element).Size, names, create)
        {
            _address = () => data.Game.Symbols.Address(symbol),
        };
    }
}

/// <summary>What the table entries of one game read through: its layout, names, text encoding and symbols.</summary>
// aislop-ignore-next-line complexity/function-too-long -- a class with a primary constructor; aislop measures its whole body as one function
internal sealed class DataContext(ExpansionGame game)
{
    // Names and short strings the game points at end in 0xFF well before this; a pointer at something else stops here
    private const int MaxPointedTextBytes = 256;

    public ExpansionGame Game { get; } = game;

    public SdkLayout Layout => Game.Layout;

    public GameIds Ids => Game.Ids;

    /// <summary>The build's character encoding, from the state layout the SDK carries for it.</summary>
    public GameText Text => Layout.StateLayout?.Text
        ?? throw new NotSupportedException($"The SDK carries no state layout, and so no text encoding, for {Layout.Identity.GameId}.");

    public int Constant(string name) => checked((int)Layout.Constant(name));

    public FieldAccess Field(string structName, string fieldName) => Layout.Access(structName, fieldName);

    /// <summary>The text in a character-array member, up to its first 0xFF.</summary>
    public string InlineText(FieldAccess field, uint structAddress)
    {
        uint address = field.AddressIn(structAddress);
        // AddressIn has refused a member the layout does not have
        int length = (field.Field ?? throw new NotSupportedException("The layout does not have this character-array member.")).Size;
        return Guest.Memory.TryGetSpan(address, length, out var bytes)
            ? Text.Decode(bytes)
            : throw new ArgumentOutOfRangeException(nameof(structAddress), $"0x{address:X8}+{length} is not in RAM or ROM.");
    }

    /// <summary>The text a pointer member points at, up to its first 0xFF, or null for a null pointer.</summary>
    public string? PointedText(uint pointer)
    {
        if (pointer == 0)
        {
            return null;
        }

        Span<byte> bytes = stackalloc byte[MaxPointedTextBytes];
        int length = 0;
        while (length < bytes.Length)
        {
            byte b = Guest.Memory.Peek<byte>(pointer + (uint)length);
            if (b == GameText.End)
            {
                break;
            }

            bytes[length++] = b;
        }

        return Text.Decode(bytes[..length]);
    }

    /// <summary>
    /// The element addresses of a list that ends at a marker (<c>Layout.Lists[listName].Until</c>), the marker excluded. A list
    /// with no marker within <paramref name="limit"/> elements is not what the layout says it is, and throws.
    /// </summary>
    public IReadOnlyList<uint> TerminatedList(string listName, uint pointer, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        var list = Layout.Lists[listName];
        var until = list.Until ?? throw new InvalidDataException($"{listName} has no end marker in the layout.");
        int stride = TableLayout.IsScalar(list.Element) ? ScalarSize(list.Element) : Layout.Struct(list.Element).Size;
        FieldAccess? marker = until.Field is { } field ? Field(list.Element, field) : null;
        ulong expected = unchecked((ulong)until.Value);
        if (marker is null)
        {
            bool signed = list.Element[0] == 's';
            long min = signed ? -(1L << (stride * 8 - 1)) : 0;
            long max = signed ? (1L << (stride * 8 - 1)) - 1 : (1L << (stride * 8)) - 1;
            if (until.Value < min || until.Value > max)
            {
                throw new InvalidDataException($"{listName}'s end marker does not fit its {list.Element} elements.");
            }

            expected &= (1UL << (stride * 8)) - 1;
        }

        var elements = new List<uint>();
        for (int i = 0; i <= limit; i++)
        {
            uint element = checked(pointer + checked((uint)i * (uint)stride));
            ulong value = marker is null ? FieldAccess.Load(element, stride) : marker.ReadUInt64(element);
            if (value == expected)
            {
                return elements;
            }

            elements.Add(element);
        }

        throw new InvalidDataException($"The {listName} list at 0x{pointer:X8} has no end marker ({until.Value}) within {limit} entries.");
    }

    private static int ScalarSize(string element) => element switch
    {
        "u8" or "s8" => 1,
        "u16" or "s16" => 2,
        _ => 4,
    };
}
