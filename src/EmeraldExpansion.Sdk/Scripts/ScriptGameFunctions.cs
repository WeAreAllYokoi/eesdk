
namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>
/// The game's own functions as the running build places them, for scripts that call them: the address <c>callnative</c> carries
/// (Thumb bit set, as <c>.4byte func</c> assembles), and the number <c>special</c> carries, found in the build's own specials
/// table (<c>gSpecials</c> to <c>gSpecialsEnd</c>, data/specials.inc) by the function it holds.
/// </summary>
public sealed class ScriptGameFunctions
{
    /// <summary><c>ROM_SIZE</c> (constants/gba_constants.inc): what <c>requests_effects=1</c> adds to a function's address.</summary>
    public const uint RomSize = 0x02000000;

    private readonly Func<string, uint?> _address;
    private readonly Func<uint, uint> _read32;
    private readonly Lock _sync = new();
    private Dictionary<uint, ushort>? _specials;

    /// <summary>Functions found by <paramref name="address"/> (no Thumb bit, null when the build has none), the specials table read with <paramref name="read32"/>.</summary>
    public ScriptGameFunctions(Func<string, uint?> address, Func<uint, uint> read32)
    {
        _address = address ?? throw new ArgumentNullException(nameof(address));
        _read32 = read32 ?? throw new ArgumentNullException(nameof(read32));
    }

    /// <summary>The functions of the running game, its specials table read from guest memory.</summary>
    public static ScriptGameFunctions For(IGameSymbols symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        return new(name => symbols.TryGetAddress(name, out uint address) ? address : null, address => Guest.Memory.Read32(address));
    }

    /// <summary>The address <c>callnative</c> carries for <paramref name="function"/>: its code with the Thumb bit.</summary>
    /// <exception cref="KeyNotFoundException">The running build has no such function.</exception>
    public uint Native(string function) => (Address(function) & ~1u) | 1u;

    /// <summary>
    /// The address of one of the game's own scripts (an event script label such as <c>EventSnippet_RevealTrainer</c>): what
    /// <c>call</c> and <c>goto</c> carry. Script data has no Thumb bit.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The running build has no such label.</exception>
    public uint Script(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return _address(label) ?? throw new KeyNotFoundException($"The running game has no script {label}.");
    }

    /// <summary>The number of <paramref name="function"/> in the build's specials table, what <c>special</c> carries.</summary>
    /// <exception cref="KeyNotFoundException">The running build has no such function, or its specials table does not hold it.</exception>
    public ushort Special(string function)
    {
        uint address = Address(function) & ~1u;
        return Specials().TryGetValue(address, out ushort index) ? index
            : throw new KeyNotFoundException($"{function} is not in the build's specials table (data/specials.inc), so a script cannot call it with special.");
    }

    private uint Address(string function)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(function);
        return _address(function) ?? throw new KeyNotFoundException($"The running game has no function {function}.");
    }

    // Each table word is a function's address with the Thumb bit, plus ROM_SIZE where it requests effects. A function listed
    // twice takes its last number, as each def_special sets SPECIAL_<name> again
    private Dictionary<uint, ushort> Specials()
    {
        lock (_sync)
        {
            if (_specials is not null) return _specials;
            uint start = Address("gSpecials"), end = Address("gSpecialsEnd");
            if (end < start || (end - start) % 4 != 0 || (end - start) / 4 > ushort.MaxValue + 1u)
                throw new InvalidDataException($"The build's specials table (0x{start:X8} to 0x{end:X8}) is not a list of function words.");
            var specials = new Dictionary<uint, ushort>();
            for (uint i = 0; i < (end - start) / 4; i++)
            {
                uint entry = _read32(start + i * 4) & ~1u;
                if (entry >= 0x08000000 + RomSize && entry < 0x08000000 + 2 * RomSize) entry -= RomSize;
                specials[entry] = (ushort)i;
            }

            return _specials = specials;
        }
    }
}
