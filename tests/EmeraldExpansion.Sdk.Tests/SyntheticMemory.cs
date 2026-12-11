using System.Buffers.Binary;
using ADMG101.GameState;
using AGBModern;
using LibRecomp;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// A game surface whose data symbols sit where a test puts them, over synthetic cartridge and RAM contents, with the shared fake
/// game's functions. The SDK resolves every symbol through it, as it does through the loaded game assembly.
/// </summary>
internal sealed class PlacedSurface(IReadOnlyDictionary<string, uint> data) : IGameSurface
{
    private static IGameSurface Functions => FakeGame.Game.Binding;

    public string Description => "symbols placed by the test";

    public SymbolLookup FindData(string name, out uint address) => data.TryGetValue(name, out address) ? SymbolLookup.Found : SymbolLookup.Missing;

    public SymbolLookup FindFunction(string name) => Functions.FindFunction(name);

    public bool TryGetFunctionAddress(string name, out uint address) => Functions.TryGetFunctionAddress(name, out address);

    public string? FunctionAt(uint address) => Functions.FunctionAt(address);

    public RecompFunc Function(string name) => Functions.Function(name);

    public ref RecompFunc PatchSlot(string name) => ref Functions.PatchSlot(name);

    /// <summary>A game over these symbols, for one test: never attached, so it shares nothing with other tests' games.</summary>
    public static ExpansionGame Game(IReadOnlyDictionary<string, uint> data) => SdkTestHost.Game(TestMods.C, FakeGame.Layout, new PlacedSurface(data), isValidatedBuild: false);
}

/// <summary>Writes synthetic game memory, little-endian as the GBA stores it: the cartridge (Memory.ROM) and EWRAM/IWRAM.</summary>
internal static class Guest
{
    public static Span<byte> At(uint address, int length) => (address >> 24) switch
    {
        0x2 => Memory.EWRAM.AsSpan((int)(address & 0x3FFFF), length),
        0x3 => Memory.IWRAM.AsSpan((int)(address & 0x7FFF), length),
        >= 0x8 and <= 0xD => Memory.ROM.AsSpan((int)(address & 0x1FFFFFF), length),
        _ => throw new ArgumentOutOfRangeException(nameof(address), $"0x{address:X8} is not synthetic memory."),
    };

    public static void U8(uint address, byte value) => At(address, 1)[0] = value;

    public static void U16(uint address, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(At(address, 2), value);

    public static void S16(uint address, short value) => BinaryPrimitives.WriteInt16LittleEndian(At(address, 2), value);

    public static void U32(uint address, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(At(address, 4), value);

    public static void U64(uint address, ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(At(address, 8), value);

    public static void Bytes(uint address, ReadOnlySpan<byte> bytes) => bytes.CopyTo(At(address, bytes.Length));

    /// <summary>Text in the game's character encoding, ended (and padded) with 0xFF.</summary>
    public static void Text(uint address, string text, int length) => Bytes(address, Encoding.Encode(text, length, length));

    public static void Clear(uint address, int length) => At(address, length).Clear();

    public static GameText Encoding => FakeGame.Layout.StateLayout!.Text;
}

/// <summary>
/// Stored party records built the way build 46 stores one (include/pokemon.h, src/pokemon.c): its four substructs are a plain
/// <c>struct PokemonSubstructs</c> (unencrypted, in a fixed order, each at its measured offset), and the checksum is the 16-bit sum
/// of the halfwords of <c>secure</c> (CalculateBoxMonChecksum). Fields are written at the state layout's positions. The SDK decodes
/// them with ADMG101.GameState, so this is an independent check of that path.
/// </summary>
internal sealed class SyntheticPokemon
{
    private readonly StateLayout _layout;
    private readonly byte[] _bytes;

    private SyntheticPokemon(StateLayout layout, uint personality, uint otId)
    {
        _layout = layout;
        _bytes = new byte[layout["pokemon"]];
        BinaryPrimitives.WriteUInt32LittleEndian(_bytes.AsSpan(layout["box_personality"]), personality);
        BinaryPrimitives.WriteUInt32LittleEndian(_bytes.AsSpan(layout["box_otId"]), otId);
        Box("bfb_hasSpecies", 1);
    }

    public static byte[] Party(StateLayout layout, uint personality, uint otId, Action<SyntheticPokemon> fill)
    {
        var mon = new SyntheticPokemon(layout, personality, otId);
        fill(mon);
        return mon.Encode();
    }

    public void Box(string bitField, uint value) => Set(0, _layout.Bits(bitField), value);

    public void Sub(int substruct, string bitField, uint value) => Set(_layout[$"box_type{substruct}"], _layout.Bits(bitField), value);

    public void PartyU8(string name, byte value) => _bytes[_layout[name]] = value;

    public void PartyU16(string name, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(_bytes.AsSpan(_layout[name]), value);

    public void PartyU32(string name, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(_bytes.AsSpan(_layout[name]), value);

    public void Nickname(string name)
    {
        byte[] encoded = _layout.Text.Encode(name, 12, 12);
        encoded.AsSpan(0, 10).CopyTo(_bytes.AsSpan(_layout["box_nickname"]));
        Sub(0, "bf0_nickname11", encoded[10]);
        Sub(0, "bf0_nickname12", encoded[11]);
    }

    public void OtName(string name) => _layout.Text.Encode(name, _layout["playerNameLength"], _layout["playerNameLength"]).CopyTo(_bytes.AsSpan(_layout["box_otName"]));

    private void Set(int baseOffset, BitField field, uint value)
    {
        var span = _bytes.AsSpan(baseOffset + field.Offset, field.Width);
        if (field.Width == 2)
        {
            ushort word = BinaryPrimitives.ReadUInt16LittleEndian(span);
            BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)((word & ~field.Mask) | ((value << field.Shift) & field.Mask)));
        }
        else
        {
            uint word = BinaryPrimitives.ReadUInt32LittleEndian(span);
            BinaryPrimitives.WriteUInt32LittleEndian(span, (word & ~field.Mask) | ((value << field.Shift) & field.Mask));
        }
    }

    private byte[] Encode()
    {
        var secure = _bytes.AsSpan(_layout["box_secure"], _layout["box_secureSize"]);
        uint sum = 0;
        for (int i = 0; i < secure.Length; i += 2)
        {
            sum += BinaryPrimitives.ReadUInt16LittleEndian(secure[i..]);
        }

        BinaryPrimitives.WriteUInt16LittleEndian(_bytes.AsSpan(_layout["box_checksum"]), (ushort)sum);
        return _bytes;
    }
}

