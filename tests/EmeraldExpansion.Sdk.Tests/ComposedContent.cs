using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// A registry-capable game for one test: build 46's descriptor with every content kind's base table
/// laid out zeroed in a synthetic cartridge, the counts table holding each kind's base count, and the registry installed as the
/// host installs it. A test writes the base rows it needs (<see cref="Base"/>), declares content through
/// <see cref="ExpansionGame.Content"/> as a mod does, composes (<see cref="Compose"/>, what the platform does as the game starts)
/// and reads the result back through the SDK's tables and views.
/// </summary>
internal sealed class ComposedContent : IDisposable
{
    public const string GameId = Target.GameId;

    // A cartridge region no other test uses
    private const uint Rom = 0x09400000;
    private const int RomBytes = 0x400000;

    private readonly Dictionary<string, uint> _symbols = new()
    {
        ["gMain"] = 0x03004000, ["gAbilitiesInfo"] = Rom + RomBytes - 0x1000, ["gWildMonHeaders"] = Rom + RomBytes - 0x800,
    };

    private readonly Dictionary<string, (uint Address, int Stride, uint Rows)> _tables = [];

    /// <param name="store">The native save the registry keeps its ID map in, as the host passes it; none by default.</param>
    public ComposedContent(ADMG101.Modding.Persistence.NativeSaveStore? store = null)
    {
        Relocations.Reset();
        NativeMemory.Reset();
        ContentRegistry.Reset();
        Guest.Clear(Rom, RomBytes);
        Descriptor = Load();
        // The SDK selects the build's descriptor through its host, as the plugin's Register does; this binds one first
        SdkTestHost.Bind(TestMods.C, FakeGame.Game.Binding, Descriptor, Descriptor.Identity.RomSha1);
        ExpansionSdk.RegisterTarget(Descriptor.Identity.RomSha1);

        uint next = Rom;
        uint Place(int bytes)
        {
            uint at = next;
            next = (uint)((next + bytes + 15) & ~15);
            return at;
        }

        var counts = Descriptor.Struct("ADMG_RegistryCounts");
        uint countsAddress = Place(counts.Size);
        _symbols["gADMG_RegistryCounts"] = countsAddress;
        var relocatable = new List<(string, uint, uint)>();
        foreach (var kind in ExpansionContent.Kinds(Descriptor))
        {
            Guest.U32(countsAddress + (uint)counts[kind.CountField].Offset, kind.AddedRowsOnly ? 0 : kind.FirstAdded);
            if (kind.Table is null)
            {
                continue;
            }

            int stride = Descriptor.Struct(kind.RowStruct!).Size;
            uint rows = kind.AddedRowsOnly ? 1 : kind.FirstAdded;
            Add(kind.Table, stride, rows * (uint)kind.Copies);
            if (kind.BaseTable is { } baseTable)
            {
                Add(baseTable, stride, kind.BaseTableRows * (uint)kind.Copies);
            }

            if (kind.Matrix is { } matrix)
            {
                _symbols[matrix] = Place((int)(kind.FirstAdded * kind.FirstAdded * 4));
                relocatable.Add((matrix, _symbols[matrix], kind.FirstAdded * kind.FirstAdded * 4));
            }
        }

        void Add(string symbol, int stride, uint rows)
        {
            uint address = Place(checked((int)rows * stride));
            _tables[symbol] = (address, stride, rows);
            _symbols[symbol] = address;
            relocatable.Add((symbol, address, rows * (uint)stride));
        }

        Relocations.Register([.. relocatable], [], (_, _) => { });
        var surface = new PlacedSurface(_symbols);
        var text = SdkLayout.From(Descriptor).StateLayout!.Text;
        Registry = new ContentRegistry(Descriptor, new GameSymbols(surface, Descriptor), ExpansionContent.Kinds(Descriptor),
            value => text.Encode(value, value.Length + 1, value.Length), Log.Add);
        Registry.Install(store);
        Game = SdkTestHost.Game(TestMods.C, SdkLayout.From(Descriptor), surface, isValidatedBuild: false);
    }

    public GameApiDescriptor Descriptor { get; }

    public ContentRegistry Registry { get; }

    /// <summary>The game a mod sees: <see cref="ExpansionGame.Content"/> declares into <see cref="Registry"/>.</summary>
    public ExpansionGame Game { get; }

    /// <summary>What composition reported.</summary>
    public List<string> Log { get; } = [];

    public void Dispose()
    {
        Relocations.Reset();
        NativeMemory.Reset();
        ContentRegistry.Reset();
        ExpansionSdk.ResetForTests();
        Guest.Clear(Rom, RomBytes);
    }

    private static GameApiDescriptor Load() => ApiDescriptors.Load(GameId);

    /// <summary>Writes members of a base row in the cartridge, before composition: <paramref name="copy"/> is the difficulty of a trainer.</summary>
    public void Base(string symbol, uint id, Action<RowWriter> write, int copy = 0)
    {
        var (address, stride, rows) = _tables[symbol];
        uint copies = symbol == "gTrainers" ? (uint)Descriptor.Constant("DIFFICULTY_COUNT") : 1;
        uint row = (uint)copy * (rows / copies) + id;
        var bytes = Guest.At(address + row * (uint)stride, stride).ToArray();
        string structName = Descriptor.Tables.TryGetValue(symbol, out var table) && table.Element is { } element ? element : RowStruct(symbol);
        write(new RowWriter(Descriptor.Struct(structName), bytes, new CartridgeContext(Descriptor)));
        Guest.Bytes(address + row * (uint)stride, bytes);
    }

    private string RowStruct(string symbol) => ExpansionContent.Kinds(Descriptor).First(k => k.Table == symbol || k.BaseTable == symbol).RowStruct!;

    /// <summary>Composes every mod's content, as the platform does just before the game starts, and follows the moved tables.</summary>
    public void Compose()
    {
        Relocations.Freeze();
        foreach (string symbol in _tables.Keys)
        {
            _symbols[symbol] = Relocations.AddressOf(symbol);
        }
    }

    /// <summary>Where row <paramref name="id"/> (copy <paramref name="copy"/>) of a table is now.</summary>
    public uint RowAddress(string symbol, uint id, int copy = 0)
    {
        var (_, stride, rows) = _tables[symbol];
        var kind = ExpansionContent.Kinds(Descriptor).FirstOrDefault(k => k.Table == symbol);
        uint perCopy = kind is { AddedRowsOnly: true } ? Math.Max(1, Registry.Report!.Counts[kind.Name]) : rows / (uint)(kind?.Copies ?? (symbol == "gTrainers" ? (int)Descriptor.Constant("DIFFICULTY_COUNT") : 1));
        uint index = kind is { AddedRowsOnly: true } ? id - kind.FirstAdded : id;
        return Relocations.AddressOf(symbol) + ((uint)copy * perCopy + index) * (uint)stride;
    }

    /// <summary>The ID composition gave added content.</summary>
    public uint Added(string kind, ContentKey key) => Registry.Report!.Added[kind][key];

    /// <summary>A member of the struct at <paramref name="address"/>, read with the descriptor's layout (bit-fields included).</summary>
    public long Read(string structName, uint address, string field, int index = 0)
    {
        var f = Descriptor.Struct(structName)[field];
        int size = f.Element is { } element && f.Kind == FieldKind.Array ? element.Size : f.Size;
        int offset = f.Offset + index * (f.Kind == FieldKind.Array ? size : 0);
        Span<byte> load = stackalloc byte[8];
        load.Clear();
        for (int i = 0; i < size; i++)
        {
            load[i] = Memory.Read8(address + (uint)(offset + i));
        }

        ulong raw = BinaryPrimitives.ReadUInt64LittleEndian(load);
        return f.IsBitField ? (long)((raw >> f.BitShift) & ((1UL << f.BitCount) - 1)) : (long)raw;
    }

    /// <summary>The 32-bit elements of a primitive list at <paramref name="pointer"/>, up to its end marker.</summary>
    public static List<uint> List32(uint pointer)
    {
        var items = new List<uint>();
        for (uint at = pointer; Memory.Read32(at) != uint.MaxValue; at += 4)
        {
            items.Add(Memory.Read32(at));
        }

        return items;
    }

    /// <summary>Base rows are written before the registry exists: names resolve from the descriptor, data lands in the cartridge.</summary>
    private sealed class CartridgeContext(GameApiDescriptor descriptor) : IRowContext
    {
        private static uint s_next = Rom + RomBytes - 0x10000;

        public GameApiDescriptor Descriptor => descriptor;

        public string ModId => "base-game";

        public uint Resolve(string kind, ContentRef reference) =>
            reference.Id ?? (descriptor.TryGetNamedValue(reference.BaseName!, out long value) ? (uint)value : throw new KeyNotFoundException(reference.BaseName));

        public byte[] ReadRow(string kind, ContentRef row) => throw new NotSupportedException();

        public byte[] EncodeText(string text) => SdkLayout.From(descriptor).StateLayout!.Text.Encode(text, text.Length + 1, text.Length);

        public uint Place(ReadOnlySpan<byte> data, int alignment)
        {
            if (s_next + data.Length > Rom + RomBytes - 0x1000)
            {
                s_next = Rom + RomBytes - 0x10000;
            }

            uint address = s_next;
            Guest.Bytes(address, data);
            s_next = (uint)((s_next + data.Length + 3) & ~3);
            return address;
        }
    }
}
