using ADMG101.GameState;

namespace EmeraldExpansion.Sdk;

/// <summary>A storage operation's outcome (<c>enum ADMG_StorageResult</c>). Nothing changes unless it is <see cref="Done"/>.</summary>
public enum StorageResult
{
    /// <summary>The operation happened.</summary>
    Done,
    /// <summary>No such party slot, box or position.</summary>
    Invalid,
    /// <summary>No Pokémon there.</summary>
    Empty,
    /// <summary>The destination holds a Pokémon.</summary>
    Occupied,
    /// <summary>A deposit to the box's first free position found the box full.</summary>
    BoxFull,
    /// <summary>A withdrawal found the party already full.</summary>
    PartyFull,
    /// <summary>The party's last Pokémon able to battle.</summary>
    LastAlive,
    /// <summary>The party Pokémon to deposit holds mail, which stays with its holder in the party.</summary>
    HoldsMail,
    /// <summary>The Pokémon to deposit or withdraw is a Bad Egg: its record fails the game's sanity check (deposit and withdraw each use their own version of it).</summary>
    BadEgg,
    /// <summary>Fewer than three usable Pokémon in the party and boxes (release).</summary>
    LastUsable,
    /// <summary>The last Pokémon that knows a move this map requires: Surf, Dive, or Strength and Rock Smash in the League (release).</summary>
    KnowsRequiredMove,
    /// <summary>The storage screen is open, so nothing changes.</summary>
    ScreenOpen,
    /// <summary>The field is not idle (the SDK's own refusal; nothing was called).</summary>
    NotIdle,
}

/// <summary>
/// The PC boxes for mods, with the storage screen's own rules (native <c>ADMG_Storage*</c>): deposit and withdraw heal while
/// <c>OW_PC_HEAL</c> is GEN_7 or older and apply the deposit and withdraw forms, the last Pokémon able to battle and mail
/// holders stay in the party, a release returns the held item under <c>OW_PC_RELEASE_ITEM</c>, and the last Pokémon that
/// knows a required field move is not released. Records are written back in the form the game stores them (on build 41's native
/// save, unencrypted) with a fresh checksum. Changes run
/// only at an idle field (never while the storage screen holds its own copies).
/// </summary>
public sealed class GameStorage
{
    private readonly ExpansionGame _game;

    /// <summary>
    /// The native functions, symbols and constants storage operations use. They are checked the first time
    /// <see cref="ExpansionGame.Storage"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_StorageDeposit", "ADMG_StorageWithdraw", "ADMG_StorageMove", "ADMG_StorageRelease", "ADMG_StorageApplyHeldItemForm", "GetBoxedMonPtr"],
        symbols: ["gPokemonStoragePtr"],
        constants: ["TOTAL_BOXES_COUNT", "IN_BOX_COUNT", "ADMG_STORAGE_ANY_POSITION"]);

    internal GameStorage(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "Pokémon storage");
        game.RequireCapability(Capabilities.FieldBoundary);
    }

    /// <summary>Boxes (<c>TOTAL_BOXES_COUNT</c>) and positions in each (<c>IN_BOX_COUNT</c>).</summary>
    public int Boxes => (int)Named("TOTAL_BOXES_COUNT");
    /// <summary>The number of positions in each box (<c>IN_BOX_COUNT</c>).</summary>
    public int PositionsPerBox => (int)Named("IN_BOX_COUNT");

    /// <summary>The stored Pokémon, decoded now, or null for an empty position.</summary>
    public PokemonRecord? Read(int box, int position)
    {
        uint address = AddressOf(box, position);
        int size = _game.Layout.Struct("BoxPokemon").Size;
        var layout = _game.Layout.StateLayout ?? throw new NotSupportedException("The SDK carries no Pokémon codec for this build.");
        if (!Guest.Memory.TryGetSpan(address, size, out var bytes)) throw new InvalidOperationException("The PC storage is not set up.");
        var record = PokemonRecord.Decode(layout, bytes, Content.ExpansionContent.AddedIds());
        return record.HasSpecies || record.IsBadEgg ? record : null;
    }

    /// <summary>
    /// Changes a stored Pokémon with the <see cref="PokemonRecord"/> setters and writes it back encoded; a changed held item
    /// then gives the held-item form the storage screen gives (<c>SetMonFormPSS_ItemHold</c>). Bad Eggs are not edited.
    /// </summary>
    public StorageResult Edit(GuestContext context, int box, int position, Action<PokemonRecord> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (!_game.IsFieldIdle(context)) return StorageResult.NotIdle;
        if ((uint)box >= (uint)Boxes || (uint)position >= (uint)PositionsPerBox) return StorageResult.Invalid;
        var record = Read(box, position);
        if (record is null) return StorageResult.Empty;
        if (!record.ChecksumValid || record.IsBadEgg) return StorageResult.BadEgg;
        int item = record.HeldItem;
        edit(record);
        byte[] encoded = record.Encode();
        uint address = AddressOf(box, position);
        for (int i = 0; i < encoded.Length; i++) Guest.Memory.Write8(address + (uint)i, encoded[i]);
        return record.HeldItem == item ? StorageResult.Done : Result(Call(context, "ADMG_StorageApplyHeldItemForm", (uint)box, (uint)position));
    }

    /// <summary>Deposits a party Pokémon into a box: the box's first free position, or the one given.</summary>
    public StorageResult Deposit(GuestContext context, int partySlot, int box, int? position = null) =>
        Run(context, "ADMG_StorageDeposit", (uint)partySlot, (uint)box, position is { } at ? (uint)at : Named("ADMG_STORAGE_ANY_POSITION"));

    /// <summary>Withdraws a stored Pokémon into the party's first free slot.</summary>
    public StorageResult Withdraw(GuestContext context, int box, int position) => Run(context, "ADMG_StorageWithdraw", (uint)box, (uint)position);

    /// <summary>Moves a stored Pokémon to another position, swapping with the Pokémon there.</summary>
    public StorageResult Move(GuestContext context, int fromBox, int fromPosition, int toBox, int toPosition) =>
        Run(context, "ADMG_StorageMove", (uint)fromBox, (uint)fromPosition, (uint)toBox, (uint)toPosition);

    /// <summary>Releases a stored Pokémon.</summary>
    public StorageResult Release(GuestContext context, int box, int position) => Run(context, "ADMG_StorageRelease", (uint)box, (uint)position);

    private StorageResult Run(GuestContext context, string function, params uint[] args) =>
        _game.IsFieldIdle(context) ? Result(Call(context, function, args)) : StorageResult.NotIdle;

    private uint AddressOf(int box, int position)
    {
        if ((uint)box >= (uint)Boxes || (uint)position >= (uint)PositionsPerBox) throw new ArgumentOutOfRangeException(nameof(position), $"The PC has {Boxes} boxes of {PositionsPerBox}.");
        uint storage = _game.SaveBlocks.PokemonStorage;
        var layout = _game.Layout.Struct("PokemonStorage");
        int size = _game.Layout.Struct("BoxPokemon").Size;
        return storage + (uint)layout["boxes"].Offset + (uint)((box * PositionsPerBox + position) * size);
    }

    private StorageResult Result(uint value)
    {
        foreach (var result in Enum.GetValues<StorageResult>())
        {
            if (result != StorageResult.NotIdle && Named("ADMG_STORAGE_" + GamePartyActions.Snake(result.ToString())) == value) return result;
        }
        throw new InvalidDataException($"The game returned an unknown storage result {value}.");
    }

    private uint Call(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value) : throw new InvalidDataException($"The descriptor measures no {name}.");
}

public sealed partial class ExpansionGame
{
    private GameStorage? _storage;
    /// <summary>The PC boxes: read, edit, deposit, withdraw, move and release with the storage screen's rules.</summary>
    public GameStorage Storage => CreateOnce(ref _storage, () => new GameStorage(this));
}
