
namespace EmeraldExpansion.Sdk;

/// <summary>The observed lifetime of an owned native DexNav scene.</summary>
public enum DexNavGuiRequestState
{
    /// <summary>Waiting for an idle field boundary.</summary>
    Queued,
    /// <summary>The native initializer is being called.</summary>
    Opening,
    /// <summary>The native initializer accepted the request; its exit callback has not run.</summary>
    Active,
    /// <summary>The native scene cleaned up and returned through the owned callback.</summary>
    Completed,
    /// <summary>Cancelled while queued, or discarded on game/mod reset.</summary>
    Cancelled,
    /// <summary>A native prerequisite or graphics setup failed.</summary>
    Rejected,
    /// <summary>A native execution or API-contract failure occurred.</summary>
    Faulted,
}
/// <summary>The native initializer's measured acceptance or rejection reason.</summary>
public enum DexNavGuiOpenStatus
{
    /// <summary>The real native initializer allocated the scene and installed its setup callback.</summary>
    Started,
    /// <summary>The independent DexNav policy is disabled.</summary>
    Disabled,
    /// <summary>A required field binding is absent.</summary>
    MissingBindings,
    /// <summary>The host-backed selection record is unavailable.</summary>
    MissingState,
    /// <summary>The field, fade, active search or another GUI prevents opening now.</summary>
    FieldBusy,
    /// <summary>The native GUI allocation failed.</summary>
    AllocationFailed,
    /// <summary>No native return callback was supplied.</summary>
    InvalidCallback,
}
/// <summary>The real scene's exit outcome. SearchSelected does not promise that a field encounter was successfully spawned.</summary>
public enum DexNavGuiResult
{
    /// <summary>The GUI closed normally without requesting a search.</summary>
    Closed,
    /// <summary>The GUI selected a search; subsequent native field-search success is separate.</summary>
    SearchSelected,
    /// <summary>The real graphics setup failed and returned through cleanup.</summary>
    SetupFailed,
}

/// <summary>One request; native acceptance and the native exit callback supply its state transitions.</summary>
public sealed class DexNavGuiRequest
{
    private readonly Lock _sync = new();
    private DexNavGuiRequestState _state = DexNavGuiRequestState.Queued;
    private DexNavGuiOpenStatus? _openStatus;
    private DexNavGuiResult? _result;
    private DexNavSelection? _selection;
    private Exception? _failure;
    /// <summary>Current observed lifecycle state.</summary>
    public DexNavGuiRequestState State { get { lock (_sync) return _state; } }
    /// <summary>The most recent native initializer response, if it has been called.</summary>
    public DexNavGuiOpenStatus? OpenStatus { get { lock (_sync) return _openStatus; } }
    /// <summary>The native exit outcome, available only after its owned return callback.</summary>
    public DexNavGuiResult? Result { get { lock (_sync) return _result; } }
    /// <summary>The actual selection at GUI exit, which may differ from the registered R-button selection.</summary>
    public DexNavSelection? SearchSelection { get { lock (_sync) return _selection; } }
    /// <summary>The reason a request was rejected or faulted.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }
    /// <summary>Only waiting work can be cancelled; an open scene closes through its normal UI.</summary>
    public bool Cancel()
    {
        lock (_sync) { if (_state != DexNavGuiRequestState.Queued) return false; _state = DexNavGuiRequestState.Cancelled; return true; }
    }
    internal bool Begin()
    {
        lock (_sync) { if (_state != DexNavGuiRequestState.Queued) return false; _state = DexNavGuiRequestState.Opening; return true; }
    }
    internal void Finish(DexNavGuiRequestState state, DexNavGuiOpenStatus? status = null, DexNavGuiResult? result = null,
                         DexNavSelection? selection = null, Exception? failure = null)
    {
        lock (_sync) { _state = state; if (status.HasValue) _openStatus = status; _result = result; _selection = selection; _failure = failure; }
    }
}

public sealed partial class GameDexNav
{
    private GuiRequests? _gui;
    /// <summary>Measured native scene adapter, callback, outcomes and environment identities; field-boundary requirements also apply.</summary>
    public static Requirements GuiRequirements { get; } = Requirements.Create(
        functions: ["ADMG_TryOpenDexNavGui(ptr)->u32", "ADMG_GetDexNavGuiResult()->u32", "ADMG_GetDexNavGuiExitSpecies()->u32",
                    "ADMG_GetDexNavGuiExitEnvironment()->u32", "SetMainCallback2(ptr)->void", "CB2_ReturnToField()->void"],
        constants: ["ADMG_DEXNAV_GUI_STARTED", "ADMG_DEXNAV_GUI_DISABLED", "ADMG_DEXNAV_GUI_MISSING_BINDINGS", "ADMG_DEXNAV_GUI_MISSING_STATE",
                    "ADMG_DEXNAV_GUI_FIELD_BUSY", "ADMG_DEXNAV_GUI_ALLOCATION_FAILED", "ADMG_DEXNAV_GUI_INVALID_CALLBACK",
                    "ADMG_DEXNAV_GUI_PENDING", "ADMG_DEXNAV_GUI_CLOSED", "ADMG_DEXNAV_GUI_SEARCH_SELECTED", "ADMG_DEXNAV_GUI_SETUP_FAILED",
                    "ENCOUNTER_TYPE_LAND", "ENCOUNTER_TYPE_WATER", "ENCOUNTER_TYPE_HIDDEN"]);

    /// <summary>Queue the real native DexNav GUI for an idle field boundary. Busy field/fade/search conditions defer opening.
    /// Missing policy, bindings, state or allocation rejects the request. Completion requires the actual scene exit callback.</summary>
    public DexNavGuiRequest RequestGui() => _game.CreateOnce(ref _gui, () => new GuiRequests(this)).Request();

    private sealed class GuiRequests
    {
        private readonly GameDexNav _dexNav;
        private readonly ExpansionGame _game;
        private readonly uint _callback;
        private readonly uint _returnToField;
        private readonly Lock _sync = new();
        private HashSet<DexNavGuiRequest> _requests => _inFlight.Current.Requests;
        private ref DexNavGuiRequest? _active => ref _inFlight.Current.Active;

        // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
        // its reset
        private readonly PerMachine<InFlight> _inFlight = new();

        private sealed class InFlight
        {
            internal readonly HashSet<DexNavGuiRequest> Requests = [];
            internal DexNavGuiRequest? Active;
        }

        internal GuiRequests(GameDexNav dexNav)
        {
            _dexNav = dexNav;
            _game = dexNav._game;
            _game.Validator.Require(GuiRequirements, "owned DexNav GUI requests");
            _game.RequireCapability(Capabilities.FieldBoundary);
            _returnToField = _game.Symbols.Address("CB2_ReturnToField") | 1u;
            _callback = _game.Mod.RegisterNativeFunction("dexnav:return-to-field", "void()", call => { Return(call.Context); return 0; });
            _game.Mod.Resetting += Reset;
        }
        internal DexNavGuiRequest Request()
        {
            var request = new DexNavGuiRequest();
            lock (_sync) _requests.Add(request);
            try { Queue(request); }
            catch (Exception error) { request.Finish(DexNavGuiRequestState.Faulted, failure: error); Remove(request); }
            return request;
        }
        private void Queue(DexNavGuiRequest request) => _game.RunAtFieldBoundary(context => Open(context, request));
        private void Remove(DexNavGuiRequest request) { lock (_sync) _requests.Remove(request); }
        private uint Value(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value)
            ? checked((uint)value) : throw new InvalidDataException($"The native DexNav GUI has no measured identity {name}.");
        private DexNavGuiOpenStatus Status(uint value)
        {
            foreach (var (name, status) in new (string, DexNavGuiOpenStatus)[] {
                ("STARTED", DexNavGuiOpenStatus.Started), ("DISABLED", DexNavGuiOpenStatus.Disabled),
                ("MISSING_BINDINGS", DexNavGuiOpenStatus.MissingBindings), ("MISSING_STATE", DexNavGuiOpenStatus.MissingState),
                ("FIELD_BUSY", DexNavGuiOpenStatus.FieldBusy), ("ALLOCATION_FAILED", DexNavGuiOpenStatus.AllocationFailed),
                ("INVALID_CALLBACK", DexNavGuiOpenStatus.InvalidCallback) })
                if (value == Value("ADMG_DEXNAV_GUI_" + name)) return status;
            throw new InvalidDataException("The native DexNav initializer returned an unknown status.");
        }
        private void Open(GuestContext context, DexNavGuiRequest request)
        {
            if (!request.Begin()) { Remove(request); return; }
            try
            {
                if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("The field is not idle.");
                lock (_sync) if (_active is not null) throw new InvalidOperationException("This mod already owns an open DexNav scene.");
                DexNavGuiOpenStatus status = Status(_game.Functions.Call(context, "ADMG_TryOpenDexNavGui", _callback).Value);
                if (status == DexNavGuiOpenStatus.Started)
                {
                    lock (_sync) _active = request;
                    request.Finish(DexNavGuiRequestState.Active, status);
                }
                else if (status == DexNavGuiOpenStatus.FieldBusy)
                {
                    request.Finish(DexNavGuiRequestState.Queued, status);
                    Queue(request); // Field queue snapshots its count; retry occurs at a later boundary.
                }
                else
                {
                    request.Finish(DexNavGuiRequestState.Rejected, status, failure: new InvalidOperationException($"Native DexNav opening was rejected: {status}."));
                    Remove(request);
                }
            }
            catch (Exception error)
            {
                request.Finish(DexNavGuiRequestState.Faulted, failure: error);
                lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
                throw;
            }
        }
        private void Return(GuestContext context)
        {
            DexNavGuiRequest? request;
            lock (_sync) { request = _active; _active = null; }
            if (request is null) return;
            try
            {
                // Native cleanup has finished. Preserve callback1, including its deferred field search after A.
                _game.Functions.Call(context, "SetMainCallback2", _returnToField);
                uint result = _game.Functions.Call(context, "ADMG_GetDexNavGuiResult").Value;
                if (result == Value("ADMG_DEXNAV_GUI_CLOSED")) request.Finish(DexNavGuiRequestState.Completed, result: DexNavGuiResult.Closed);
                else if (result == Value("ADMG_DEXNAV_GUI_SEARCH_SELECTED"))
                {
                    uint species = _game.Functions.Call(context, "ADMG_GetDexNavGuiExitSpecies").Value;
                    uint environment = _game.Functions.Call(context, "ADMG_GetDexNavGuiExitEnvironment").Value;
                    DexNavEnvironment selected = Enum.GetValues<DexNavEnvironment>().SingleOrDefault(value => _dexNav.EnvironmentValue(value) == environment, (DexNavEnvironment)(-1));
                    if (species == 0 || !Enum.IsDefined(selected)) throw new InvalidDataException("Native DexNav exit returned an invalid search selection.");
                    request.Finish(DexNavGuiRequestState.Completed, result: DexNavGuiResult.SearchSelected, selection: new(species, selected));
                }
                else if (result == Value("ADMG_DEXNAV_GUI_SETUP_FAILED"))
                    request.Finish(DexNavGuiRequestState.Rejected, result: DexNavGuiResult.SetupFailed, failure: new InvalidOperationException("The native DexNav graphics setup failed and returned to the field."));
                else throw new InvalidDataException("The native DexNav scene returned without a valid exit outcome.");
            }
            catch (Exception error) { request.Finish(DexNavGuiRequestState.Faulted, failure: error); throw; }
            finally { Remove(request); }
        }
        private void Reset()
        {
            lock (_sync) { foreach (var request in _requests) request.Finish(DexNavGuiRequestState.Cancelled); _requests.Clear(); _active = null; }
        }
    }
}
