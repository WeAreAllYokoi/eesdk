
namespace EmeraldExpansion.Sdk;

/// <summary>The VS Seeker's first decision (vs_seeker.c CanUseVsSeeker), or why it could not look.</summary>
public enum VsSeekerUse
{
    /// <summary>
    /// The VS Seeker is still charging: its charge hasn't reached <c>VSSEEKER_RECHARGE_STEPS</c>. The charge counts
    /// steps walked since the last use that found rematches, and a mod can also set it with
    /// <see cref="GameRematches.SetCharge"/>.
    /// </summary>
    NotCharged,

    /// <summary>
    /// It's charged, but there's nobody within reach to fight. A trainer counts only if it's visible and either hasn't
    /// been beaten yet or has a rematch team ready.
    /// </summary>
    NoTrainersInRange,

    /// <summary>It's charged, and at least one trainer within reach could be fought.</summary>
    CanUse,

    /// <summary>The feature isn't switched on: no flag is bound to <c>I_VS_SEEKER_CHARGING</c>.</summary>
    Unavailable,

    /// <summary>A VS Seeker use is already under way.</summary>
    Busy,

    /// <summary>
    /// It couldn't look at all. The game hasn't set up its save blocks yet or has no map events loaded, memory for the
    /// search couldn't be allocated, gathering the map's trainers failed, or the build has <c>FREE_MATCH_CALL</c> set.
    /// </summary>
    Failed
}

/// <summary>One trainer object of the map as the VS Seeker gathers them.</summary>
/// <param name="LocalId">The object's local ID on the current map.</param>
/// <param name="Trainer">The trainer behind the object, as the item gathered it; <c>TRAINER_NONE</c> if it has none.</param>
/// <param name="ObjectEventId">The spawned object, or OBJECT_EVENTS_COUNT when it is not spawned.</param>
/// <param name="Visible">Within the item's reach (7 tiles across, 5 up or down from the player).</param>
/// <param name="Fought">Whether the player has beaten this trainer (<c>HasTrainerBeenFought</c>).</param>
/// <param name="RematchTrainer">The team a rematch would use (GetRematchTrainerIdVSSeeker), 0 for none; for gym leaders their rematch level.</param>
public sealed record VsSeekerTrainer(uint LocalId, uint Trainer, uint ObjectEventId, bool Visible, bool Fought, uint RematchTrainer);

/// <summary>What the VS Seeker would find now: its decision, the steps of charge still missing, and the trainers it looked at.</summary>
public sealed record VsSeekerProbe(VsSeekerUse Use, int StepsRemaining, IReadOnlyList<VsSeekerTrainer> Trainers);

/// <summary>
/// Where a <see cref="VsSeekerRequest"/> is. Once it moves past <see cref="Running"/>, the state doesn't change again.
/// </summary>
public enum VsSeekerRequestState
{
    /// <summary>Waiting for the next idle field boundary. This is the only state in which a request can be cancelled.</summary>
    Queued,

    /// <summary>The item's own task has started and hasn't reached a decision yet.</summary>
    Running,

    /// <summary>The VS Seeker wasn't charged, and the item showed its "not charged" message.</summary>
    NotCharged,

    /// <summary>There was nobody within reach to fight, and the item said so.</summary>
    NoTrainersInRange,

    /// <summary>The item looked, but no visible trainer was either unbeaten or ready for a rematch.</summary>
    NoResponse,

    /// <summary>Nobody was ready for a rematch, though at least one visible trainer hasn't been beaten yet.</summary>
    UnfoughtOnly,

    /// <summary>At least one visible trainer was ready for a rematch and responded.</summary>
    RematchesFound,

    /// <summary>The game wouldn't start the use. <see cref="VsSeekerRequest.Rejection"/> says why.</summary>
    Rejected,

    /// <summary>The item's task reported a failure, or gave no result at all.</summary>
    Failed,

    /// <summary>The request was cancelled while still queued, or the game reset while it was still open.</summary>
    Cancelled
}

/// <summary>A VS Seeker use a mod started. It starts at the next idle field boundary; the item's own task then runs.</summary>
public sealed class VsSeekerRequest
{
    private readonly Lock _sync = new();
    private VsSeekerRequestState _state = VsSeekerRequestState.Queued;
    /// <summary>Where the request is now. It's safe to read from any thread.</summary>
    public VsSeekerRequestState State { get { lock (_sync) return _state; } }
    /// <summary>Why the use could not start (Unavailable, Busy, FieldNotIdle, InvalidLocation).</summary>
    public string? Rejection { get; internal set; }
    /// <summary>Whether the field is back in the player's hands (the item's messages closed, its movements started).</summary>
    public bool Finished { get; internal set; }
    /// <summary>Cancels the request while it's still queued.</summary>
    /// <returns>True if it was queued and is now cancelled; otherwise false.</returns>
    public bool Cancel() { lock (_sync) { if (_state != VsSeekerRequestState.Queued) return false; _state = VsSeekerRequestState.Cancelled; return true; } }
    internal bool Begin() { lock (_sync) { if (_state != VsSeekerRequestState.Queued) return false; _state = VsSeekerRequestState.Running; return true; } }
    internal void Set(VsSeekerRequestState state) { lock (_sync) _state = state; }
}

/// <summary>
/// The VS Seeker for mods, over the game's own Expansion VS Seeker (I_VS_SEEKER_CHARGING, selected with
/// <c>game.Config.Configure("I_VS_SEEKER_CHARGING", 1)</c>): a probe with no side effect of which nearby trainers could be
/// rematched, a use from an idle field that signals the ready trainers exactly as the item does, its charge, the rematch signal and
/// the team a rematch would choose.
/// </summary>
public sealed class GameRematches
{
    private static readonly string[] Probes = ["ADMG_VSSEEKER_PROBE_NOT_CHARGED", "ADMG_VSSEEKER_PROBE_NO_ONE_IN_RANGE", "ADMG_VSSEEKER_PROBE_CAN_USE",
        "ADMG_VSSEEKER_PROBE_UNAVAILABLE", "ADMG_VSSEEKER_PROBE_BUSY", "ADMG_VSSEEKER_PROBE_FAILED"];
    private static readonly string[] Starts = ["ADMG_VSSEEKER_START_STARTED", "ADMG_VSSEEKER_START_UNAVAILABLE", "ADMG_VSSEEKER_START_BUSY",
        "ADMG_VSSEEKER_START_FIELD_NOT_IDLE", "ADMG_VSSEEKER_START_INVALID_LOCATION"];
    private static readonly string[] Results = ["ADMG_VSSEEKER_RESULT_NONE", "ADMG_VSSEEKER_RESULT_PENDING", "ADMG_VSSEEKER_RESULT_NOT_CHARGED",
        "ADMG_VSSEEKER_RESULT_NO_ONE_IN_RANGE", "ADMG_VSSEEKER_RESULT_NO_RESPONSE", "ADMG_VSSEEKER_RESULT_UNFOUGHT_ONLY", "ADMG_VSSEEKER_RESULT_REMATCHES",
        "ADMG_VSSEEKER_RESULT_FAILED"];
    /// <summary>
    /// What the VS Seeker API needs from the build: native functions, fields and constants. They're checked the first
    /// time <see cref="ExpansionGame.Rematches"/> is read, and that read throws if any are missing.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_ProbeVsSeeker(ptr,u32,ptr)->u32", "ADMG_StartVsSeekerUse()->u32", "ADMG_GetVsSeekerResult()->u32", "GetRematchTrainerIdVSSeeker(u32)->u16",
            "MapResetTrainerRematches(u32)->void", "ADMG_GetFeatureBinding(u32)->u32", "FlagGet(u32)->u8"],
        fields: ["ADMG_VsSeekerProbeRow.localId:u32", "ADMG_VsSeekerProbeRow.trainerId:u32", "ADMG_VsSeekerProbeRow.objectEventId:u32",
            "ADMG_VsSeekerProbeRow.visible:u32", "ADMG_VsSeekerProbeRow.fought:u32", "ADMG_VsSeekerProbeRow.rematchTrainerId:u32",
            "SaveBlock1.trainerRematchStepCounter:u16", "SaveBlock1.trainerRematches"],
        constants: ["VSSEEKER_RECHARGE_STEPS", "OBJECT_EVENT_TEMPLATES_COUNT", "ADMG_BINDING_I_VS_SEEKER_CHARGING", .. Probes, .. Starts, .. Results]);

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private List<VsSeekerRequest> _open => _inFlight.Current.Open;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly List<VsSeekerRequest> Open = [];
    }

    internal GameRematches(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "VS Seeker");
        game.Mod.Resetting += () => { lock (_sync) { foreach (var request in _open) request.Set(VsSeekerRequestState.Cancelled); _open.Clear(); } };
    }

    /// <summary>Whether the feature is selected (I_VS_SEEKER_CHARGING has a flag).</summary>
    public bool Enabled(GuestContext context) => Binding(context) != 0;

    /// <summary>Steps of charge since the last use (the low byte of SaveBlock1.trainerRematchStepCounter), at most VSSEEKER_RECHARGE_STEPS.</summary>
    public int Charge(GuestContext context) => (int)(Counter & 0xFF);

    /// <summary>Sets the charge, 0 to VSSEEKER_RECHARGE_STEPS (full); the signal's step count is kept.</summary>
    public void SetCharge(GuestContext context, int steps)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (steps < 0 || steps > Named("VSSEEKER_RECHARGE_STEPS")) throw new ArgumentOutOfRangeException(nameof(steps));
        Counter = (Counter & 0xFF00) | (uint)steps;
    }

    /// <summary>Whether trainers are signalled ready (the I_VS_SEEKER_CHARGING flag the item sets when trainers respond).</summary>
    public bool SignalActive(GuestContext context)
    {
        uint flag = Binding(context);
        return flag != 0 && (_game.Functions.Call(context, "FlagGet", flag).Value & 0xFF) != 0;
    }

    /// <summary>The team a rematch with this trainer would use now (0 for none), as the item chooses it.</summary>
    public uint RematchTrainerFor(GuestContext context, uint trainer) => _game.Functions.Call(context, "GetRematchTrainerIdVSSeeker", trainer).Value & 0xFFFF;

    /// <summary>Ends the signal on the current map, as a map change does (clears the flag, the ready rematches and their movements).</summary>
    public void EndSignal(GuestContext context)
    {
        uint save = Guest.Memory.Read32(_game.Symbols.Address("gSaveBlock1Ptr"));
        _game.Functions.Call(context, "MapResetTrainerRematches", Guest.Memory.Read32(save + (uint)_game.Layout.Struct("SaveBlock1")["location"].Offset));
    }

    /// <summary>What the VS Seeker would find now. Nothing moves, plays, prints or is saved; the RNG is not used.</summary>
    public VsSeekerProbe Probe(GuestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var row = _game.Layout.Descriptor.Struct("ADMG_VsSeekerProbeRow");
        uint capacity = Named("OBJECT_EVENT_TEMPLATES_COUNT");
        // A map's rows are more than a callback may reserve on the game's stack: they go on the native heap for the call
        uint rows = Guest.Machine.NativeMemory.Allocate(checked(row.Size * (int)capacity), $"mod:{_game.Mod.Manifest.Id}", 4);
        uint status;
        var trainers = new List<VsSeekerTrainer>();
        try
        {
            uint count = context.Reserve(4);
            Guest.Memory.Write32(count, 0);
            status = _game.Functions.Call(context, "ADMG_ProbeVsSeeker", rows, capacity, count).Value;
            for (uint i = 0; i < Guest.Memory.Read32(count) && i < capacity; i++)
            {
                uint at = rows + i * (uint)row.Size;
                uint Read(string field) => row.Access(field).ReadUInt(at);
                trainers.Add(new(Read("localId"), Read("trainerId"), Read("objectEventId"), Read("visible") != 0, Read("fought") != 0, Read("rematchTrainerId")));
            }
        }
        finally { Guest.Machine.NativeMemory.Free(rows); }
        var use = (VsSeekerUse)Index(Probes, status, "probe");
        int remaining = use == VsSeekerUse.NotCharged ? (int)Named("VSSEEKER_RECHARGE_STEPS") - Charge(context) : 0;
        return new(use, remaining, trainers.AsReadOnly());
    }

    /// <summary>
    /// Uses the VS Seeker at the next idle field boundary, as the registered key item does: the item's own task shows its response
    /// (emotes, the sound, the "not charged" or "no trainers" messages) and records the ready trainers. The request's state follows
    /// the item's decision; <see cref="VsSeekerRequest.Finished"/> once the field is idle again.
    /// </summary>
    public VsSeekerRequest Use()
    {
        var request = new VsSeekerRequest();
        lock (_sync) _open.Add(request);
        _game.RunAtFieldBoundary(context =>
        {
            if (!request.Begin()) { Remove(request); return; }
            uint started = _game.Functions.Call(context, "ADMG_StartVsSeekerUse").Value;
            if (started != Named(Starts[0]))
            {
                request.Rejection = Starts[Index(Starts, started, "start")]["ADMG_VSSEEKER_START_".Length..];
                request.Set(VsSeekerRequestState.Rejected);
                request.Finished = true;
                Remove(request);
                return;
            }
            _game.RunAtFieldBoundary(c => Follow(c, request));
        });
        return request;
    }

    // The field boundary runs only while the field is idle again, so the item's task has finished when this runs
    private void Follow(GuestContext context, VsSeekerRequest request)
    {
        uint result = _game.Functions.Call(context, "ADMG_GetVsSeekerResult").Value;
        request.Set(Index(Results, result, "result") switch
        {
            2 => VsSeekerRequestState.NotCharged,
            3 => VsSeekerRequestState.NoTrainersInRange,
            4 => VsSeekerRequestState.NoResponse,
            5 => VsSeekerRequestState.UnfoughtOnly,
            6 => VsSeekerRequestState.RematchesFound,
            1 => VsSeekerRequestState.Running,
            _ => VsSeekerRequestState.Failed,
        });
        if (request.State == VsSeekerRequestState.Running) { _game.RunAtFieldBoundary(c => Follow(c, request)); return; }
        request.Finished = true;
        Remove(request);
    }

    private void Remove(VsSeekerRequest request) { lock (_sync) _open.Remove(request); }

    private uint Binding(GuestContext context) => _game.Functions.Call(context, "ADMG_GetFeatureBinding", Named("ADMG_BINDING_I_VS_SEEKER_CHARGING")).Value;

    private uint CounterAddress => Guest.Memory.Read32(_game.Symbols.Address("gSaveBlock1Ptr")) + (uint)_game.Layout.Struct("SaveBlock1")["trainerRematchStepCounter"].Offset;
    private uint Counter { get => Guest.Memory.Read16(CounterAddress); set => Guest.Memory.Write16(CounterAddress, checked((ushort)value)); }

    private int Index(string[] names, uint value, string what)
    {
        for (int i = 0; i < names.Length; i++)
            if (Named(names[i]) == value) return i;
        throw new InvalidDataException($"Unknown VS Seeker {what} {value}.");
    }

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no VS Seeker identity {name}.");
}

public sealed partial class ExpansionGame
{
    private GameRematches? _rematches;
    /// <summary>The VS Seeker and rematches (<see cref="GameRematches"/>).</summary>
    public GameRematches Rematches => CreateOnce(ref _rematches, () => new GameRematches(this));
}
