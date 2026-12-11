using ADMG101.GameState;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// A block of the running game's memory for <see cref="GameStateView"/>, which the host's scenario bridge reads the same way
/// (GameStateBridge's GbaStateMemory). Reads use <see cref="IGuestMemory.TryGetSpan"/>, so they cost the game no cycles. It is
/// read-only: the SDK changes game state only through the game's own functions.
/// </summary>
/// <param name="baseAddress">Where offset 0 is. The party region uses 0, so its offsets are addresses.</param>
internal sealed class LiveMemory(uint baseAddress) : IStateMemory
{
    public uint BaseAddress { get; } = baseAddress;

    public void Read(int offset, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        uint address = checked(BaseAddress + (uint)offset);
        if (!Guest.Memory.TryGetSpan(address, destination.Length, out var bytes))
        {
            throw new ArgumentOutOfRangeException(nameof(offset), $"0x{address:X8}+{destination.Length} is not in RAM or ROM.");
        }

        bytes.CopyTo(destination);
    }

    public void Write(int offset, ReadOnlySpan<byte> source) =>
        throw new NotSupportedException(
            "The SDK's view of the running game is read-only. Change game state through the game's own functions, with Functions.Call from a hook or RunAtFieldBoundary work.");
}

/// <summary>
/// Where the game keeps its save blocks right now. The game moves them (<c>MoveSaveBlocks_ResetHeap</c>: when a battle starts and
/// on map loads), so every property reads the pointer again; keep no address for later. Each is 0 until the game sets its save
/// blocks up.
/// </summary>
public sealed class SaveBlocks
{
    private readonly uint _saveBlock1Ptr;
    private readonly uint _saveBlock2Ptr;
    private readonly uint _storagePtr;
    private readonly uint _saveBlock3Ptr;

    internal SaveBlocks(IGameSymbols symbols)
    {
        _saveBlock1Ptr = symbols.Address("gSaveBlock1Ptr");
        _saveBlock2Ptr = symbols.Address("gSaveBlock2Ptr");
        _storagePtr = symbols.Address("gPokemonStoragePtr");
        _saveBlock3Ptr = symbols.Address("gSaveBlock3Ptr");
    }

    /// <summary><c>gSaveBlock1Ptr</c>: the map, position, party copy, bag, flags and vars.</summary>
    public uint SaveBlock1 => Guest.Memory.Peek<uint>(_saveBlock1Ptr);

    /// <summary><c>gSaveBlock2Ptr</c>: the player's name, gender, trainer id, play time, options and the save's encryption key.</summary>
    public uint SaveBlock2 => Guest.Memory.Peek<uint>(_saveBlock2Ptr);

    /// <summary><c>gPokemonStoragePtr</c>: the PC boxes.</summary>
    public uint PokemonStorage => Guest.Memory.Peek<uint>(_storagePtr);

    /// <summary><c>gSaveBlock3Ptr</c>: the Expansion's extra save block.</summary>
    public uint SaveBlock3 => Guest.Memory.Peek<uint>(_saveBlock3Ptr);

    /// <summary>Whether the game has set up SaveBlock1, SaveBlock2 and the PC storage.</summary>
    public bool AreSetUp => SaveBlock1 != 0 && SaveBlock2 != 0 && PokemonStorage != 0;

    /// <summary>SaveBlock1's address, or an explanation when the game has not set it up.</summary>
    internal uint RequireSaveBlock1(string what) => SaveBlock1 is not 0 and var address ? address
        : throw new InvalidOperationException($"{what} cannot be read: the game has not set up its save blocks yet (gSaveBlock1Ptr is NULL).");
}
