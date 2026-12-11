
namespace EmeraldExpansion.Sdk;

/// <summary>The real native search's current state or most recent terminal outcome.</summary>
public enum DexNavSearchState
{
    /// <summary>Idle.</summary>
    Idle,
    /// <summary>Tracking.</summary>
    Tracking,
    /// <summary>Hidden.</summary>
    Hidden,
    /// <summary>Cancelled.</summary>
    Cancelled,
    /// <summary>Timed out.</summary>
    TimedOut,
    /// <summary>Lost signal.</summary>
    LostSignal,
    /// <summary>Moved too fast.</summary>
    MovedTooFast,
    /// <summary>Encounter ready.</summary>
    EncounterReady,
    /// <summary>Not found.</summary>
    NotFound,
    /// <summary>Too dark.</summary>
    TooDark,
    /// <summary>Allocation failed.</summary>
    AllocationFailed,
    /// <summary>Map changed.</summary>
    MapChanged,
    /// <summary>Disabled.</summary>
    Disabled,
}
/// <summary>The native field-search initializer's acceptance or rejection reason.</summary>
public enum DexNavSearchStartStatus
{
    /// <summary>Started.</summary>
    Started,
    /// <summary>Disabled.</summary>
    Disabled,
    /// <summary>Missing bindings.</summary>
    MissingBindings,
    /// <summary>Missing state.</summary>
    MissingState,
    /// <summary>Field busy.</summary>
    FieldBusy,
    /// <summary>Already searching.</summary>
    AlreadySearching,
    /// <summary>Invalid species.</summary>
    InvalidSpecies,
    /// <summary>Invalid environment.</summary>
    InvalidEnvironment,
    /// <summary>Allocation failed.</summary>
    AllocationFailed,
    /// <summary>Too dark.</summary>
    TooDark,
    /// <summary>Not found.</summary>
    NotFound,
}
/// <summary>An owned request's observed lifetime. Finished/EncounterReady means the native encounter was generated and its battle script scheduled, not a completed battle.</summary>
public enum DexNavSearchRequestState
{
    /// <summary>Queued.</summary>
    Queued,
    /// <summary>Opening.</summary>
    Opening,
    /// <summary>Active.</summary>
    Active,
    /// <summary>Finished.</summary>
    Finished,
    /// <summary>Cancelled.</summary>
    Cancelled,
    /// <summary>Rejected.</summary>
    Rejected,
    /// <summary>Faulted.</summary>
    Faulted,
}
/// <summary>A read-only sample of the actual native transient search. Active-only fields are zero after native cleanup.</summary>
// aislop-ignore-next-line complexity/too-many-params -- a positional record: these are its properties
public sealed record DexNavSearchSnapshot(DexNavSearchState State, uint Species, DexNavEnvironment? Environment,
    uint Proximity, int TileX, int TileY, uint ElapsedFrames, uint SearchLevel, bool HiddenSearch, uint MovementCount)
{
    /// <summary>Whether the native search allocation is active.</summary>
    public bool IsActive => State is DexNavSearchState.Tracking or DexNavSearchState.Hidden;
}

/// <summary>A field-search request that follows the real native search until its terminal outcome is observed.</summary>
public sealed class DexNavSearchRequest
{
    private readonly Lock _sync = new();
    private DexNavSearchRequestState _state = DexNavSearchRequestState.Queued;
    private DexNavSearchStartStatus? _startStatus;
    private DexNavSearchSnapshot? _snapshot;
    private Exception? _failure;
    private bool _cancelQueued;
    internal Action? QueueCancellation;
    /// <summary>Current observed request state.</summary>
    public DexNavSearchRequestState State { get { lock (_sync) return _state; } }
    /// <summary>The measured native initializer response, if it was called.</summary>
    public DexNavSearchStartStatus? StartStatus { get { lock (_sync) return _startStatus; } }
    /// <summary>The most recently observed native state and active-search fields.</summary>
    public DexNavSearchSnapshot? Snapshot { get { lock (_sync) return _snapshot; } }
    /// <summary>A rejection or native execution failure, if present.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }
    /// <summary>Cancel waiting work, or queue real native cleanup for the next idle boundary. Active cancellation is complete only when State changes.</summary>
    public bool Cancel()
    {
        Action? cancel;
        lock (_sync)
        {
            if (_state == DexNavSearchRequestState.Queued) { _state = DexNavSearchRequestState.Cancelled; return true; }
            if (_state != DexNavSearchRequestState.Active || _cancelQueued) return false;
            _cancelQueued = true;
            cancel = QueueCancellation;
        }
        cancel?.Invoke();
        return true;
    }
    internal bool Begin()
    {
        lock (_sync) { if (_state != DexNavSearchRequestState.Queued) return false; _state = DexNavSearchRequestState.Opening; return true; }
    }
    internal void Update(DexNavSearchRequestState state, DexNavSearchStartStatus? status = null, DexNavSearchSnapshot? snapshot = null, Exception? error = null)
    {
        lock (_sync) { _state = state; if (status.HasValue) _startStatus = status; if (snapshot is not null) _snapshot = snapshot; _failure = error; }
    }
}

public sealed partial class GameDexNav
{
    private FieldSearchRequests? _searchRequests;
    private static readonly (DexNavSearchState State, string Name)[] SearchStates = [
        (DexNavSearchState.Idle, "IDLE"), (DexNavSearchState.Tracking, "TRACKING"), (DexNavSearchState.Hidden, "HIDDEN"),
        (DexNavSearchState.Cancelled, "CANCELLED"), (DexNavSearchState.TimedOut, "TIMED_OUT"), (DexNavSearchState.LostSignal, "LOST_SIGNAL"),
        (DexNavSearchState.MovedTooFast, "MOVED_TOO_FAST"), (DexNavSearchState.EncounterReady, "ENCOUNTER_READY"),
        (DexNavSearchState.NotFound, "NOT_FOUND"), (DexNavSearchState.TooDark, "TOO_DARK"), (DexNavSearchState.AllocationFailed, "ALLOCATION_FAILED"),
        (DexNavSearchState.MapChanged, "MAP_CHANGED"), (DexNavSearchState.Disabled, "DISABLED") ];
    private static readonly (DexNavSearchStartStatus Status, string Name)[] StartStatuses = [
        (DexNavSearchStartStatus.Started, "STARTED"), (DexNavSearchStartStatus.Disabled, "DISABLED"),
        (DexNavSearchStartStatus.MissingBindings, "MISSING_BINDINGS"), (DexNavSearchStartStatus.MissingState, "MISSING_STATE"),
        (DexNavSearchStartStatus.FieldBusy, "FIELD_BUSY"), (DexNavSearchStartStatus.AlreadySearching, "ALREADY_SEARCHING"),
        (DexNavSearchStartStatus.InvalidSpecies, "INVALID_SPECIES"), (DexNavSearchStartStatus.InvalidEnvironment, "INVALID_ENVIRONMENT"),
        (DexNavSearchStartStatus.AllocationFailed, "ALLOCATION_FAILED"), (DexNavSearchStartStatus.TooDark, "TOO_DARK"), (DexNavSearchStartStatus.NotFound, "NOT_FOUND") ];
    /// <summary>Measured field-search functions, transient snapshot members and named statuses used by this service.</summary>
    public static Requirements SearchRequirements { get; } = Requirements.Create(
        functions: ["ADMG_TryStartDexNavSearch(u32,u32)->u32", "ADMG_TryStartRegisteredDexNavSearch()->u32", "ADMG_ReadDexNavSearch(ptr)->u32", "ADMG_CancelDexNavSearch()->u32",
                    "ADMG_GetDexNavDetectorEnabled()->u32", "ADMG_SetDexNavDetectorEnabled(u32)->u32", "ADMG_GetDexNavDetectorSteps()->u32",
                    "ADMG_AdvanceDexNavSearchStep()->u32", "ADMG_AdvanceDexNavDetectorStep()->u32"],
        fields: ["ADMG_DexNavSearchSnapshot.state:u32", "ADMG_DexNavSearchSnapshot.species:u32", "ADMG_DexNavSearchSnapshot.environment:u32",
                 "ADMG_DexNavSearchSnapshot.proximity:u32", "ADMG_DexNavSearchSnapshot.tileX:s32", "ADMG_DexNavSearchSnapshot.tileY:s32",
                 "ADMG_DexNavSearchSnapshot.elapsedFrames:u32", "ADMG_DexNavSearchSnapshot.searchLevel:u32", "ADMG_DexNavSearchSnapshot.hiddenSearch:u32",
                 "ADMG_DexNavSearchSnapshot.movementCount:u32"],
        constants: [.. SearchStates.Select(value => "ADMG_DEXNAV_SEARCH_" + value.Name), .. StartStatuses.Select(value => "ADMG_DEXNAV_START_" + value.Name),
                    "ENCOUNTER_TYPE_LAND", "ENCOUNTER_TYPE_WATER", "ENCOUNTER_TYPE_HIDDEN"]);

    /// <summary>Read real native search state without enabling or starting gameplay.</summary>
    public DexNavSearchSnapshot SearchSnapshot(GuestContext context)
    {
        DexNavSearchSnapshot? result = null;
        context.RunNested(inner => result = ReadSearchSnapshot(inner));
        return result ?? throw new InvalidOperationException("The nested call returned without reading the DexNav search snapshot.");
    }
    private DexNavSearchSnapshot ReadSearchSnapshot(GuestContext context)
    {
        _game.Validator.Require(SearchRequirements, "DexNav field-search state");
        uint pointer = context.Reserve(_game.Layout.Struct("ADMG_DexNavSearchSnapshot").Size);
        RequireCompleted(_game.Functions.Call(context, "ADMG_ReadDexNavSearch", pointer).Value);
        uint Read(string field) => _game.Layout.Access("ADMG_DexNavSearchSnapshot", field).ReadUInt(pointer);
        int Signed(string field) => _game.Layout.Access("ADMG_DexNavSearchSnapshot", field).ReadInt(pointer);
        uint nativeState = Read("state");
        var state = SearchStates.Single(value => Named("ADMG_DEXNAV_SEARCH_" + value.Name) == nativeState).State;
        bool active = state is DexNavSearchState.Tracking or DexNavSearchState.Hidden;
        DexNavEnvironment? environment = active
            ? Enum.GetValues<DexNavEnvironment>().Single(value => EnvironmentValue(value) == Read("environment")) : null;
        return new(state, Read("species"), environment, Read("proximity"), Signed("tileX"), Signed("tileY"),
            Read("elapsedFrames"), Read("searchLevel"), Boolean(Read("hiddenSearch")), Read("movementCount"));
    }
    /// <summary>
    /// Native timeout threshold in seconds: <c>DEXNAV_TIMEOUT</c> as currently selected (game.Config). The native step consumer
    /// decides expiry from the real frame counter.
    /// </summary>
    public uint SearchTimeoutSeconds(GuestContext context)
    {
        _game.Validator.Require(SearchRequirements, "DexNav search timeout");
        return _game.Config.Current(context, "DEXNAV_TIMEOUT");
    }
    /// <summary>Read the existing bound detector flag; missing binding is an error.</summary>
    public bool DetectorEnabled(GuestContext context) { _game.Validator.Require(SearchRequirements, "DexNav detector"); return Boolean(_game.Functions.Call(context, "ADMG_GetDexNavDetectorEnabled").Value); }
    /// <summary>Set the existing detector flag. Does not enable DexNav or perform a scan.</summary>
    public void SetDetectorEnabled(GuestContext context, bool enabled) { _game.Validator.Require(SearchRequirements, "DexNav detector"); RequireCompleted(_game.Functions.Call(context, "ADMG_SetDexNavDetectorEnabled", enabled ? 1u : 0u).Value); }
    /// <summary>Read the existing bound detector step counter, without an additional state record.</summary>
    public uint DetectorSteps(GuestContext context)
    {
        _game.Validator.Require(SearchRequirements, "DexNav detector steps");
        uint value = _game.Functions.Call(context, "ADMG_GetDexNavDetectorSteps").Value;
        return value != uint.MaxValue ? value : throw new InvalidOperationException("The native DexNav detector counter binding is unavailable.");
    }
    /// <summary>Run the real search step consumer at a safe field boundary. True means it scheduled a native event script.
    /// Normal player steps already call this consumer; do not notify the same step twice.</summary>
    public bool AdvanceSearchStep(GuestContext context) { _game.Validator.Require(SearchRequirements, "DexNav search step"); return Boolean(_game.Functions.Call(context, "ADMG_AdvanceDexNavSearchStep").Value); }
    /// <summary>Run one real detector step at a safe field boundary. Normal player steps already do this; do not double count.</summary>
    public bool AdvanceDetectorStep(GuestContext context) { _game.Validator.Require(SearchRequirements, "DexNav detector step"); return Boolean(_game.Functions.Call(context, "ADMG_AdvanceDexNavDetectorStep").Value); }
    /// <summary>Queue a search using a full-width species and separate environment, without changing registered selection.</summary>
    public DexNavSearchRequest RequestSearch(DexNavSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        _ = EnvironmentValue(selection.Environment);
        return Requests.Request(selection);
    }
    /// <summary>Queue a search using the registered species/environment as read at its eventual idle field boundary.</summary>
    public DexNavSearchRequest RequestRegisteredSearch() => Requests.Request(null);
    private FieldSearchRequests Requests => _game.CreateOnce(ref _searchRequests, () => new FieldSearchRequests(this));
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value)
        ? checked((uint)value) : throw new InvalidDataException($"The native DexNav search has no measured identity {name}.");

    private sealed class FieldSearchRequests
    {
        private readonly GameDexNav _dexNav;
        private readonly ExpansionGame _game;
        private readonly Lock _sync = new();
        private HashSet<DexNavSearchRequest> _requests => _inFlight.Current.Requests;
        private ref DexNavSearchRequest? _active => ref _inFlight.Current.Active;

        // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
        // its reset
        private readonly PerMachine<InFlight> _inFlight = new();

        private sealed class InFlight
        {
            internal readonly HashSet<DexNavSearchRequest> Requests = [];
            internal DexNavSearchRequest? Active;
        }

        internal FieldSearchRequests(GameDexNav dexNav)
        {
            _dexNav = dexNav; _game = dexNav._game;
            _game.Validator.Require(SearchRequirements, "owned DexNav field searches");
            _game.RequireCapability(Capabilities.FieldBoundary);
            _game.Functions.Hook("Overworld_SendKeysToLinkIsRunning", Observe);
            _game.Mod.Resetting += Reset;
        }
        internal DexNavSearchRequest Request(DexNavSelection? selection)
        {
            var request = new DexNavSearchRequest();
            request.QueueCancellation = () => QueueCancel(request);
            lock (_sync) _requests.Add(request);
            _game.RunAtFieldBoundary(context => Open(context, request, selection));
            return request;
        }
        private void QueueCancel(DexNavSearchRequest request) => _game.RunAtFieldBoundary(context =>
        {
            if (request.State != DexNavSearchRequestState.Active) return;
            bool cancelled = Boolean(_game.Functions.Call(context, "ADMG_CancelDexNavSearch").Value);
            Observe(context);
            if (!cancelled && request.State == DexNavSearchRequestState.Active) QueueCancel(request);
        });
        private void Open(GuestContext context, DexNavSearchRequest request, DexNavSelection? selection)
        {
            if (!request.Begin()) { lock (_sync) _requests.Remove(request); return; }
            try
            {
                lock (_sync)
                {
                    if (_active is not null)
                    {
                        request.Update(DexNavSearchRequestState.Rejected, DexNavSearchStartStatus.AlreadySearching);
                        _requests.Remove(request); return;
                    }
                }
                uint result = selection is null
                    ? _game.Functions.Call(context, "ADMG_TryStartRegisteredDexNavSearch").Value
                    : _game.Functions.Call(context, "ADMG_TryStartDexNavSearch", selection.Species, _dexNav.EnvironmentValue(selection.Environment)).Value;
                DexNavSearchStartStatus status = StartStatuses.Single(value => _dexNav.Named("ADMG_DEXNAV_START_" + value.Name) == result).Status;
                if (status == DexNavSearchStartStatus.FieldBusy) { request.Update(DexNavSearchRequestState.Queued, status); _game.RunAtFieldBoundary(next => Open(next, request, selection)); return; }
                if (status != DexNavSearchStartStatus.Started)
                {
                    request.Update(DexNavSearchRequestState.Rejected, status, error: new InvalidOperationException($"Native DexNav search was rejected: {status}."));
                    lock (_sync) _requests.Remove(request);
                    return;
                }
                request.Update(DexNavSearchRequestState.Active, status, _dexNav.SearchSnapshot(context));
                lock (_sync) _active = request;
            }
            catch (Exception error) { request.Update(DexNavSearchRequestState.Faulted, error: error); lock (_sync) _requests.Remove(request); throw; }
        }
        private void Observe(GuestContext context)
        {
            DexNavSearchRequest? request;
            lock (_sync) request = _active;
            if (request is null) return;
            try
            {
                var snapshot = _dexNav.SearchSnapshot(context);
                request.Update(snapshot.IsActive ? DexNavSearchRequestState.Active : snapshot.State == DexNavSearchState.Cancelled ? DexNavSearchRequestState.Cancelled : DexNavSearchRequestState.Finished, snapshot: snapshot);
                if (!snapshot.IsActive) lock (_sync) { _active = null; _requests.Remove(request); }
            }
            catch (Exception error) { request.Update(DexNavSearchRequestState.Faulted, error: error); lock (_sync) { _active = null; _requests.Remove(request); } throw; }
        }
        private void Reset()
        {
            lock (_sync) { foreach (var request in _requests) request.Update(DexNavSearchRequestState.Cancelled); _requests.Clear(); _active = null; }
        }
    }
}
