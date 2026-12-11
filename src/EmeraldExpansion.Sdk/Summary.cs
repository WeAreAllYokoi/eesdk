
namespace EmeraldExpansion.Sdk;

/// <summary>The observed lifetime of one summary-screen request.</summary>
public enum SummaryRequestState
{
    /// <summary>Waiting for an idle overworld boundary.</summary>
    Queued,
    /// <summary>The native summary initializer was called; its return callback has not run.</summary>
    Active,
    /// <summary>The native summary closed and returned through this request's callback.</summary>
    Completed,
    /// <summary>Cancelled before opening, or discarded by a game/mod reset.</summary>
    Cancelled,
    /// <summary>The request could not start because its party slot was unavailable.</summary>
    Rejected,
    /// <summary>Opening or returning failed. See <see cref="SummaryRequest.Failure"/>.</summary>
    Faulted,
}

/// <summary>A summary request. Queueing is not completion; native closure supplies the completion signal.</summary>
public sealed class SummaryRequest
{
    private readonly Lock _sync = new();
    private SummaryRequestState _state = SummaryRequestState.Queued;
    private Exception? _failure;
    private int? _lastViewedPartySlot;

    /// <summary>Current observed state.</summary>
    public SummaryRequestState State { get { lock (_sync) return _state; } }
    /// <summary>The last party slot viewed, available after native closure.</summary>
    public int? LastViewedPartySlot { get { lock (_sync) return _lastViewedPartySlot; } }
    /// <summary>The error that prevented opening/return, if the request faulted.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }

    /// <summary>Cancel queued work. An open native screen must close through its normal UI; it is not forcibly torn down.</summary>
    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state != SummaryRequestState.Queued) return false;
            _state = SummaryRequestState.Cancelled;
            return true;
        }
    }

    internal bool Start()
    {
        lock (_sync)
        {
            if (_state != SummaryRequestState.Queued) return false;
            _state = SummaryRequestState.Active;
            return true;
        }
    }

    internal void Finish(SummaryRequestState state, Exception? failure = null, int? slot = null)
    {
        lock (_sync) { _state = state; _failure = failure; _lastViewedPartySlot = slot; }
    }
}

/// <summary>Owned requests for the native player-party summary screen, started only from an idle overworld.</summary>
public sealed class GameSummary
{
    private readonly ExpansionGame _game;
    private readonly uint _returnCallback;
    private readonly uint _returnToField;
    private readonly uint _lastViewed;
    private HashSet<SummaryRequest> _requests => _inFlight.Current.Requests;
    private readonly Lock _sync = new();
    private ref SummaryRequest? _active => ref _inFlight.Current.Active;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly HashSet<SummaryRequest> Requests = [];
        internal SummaryRequest? Active;
    }

    /// <summary>Native entry, callback and measured modes used by this service, the stored Pokémon's too; party and field-boundary requirements also apply.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ShowPokemonSummaryScreen(u8,ptr,u8,u8,ptr)->void", "SetMainCallback2(ptr)->void", "CB2_ReturnToField()->void", "GetBoxedMonPtr", "GetBoxMonData2"],
        symbols: ["gLastViewedMonIndex", "gInitialSummaryScreenCallback", "gSpecialVar_MonBoxId", "gSpecialVar_MonBoxPos"],
        constants: ["SUMMARY_MODE_NORMAL", "SUMMARY_MODE_LOCK_MOVES", "SUMMARY_MODE_BOX", "MON_DATA_SPECIES", "PC_MON_CHOSEN", "TOTAL_BOXES_COUNT", "IN_BOX_COUNT"]);

    internal GameSummary(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "player-party summary requests");
        game.RequireCapability(Capabilities.FieldBoundary);
        _ = game.Party;
        _returnToField = game.Symbols.Address("CB2_ReturnToField") | 1u;
        _lastViewed = game.Symbols.Address("gLastViewedMonIndex");
        // The runtime owns this callback and removes it with the mod, like script native functions.
        _returnCallback = game.Mod.RegisterNativeFunction("summary:return-to-field", "void()", call =>
        {
            Return(call.Context);
            return 0;
        });
        game.Mod.Resetting += Reset;
    }

    /// <summary>
    /// Queue a normal player-party summary. It waits while a script, battle, menu or locked field is active.
    /// Read <see cref="SummaryRequest.State"/> to distinguish waiting, opening and completion. Only queued work can be cancelled.
    /// </summary>
    public SummaryRequest RequestParty(int initialSlot = 0, bool allowMoveReordering = true)
    {
        if ((uint)initialSlot >= (uint)_game.Party.Capacity) throw new ArgumentOutOfRangeException(nameof(initialSlot));
        var request = new SummaryRequest();
        lock (_sync) _requests.Add(request);
        try
        {
            _game.RunAtFieldBoundary(context => Open(context, request, initialSlot, allowMoveReordering));
        }
        catch (Exception error)
        {
            request.Finish(SummaryRequestState.Faulted, error);
            lock (_sync) _requests.Remove(request);
        }
        return request;
    }

    /// <summary>
    /// Queue the summary of a stored Pokémon, as the PC opens it (<c>SUMMARY_MODE_BOX</c>, the box's other Pokémon a page
    /// away). The selected relearner rules apply to it as in the PC: its relearner prompt teaches the stored Pokémon and
    /// returns to its summary. Rejected for an empty position, or while another flow's summary return is pending.
    /// </summary>
    public SummaryRequest RequestBox(int box, int position)
    {
        int boxes = checked((int)_game.Layout.Constant("TOTAL_BOXES_COUNT")), positions = checked((int)_game.Layout.Constant("IN_BOX_COUNT"));
        if ((uint)box >= (uint)boxes) throw new ArgumentOutOfRangeException(nameof(box));
        if ((uint)position >= (uint)positions) throw new ArgumentOutOfRangeException(nameof(position));
        var request = new SummaryRequest();
        lock (_sync) _requests.Add(request);
        try
        {
            _game.RunAtFieldBoundary(context => OpenBox(context, request, box, position));
        }
        catch (Exception error)
        {
            request.Finish(SummaryRequestState.Faulted, error);
            lock (_sync) _requests.Remove(request);
        }
        return request;
    }

    private void OpenBox(GuestContext context, SummaryRequest request, int box, int position)
    {
        if (!request.Start()) { lock (_sync) _requests.Remove(request); return; }
        try
        {
            if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("The field is not idle.");
            uint Call(string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
            uint boxMon = Call("GetBoxedMonPtr", (uint)box, (uint)position);
            uint species = Call("GetBoxMonData2", boxMon, checked((uint)_game.Layout.Constant("MON_DATA_SPECIES")));
            // The summary keeps the first caller's return (gInitialSummaryScreenCallback is set only when empty)
            if (species == 0 || Guest.Memory.Read32(_game.Symbols.Address("gInitialSummaryScreenCallback")) != 0)
            {
                request.Finish(SummaryRequestState.Rejected, new InvalidOperationException(species == 0
                    ? $"Box {box} position {position} holds no Pokémon." : "Another summary's return is pending."));
                lock (_sync) _requests.Remove(request);
                return;
            }
            lock (_sync)
            {
                if (_active is not null) throw new InvalidOperationException("This mod already owns an open summary request.");
                _active = request;
            }
            // PC_MON_CHOSEN: the summary reads gSpecialVar_MonBoxId/MonBoxPos, as the PC and the relearner's return do
            Guest.Memory.Write32(_game.Symbols.Address("gSpecialVar_MonBoxId"), (uint)box);
            Guest.Memory.Write32(_game.Symbols.Address("gSpecialVar_MonBoxPos"), (uint)position);
            uint pcMonChosen = checked((uint)_game.Layout.Constant("PC_MON_CHOSEN"));
            Call("ShowPokemonSummaryScreen", checked((uint)_game.Layout.Constant("SUMMARY_MODE_BOX")), boxMon, pcMonChosen,
                checked((uint)_game.Layout.Constant("IN_BOX_COUNT")) - 1, _returnCallback);
        }
        catch (Exception error)
        {
            request.Finish(SummaryRequestState.Faulted, error);
            lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
            throw;
        }
    }

    private void Open(GuestContext context, SummaryRequest request, int slot, bool allowMoveReordering)
    {
        if (!request.Start()) { lock (_sync) _requests.Remove(request); return; }
        try
        {
            // The queue checks this before each item, and the native initializer changes callback2 before returning.
            if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("The field is not idle.");
            int count = _game.Party.Count;
            if ((uint)slot >= (uint)count)
            {
                request.Finish(SummaryRequestState.Rejected, new InvalidOperationException($"The player's party has no Pokémon in slot {slot}."));
                lock (_sync) _requests.Remove(request);
                return;
            }
            lock (_sync)
            {
                if (_active is not null) throw new InvalidOperationException("This mod already owns an open summary request.");
                _active = request;
            }
            uint mode = checked((uint)_game.Layout.Constant(allowMoveReordering ? "SUMMARY_MODE_NORMAL" : "SUMMARY_MODE_LOCK_MOVES"));
            _game.Functions.Call(context, "ShowPokemonSummaryScreen", mode, _game.Party.Address, (uint)slot, (uint)(count - 1), _returnCallback);
        }
        catch (Exception error)
        {
            request.Finish(SummaryRequestState.Faulted, error);
            lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
            throw; // A native execution fault must retain the runtime's normal fault containment, not resume a partial scene.
        }
    }

    private void Return(GuestContext context)
    {
        SummaryRequest? request;
        lock (_sync) { request = _active; _active = null; }
        if (request is null) return;
        try
        {
            _game.Functions.Call(context, "SetMainCallback2", _returnToField);
            request?.Finish(SummaryRequestState.Completed, slot: Guest.Memory.Read8(_lastViewed));
        }
        catch (Exception error) { request?.Finish(SummaryRequestState.Faulted, error); throw; }
        finally { if (request is not null) lock (_sync) _requests.Remove(request); }
    }

    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _requests) request.Finish(SummaryRequestState.Cancelled);
            _requests.Clear();
            _active = null;
        }
    }
}

public sealed partial class ExpansionGame
{
    private GameSummary? _summary;
    /// <summary>Player-party summary requests, started at an idle field boundary with a mod-owned return callback.</summary>
    public GameSummary Summary => CreateOnce(ref _summary, () => new GameSummary(this));
}
