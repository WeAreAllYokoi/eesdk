
namespace EmeraldExpansion.Sdk;

/// <summary>The observed lifetime of one field party menu request.</summary>
public enum PartyMenuRequestState
{
    /// <summary>Waiting for an idle overworld boundary.</summary>
    Queued,
    /// <summary>The menu opened (or its item use started); it has not ended.</summary>
    Active,
    /// <summary>The menu ended: through this request's callback, or to the field directly after a field move chosen in it.</summary>
    Completed,
    /// <summary>Cancelled before opening, or discarded by a game/mod reset.</summary>
    Cancelled,
    /// <summary>The game refused to open it. See <see cref="PartyMenuRequest.Refusal"/>.</summary>
    Rejected,
    /// <summary>Opening or returning failed. See <see cref="PartyMenuRequest.Failure"/>.</summary>
    Faulted,
}

/// <summary>Why the game refused to open a party menu (<c>enum ADMG_PartyMenuOpen</c>).</summary>
public enum PartyMenuRefusal
{
    /// <summary>Not refused. Any request the game didn't reject reports this.</summary>
    None,
    /// <summary>The player isn't on the overworld, or a battle is running.</summary>
    NotOnField,
    /// <summary>There's nobody in the party.</summary>
    NoPokemon,
    /// <summary>
    /// The item can't be used on a Pokémon from here. Either it has no field use, it isn't one the party menu handles,
    /// or it's a TM or HM, which needs the bag's own confirmation step.
    /// </summary>
    NotAPartyItem,
    /// <summary>The bag doesn't have the item.</summary>
    NotInBag,
}

/// <summary>A party-menu operation done outside the menu (<c>enum ADMG_PartyResult</c>).</summary>
public enum PartyActionResult
{
    /// <summary>It worked: the two Pokémon changed places, or the held item was set.</summary>
    Done,
    /// <summary>The first Pokémon's held item went to the second, which wasn't holding anything.</summary>
    ItemMoved,
    /// <summary>The two Pokémon traded held items.</summary>
    ItemSwapped,
    /// <summary>One of the slots is outside the current party.</summary>
    Invalid,
    /// <summary>Both slots are the same one.</summary>
    SameSlot,
    /// <summary>One of the Pokémon is an egg. Swapping places is the one action that doesn't check for this.</summary>
    Egg,
    /// <summary>The Pokémon whose item should move isn't holding one.</summary>
    NoItem,
    /// <summary>
    /// One of the Pokémon holds mail, which has to stay with its letter. <see cref="GamePartyActions.SetHeldItem"/> also
    /// reports this when the item it would give is mail.
    /// </summary>
    Mail,
    /// <summary>The party menu is open. Setting a held item is the one action that doesn't check for this.</summary>
    MenuOpen,
    /// <summary>The field is not idle (the SDK's own refusal; nothing was called).</summary>
    NotIdle,
}

/// <summary>A change a party menu made to one slot, found by comparing the party before and after.</summary>
public sealed record PartyMenuChange(int Slot, uint FromSpecies, uint ToSpecies);

/// <summary>A field party menu request. Queueing is not completion; the menu's own end supplies the completion signal.</summary>
public sealed class PartyMenuRequest
{
    private readonly Lock _sync = new();
    private PartyMenuRequestState _state = PartyMenuRequestState.Queued;
    private Exception? _failure;
    private PartyMenuRefusal _refusal;
    private IReadOnlyList<PartyMenuChange> _changes = [];

    internal PartyMenuRequest(uint item) => Item = item;

    /// <summary>The item used (0 for a menu opened to choose a Pokémon).</summary>
    public uint Item { get; }
    /// <summary>Where the request is now. It's safe to read from any thread.</summary>
    public PartyMenuRequestState State { get { lock (_sync) return _state; } }
    /// <summary>Why the game refused to open the menu. A request that wasn't rejected reports <see cref="PartyMenuRefusal.None"/>.</summary>
    public PartyMenuRefusal Refusal { get { lock (_sync) return _refusal; } }
    /// <summary>The exception, for a faulted request; null otherwise.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }
    /// <summary>
    /// After completion: the slots whose species changed (an evolution, a form change, a fusion or separation, a reorder).
    /// The party is compared slot by slot, so a fusion's partner leaving shows as its slot's species changing.
    /// </summary>
    public IReadOnlyList<PartyMenuChange> Changes { get { lock (_sync) return _changes; } }
    internal uint[] Before { get; set; } = [];

    /// <summary>Cancel queued work. An open menu closes only through its own UI.</summary>
    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state != PartyMenuRequestState.Queued) return false;
            _state = PartyMenuRequestState.Cancelled;
            return true;
        }
    }

    internal bool Start()
    {
        lock (_sync)
        {
            if (_state != PartyMenuRequestState.Queued) return false;
            _state = PartyMenuRequestState.Active;
            return true;
        }
    }

    internal void Finish(PartyMenuRequestState state, Exception? failure = null, PartyMenuRefusal refusal = PartyMenuRefusal.None,
        IReadOnlyList<PartyMenuChange>? changes = null)
    {
        lock (_sync) { _state = state; _failure = failure; _refusal = refusal; _changes = changes ?? []; }
    }
}

/// <summary>
/// The player's party for mods: the game's own field party menu (choose a Pokémon, or use a bag item on one, with repeated
/// candy use, evolution items, form items and fusions), and its held-item move and reorder done outside the menu with the
/// menu's rules. Everything starts at an idle field boundary.
/// </summary>
public sealed class GamePartyActions
{
    private readonly ExpansionGame _game;
    private readonly uint _returnCallback;
    private readonly uint _returnToField;
    private HashSet<PartyMenuRequest> _requests => _inFlight.Current.Requests;
    private readonly Lock _sync = new();
    private ref PartyMenuRequest? _active => ref _inFlight.Current.Active;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly HashSet<PartyMenuRequest> Requests = [];
        internal PartyMenuRequest? Active;
    }

    /// <summary>
    /// What party actions need from the build: native functions and constants. They're checked the first time
    /// <see cref="ExpansionGame.PartyActions"/> is read, and that read throws if any are missing.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_OpenFieldPartyMenu", "ADMG_GetFieldPartyMenuOpen", "ADMG_EndFieldPartyMenu", "ADMG_PartyMoveHeldItem", "ADMG_PartySwap",
            "SetMonData", "TryFormChange", "ItemIsMail", "UpdateFollowingPokemon", "SetMainCallback2(ptr)->void", "CB2_ReturnToField()->void"],
        constants: ["MON_DATA_HELD_ITEM", "B_TRAINER_PLAYER"]);

    internal GamePartyActions(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "party actions");
        game.RequireCapability(Capabilities.FieldBoundary);
        _returnToField = game.Symbols.Address("CB2_ReturnToField") | 1u;
        // The runtime owns this callback and removes it with the mod, as the summary request's.
        _returnCallback = game.Mod.RegisterNativeFunction("party-menu:return-to-field", "void()", call =>
        {
            Return(call.Context, viaCallback: true);
            return 0;
        });
        game.Mod.Resetting += Reset;
    }

    /// <summary>Queue the field party menu, as the start menu opens it. It waits while a script, battle, menu or locked field is active.</summary>
    public PartyMenuRequest Open() => Queue(new PartyMenuRequest(0));

    /// <summary>
    /// Queue a bag item's use on a Pokémon, as the bag uses it: the item must be in the bag and be one the bag uses on a Pokémon
    /// (medicine, candies, evolution and form items, fusion items; not TMs). Rare Candy and Exp. Candies repeat while the bag
    /// still holds one, and an evolution returns to the menu, as from the bag; the end comes back here, not to the bag.
    /// </summary>
    public PartyMenuRequest UseItem(uint item)
    {
        ArgumentOutOfRangeException.ThrowIfZero(item);
        return Queue(new PartyMenuRequest(item));
    }

    /// <summary>The menu's MOVE item action outside it: the source's item goes to the target (swapped if it holds one); both take their held-item forms.</summary>
    public PartyActionResult MoveHeldItem(GuestContext context, int from, int to) =>
        !_game.IsFieldIdle(context) ? PartyActionResult.NotIdle : Result(Call(context, "ADMG_PartyMoveHeldItem", (uint)from, (uint)to));

    /// <summary>The menu's SWITCH outside it: two party Pokémon change places; follower steps reset when the lead changes.</summary>
    public PartyActionResult Swap(GuestContext context, int slot1, int slot2) =>
        !_game.IsFieldIdle(context) ? PartyActionResult.NotIdle : Result(Call(context, "ADMG_PartySwap", (uint)slot1, (uint)slot2));

    /// <summary>
    /// Gives a party Pokémon a held item (or takes it, with 0) and applies its held-item form, as the menu's Give and Take do.
    /// The item itself is not taken from or put in the bag. Eggs and mail holders are refused.
    /// </summary>
    public PartyActionResult SetHeldItem(GuestContext context, int slot, uint item)
    {
        if (!_game.IsFieldIdle(context)) return PartyActionResult.NotIdle;
        if ((uint)slot >= (uint)_game.Party.Count) return PartyActionResult.Invalid;
        var record = _game.Party.Read(slot).Record;
        if (record.IsEgg) return PartyActionResult.Egg;
        if (IsMail(context, (uint)record.HeldItem) || IsMail(context, item)) return PartyActionResult.Mail;
        uint mon = _game.Party.AddressOf(slot);
        uint value = Guest.Machine.NativeMemory.Allocate(4, "sdk-party-held-item");
        try
        {
            Guest.Memory.Write32(value, item);
            Call(context, "SetMonData", mon, Named("MON_DATA_HELD_ITEM"), value);
        }
        finally { Guest.Machine.NativeMemory.Free(value); }
        bool changed = Call(context, "TryFormChange", mon, Named("FORM_CHANGE_ITEM_HOLD"), Named("B_TRAINER_PLAYER")) != 0;
        if (changed && slot == 0) Call(context, "UpdateFollowingPokemon");
        return PartyActionResult.Done;
    }

    private bool IsMail(GuestContext context, uint item) => item != 0 && (Call(context, "ItemIsMail", item) & 0xFF) != 0;

    private PartyMenuRequest Queue(PartyMenuRequest request)
    {
        lock (_sync) _requests.Add(request);
        try { _game.RunAtFieldBoundary(context => Open(context, request)); }
        catch (Exception error)
        {
            request.Finish(PartyMenuRequestState.Faulted, error);
            lock (_sync) _requests.Remove(request);
        }
        return request;
    }

    private void Open(GuestContext context, PartyMenuRequest request)
    {
        if (!request.Start()) { lock (_sync) _requests.Remove(request); return; }
        try
        {
            if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("The field is not idle.");
            lock (_sync)
            {
                if (_active is not null) throw new InvalidOperationException("This mod already owns an open party menu request.");
                _active = request;
            }
            request.Before = Species();
            uint action = Named(request.Item == 0 ? "ADMG_PARTY_OPEN_CHOOSE" : "ADMG_PARTY_OPEN_USE_ITEM");
            uint status = Call(context, "ADMG_OpenFieldPartyMenu", action, request.Item, _returnCallback);
            if (status != Named("ADMG_PARTY_OPEN_OK"))
            {
                lock (_sync) { _active = null; _requests.Remove(request); }
                request.Finish(PartyMenuRequestState.Rejected, refusal: Refusal(status));
                return;
            }
            // A field move chosen in the menu returns to the field without the menu's end callback: the next idle field ends it
            _game.RunAtFieldBoundary(next => { if (_active == request) Return(next, viaCallback: false); });
        }
        catch (Exception error)
        {
            request.Finish(PartyMenuRequestState.Faulted, error);
            lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
            throw;
        }
    }

    private void Return(GuestContext context, bool viaCallback)
    {
        PartyMenuRequest? request;
        lock (_sync) { request = _active; _active = null; }
        try
        {
            if (viaCallback) _game.Functions.Call(context, "SetMainCallback2", _returnToField);
            else _game.Functions.Call(context, "ADMG_EndFieldPartyMenu");
            if (request is null) return;
            uint[] after = Species();
            var changes = Enumerable.Range(0, Math.Max(after.Length, request.Before.Length))
                .Select(slot => new PartyMenuChange(slot, slot < request.Before.Length ? request.Before[slot] : 0, slot < after.Length ? after[slot] : 0))
                .Where(change => change.FromSpecies != change.ToSpecies).ToArray();
            request.Finish(PartyMenuRequestState.Completed, changes: changes);
        }
        catch (Exception error) { request?.Finish(PartyMenuRequestState.Faulted, error); throw; }
        finally { if (request is not null) lock (_sync) _requests.Remove(request); }
    }

    // The species of every slot (0 for an empty one), as stored
    private uint[] Species() => Enumerable.Range(0, _game.Party.Capacity)
        .Select(slot => _game.Party.Read(slot) is { HasSpecies: true } mon ? (uint)mon.Species : 0u).ToArray();

    private PartyMenuRefusal Refusal(uint status) =>
        status == Named("ADMG_PARTY_OPEN_NOT_ON_FIELD") ? PartyMenuRefusal.NotOnField
        : status == Named("ADMG_PARTY_OPEN_NO_POKEMON") ? PartyMenuRefusal.NoPokemon
        : status == Named("ADMG_PARTY_OPEN_NOT_A_PARTY_ITEM") ? PartyMenuRefusal.NotAPartyItem
        : status == Named("ADMG_PARTY_OPEN_NOT_IN_BAG") ? PartyMenuRefusal.NotInBag
        : throw new InvalidDataException($"ADMG_OpenFieldPartyMenu returned {status}.");

    private PartyActionResult Result(uint value)
    {
        foreach (var result in Enum.GetValues<PartyActionResult>())
        {
            if (result == PartyActionResult.NotIdle) continue;
            if (Named("ADMG_PARTY_" + Snake(result.ToString())) == value) return result;
        }
        throw new InvalidDataException($"The game returned an unknown party result {value}.");
    }

    internal static string Snake(string name) => string.Concat(name.Select((ch, i) => char.IsUpper(ch) && i > 0 ? "_" + ch : ch.ToString())).ToUpperInvariant();

    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _requests) request.Finish(PartyMenuRequestState.Cancelled);
            _requests.Clear();
            _active = null;
        }
    }

    private uint Call(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value) : throw new InvalidDataException($"The descriptor measures no {name}.");
}

public sealed partial class ExpansionGame
{
    private GamePartyActions? _partyActions;
    /// <summary>The field party menu for mods, and its held-item move and reorder outside the menu.</summary>
    public GamePartyActions PartyActions => CreateOnce(ref _partyActions, () => new GamePartyActions(this));
}
