
namespace EmeraldExpansion.Sdk;

/// <summary>A berry tree's growth stage (the build's <c>BERRY_STAGE_*</c>; trunk and budding appear only with six stages).</summary>
public enum BerryStage
{
    /// <summary>Empty soil.</summary>
    NoBerry,
    /// <summary>Just planted.</summary>
    Planted,
    /// <summary>Sprouted.</summary>
    Sprouted,
    /// <summary>Growing taller.</summary>
    Taller,
    /// <summary>Flowering; the harvest size is decided as it leaves this stage.</summary>
    Flowering,
    /// <summary>Ripe berries ready to pick.</summary>
    Berries,
    /// <summary>Six-stage growth: a trunk between taller and budding.</summary>
    Trunk,
    /// <summary>Six-stage growth: buds before the berries; the harvest size is decided as it leaves this stage.</summary>
    Budding,
}

/// <summary>A berry tree as saved (<c>gSaveBlock1Ptr-&gt;berryTrees[id]</c>), read in place through the measured layout.</summary>
/// <param name="TreeId">The tree (0 to <see cref="GameBerries.TreeCount"/> - 1).</param>
/// <param name="Berry">The planted berry (<c>BERRY_ID_*</c>), or 0.</param>
/// <param name="Stage">Its growth stage.</param>
/// <param name="MinutesUntilNextStage">Minutes until it grows to the next stage (for ripe berries: until they fall).</param>
/// <param name="Yield">Berries it will give (decided as it leaves flowering or budding; with moisture, bonuses add to it).</param>
/// <param name="Moisture">Soil moisture, 0-100 (used with the moisture control).</param>
/// <param name="MulchItem">The mulch item on the soil, or 0.</param>
/// <param name="Weeds">Whether weeds are growing.</param>
/// <param name="Pests">Whether pests are on it.</param>
/// <param name="Watered">The watering record: one bit per watered stage, or with moisture on, bonus points toward the next extra berry.</param>
/// <param name="RegrowthCount">How many times it has regrown after its berries fell (it withers at 10, or 15 with Gooey Mulch).</param>
/// <param name="GrowthPaused">Growth is paused until the player first sees the tree (pre-placed trees).</param>
/// <param name="MutationBerry">The extra berry a mutation adds to the harvest, or 0.</param>
public sealed record BerryTreeState(int TreeId, uint Berry, BerryStage Stage, int MinutesUntilNextStage, int Yield, int Moisture, uint MulchItem,
    bool Weeds, bool Pests, int Watered, int RegrowthCount, bool GrowthPaused, uint MutationBerry);

/// <summary>The outcome of a cultivation action, as the native transaction reported it.</summary>
public enum BerryActionStatus
{
    /// <summary>The action happened.</summary>
    Completed,
    /// <summary>No such tree.</summary>
    InvalidTree,
    /// <summary>Something is already planted there.</summary>
    PlotOccupied,
    /// <summary>The item is not a berry that can be planted.</summary>
    NotABerry,
    /// <summary>The bag does not hold the item.</summary>
    NotInBag,
    /// <summary>Nothing growing to water (empty soil or ripe berries).</summary>
    NotWaterable,
    /// <summary>The bag has no Wailmer Pail.</summary>
    NoWailmerPail,
    /// <summary>With moisture on (and soil not always waterable), the soil must be dry first.</summary>
    SoilNotDry,
    /// <summary>The mulch control is off.</summary>
    MulchDisabled,
    /// <summary>The item given isn't one of the mulches.</summary>
    NotMulch,
    /// <summary>The weeds control is off.</summary>
    WeedsDisabled,
    /// <summary>No weeds are growing.</summary>
    NoWeeds,
    /// <summary>The berries are not ripe.</summary>
    NotRipe,
    /// <summary>The bag cannot hold the berries; nothing was picked.</summary>
    BagFull,
    /// <summary>The bag cannot hold the berries and the mutation berry; nothing was picked.</summary>
    MutationBagFull,
}

/// <summary>
/// A cultivation action's outcome and the tree before and after it. After is null when the tree could not be read again;
/// the action still happened, and the reason is in the mod's log.
/// </summary>
public sealed record BerryActionResult(BerryActionStatus Status, BerryTreeState Before, BerryTreeState? After)
{
    /// <summary>Whether the action happened.</summary>
    public bool Succeeded => Status == BerryActionStatus.Completed;
}

/// <summary>A harvest: what went into the bag (nothing unless it succeeded) and the tree before and after (null as for an action).</summary>
public sealed record BerryHarvestResult(BerryActionStatus Status, uint BerryItem, int Count, uint MutationItem, BerryTreeState Before, BerryTreeState? After)
{
    /// <summary>Whether the berries were picked.</summary>
    public bool Succeeded => Status == BerryActionStatus.Completed;
}

/// <summary>
/// Grow, care for and harvest berry trees through the game's own cultivation transactions. Each action is the
/// same native transaction the tree script and the bag use, so items are taken, berries given, plantings and picks counted and
/// picked trees removed exactly once, whichever way the player or a mod does it. Actions take a context from
/// <see cref="ExpansionGame.RunAtFieldBoundary"/> and need an idle field. Growth runs on the game's own time update
/// (<c>BerryTreeTimeUpdate</c>); the controls are the <c>OW_BERRY_*</c> switches set with <see cref="GameConfig.Configure"/>
/// and the presets below.
/// </summary>
public sealed class GameBerries
{
    private readonly ExpansionGame _game;
    private PestRequests? _pests;

    internal GameBerries(ExpansionGame game) => _game = game;

    /// <summary>The native transactions, the measured tree layout and the result codes the actions use.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_PlantBerryFromBag(u32,u32)->u32", "ADMG_WaterBerryTree(u32)->u32", "ADMG_CanWaterBerryTree(u32)->u32",
            "ADMG_ApplyBerryMulchFromBag(u32,u32)->u32", "ADMG_PullBerryTreeWeeds(u32)->u32", "ADMG_HarvestBerryTree(u32)->u32",
            "ADMG_GetBerryTreeMutation(u32)->u32", "ADMG_GetBerryPestSpecies(u32)->u32"],
        symbols: ["gSaveBlock1Ptr"],
        fields: ["SaveBlock1.berryTrees", "BerryTree.berry", "BerryTree.stage", "BerryTree.minutesUntilNextStage", "BerryTree.berryYield",
            "BerryTree.moistureLevel", "BerryTree.mulch", "BerryTree.weeds", "BerryTree.pests", "BerryTree.watered", "BerryTree.regrowthCount",
            "BerryTree.stopGrowth"],
        constants: ["BERRY_TREES_COUNT", "ITEM_GROWTH_MULCH", "ITEM_CHERI_BERRY",
            "BERRY_STAGE_NO_BERRY", "BERRY_STAGE_PLANTED", "BERRY_STAGE_SPROUTED", "BERRY_STAGE_TALLER", "BERRY_STAGE_FLOWERING",
            "BERRY_STAGE_BERRIES", "BERRY_STAGE_TRUNK", "BERRY_STAGE_BUDDING",
            "ADMG_BERRY_OK", "ADMG_BERRY_HARVESTED_WITH_MUTATION", "ADMG_BERRY_INVALID_TREE", "ADMG_BERRY_PLOT_OCCUPIED", "ADMG_BERRY_NOT_A_BERRY",
            "ADMG_BERRY_NOT_IN_BAG", "ADMG_BERRY_NOT_WATERABLE", "ADMG_BERRY_NO_WAILMER_PAIL", "ADMG_BERRY_SOIL_NOT_DRY", "ADMG_BERRY_MULCH_DISABLED",
            "ADMG_BERRY_NOT_MULCH", "ADMG_BERRY_WEEDS_DISABLED", "ADMG_BERRY_NO_WEEDS", "ADMG_BERRY_NOT_RIPE", "ADMG_BERRY_BAG_FULL",
            "ADMG_BERRY_MUTATION_BAG_FULL"]);

    /// <summary>The native pest-interaction request and its states.</summary>
    public static Requirements PestRequirements { get; } = Requirements.Create(
        functions: ["ADMG_StartBerryPestInteraction(u32)->u32", "ADMG_EndInterruptedBerryPestInteraction()->u32",
            "ADMG_GetBerryPestInteractionState()->u32", "ADMG_GetBerryPestInteractionTree()->u32", "ADMG_GetBerryPestInteractionSpecies()->u32",
            "ADMG_GetBerryPestInteractionOutcome()->u32", "ADMG_ClearBerryPestInteraction()->void"],
        constants: ["ADMG_BERRY_PEST_STARTED", "ADMG_BERRY_PEST_INVALID_TREE", "ADMG_BERRY_PEST_DISABLED", "ADMG_BERRY_PEST_BUSY",
            "ADMG_BERRY_PEST_NOT_FACING", "ADMG_BERRY_PEST_NO_PESTS", "ADMG_BERRY_PEST_NO_SPECIES",
            "ADMG_BERRY_PEST_RUNNING", "ADMG_BERRY_PEST_FINISHED", "ADMG_BERRY_PEST_INTERRUPTED"]);

    /// <summary>How many berry trees the save holds.</summary>
    public int TreeCount => checked((int)_game.Layout.Constant("BERRY_TREES_COUNT"));

    /// <summary>Reads a tree as saved, with the mutation berry its harvest would add. Nothing changes.</summary>
    public BerryTreeState Inspect(GuestContext context, int treeId)
    {
        ArgumentNullException.ThrowIfNull(context);
        _game.Validator.Require(Requirements, "berry tree inspection");
        ArgumentOutOfRangeException.ThrowIfNegative(treeId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(treeId, TreeCount);
        uint tree = TreeAddress(treeId);
        uint Field(string name) => _game.Layout.Access("BerryTree", name).ReadUInt(tree);
        uint mulch = Field("mulch");
        return new BerryTreeState(treeId, Field("berry"), StageOf(Field("stage")), (int)Field("minutesUntilNextStage"), (int)Field("berryYield"),
            (int)Field("moistureLevel"), mulch == 0 ? 0 : Named("ITEM_GROWTH_MULCH") + mulch - 1, Field("weeds") != 0, Field("pests") != 0,
            (int)Field("watered"), (int)Field("regrowthCount"), Field("stopGrowth") != 0,
            _game.Functions.Call(context, "ADMG_GetBerryTreeMutation", (uint)treeId).Value);
    }

    /// <summary>Plants a berry from the bag in empty soil (<c>ADMG_PlantBerryFromBag</c>): one berry leaves the bag and the planting is counted.</summary>
    public BerryActionResult Plant(GuestContext context, int treeId, uint berryItem) =>
        Act(context, treeId, "ADMG_PlantBerryFromBag", (uint)treeId, berryItem);

    /// <summary>Waters a growing plant with the Wailmer Pail (<c>ADMG_WaterBerryTree</c>), under the moisture rules in force.</summary>
    public BerryActionResult Water(GuestContext context, int treeId) => Act(context, treeId, "ADMG_WaterBerryTree", (uint)treeId);

    /// <summary>Whether <see cref="Water"/> would water now, without watering (<c>ADMG_CanWaterBerryTree</c>).</summary>
    public BerryActionStatus CanWater(GuestContext context, int treeId)
    {
        ArgumentNullException.ThrowIfNull(context);
        _game.Validator.Require(Requirements, "berry watering check");
        return StatusOf(_game.Functions.Call(context, "ADMG_CanWaterBerryTree", (uint)treeId).Value);
    }

    /// <summary>Scatters mulch from the bag on empty soil (<c>ADMG_ApplyBerryMulchFromBag</c>); needs the mulch control.</summary>
    public BerryActionResult ApplyMulch(GuestContext context, int treeId, uint mulchItem) =>
        Act(context, treeId, "ADMG_ApplyBerryMulchFromBag", (uint)treeId, mulchItem);

    /// <summary>Pulls weeds (<c>ADMG_PullBerryTreeWeeds</c>), adding the berry's weeding bonus; needs the weeds control.</summary>
    public BerryActionResult PullWeeds(GuestContext context, int treeId) => Act(context, treeId, "ADMG_PullBerryTreeWeeds", (uint)treeId);

    /// <summary>
    /// Picks ripe berries (<c>ADMG_HarvestBerryTree</c>): all of them, and a mutation berry, go into the bag only if they all fit;
    /// then the pick is counted, the tree removed and its map object marked just picked.
    /// </summary>
    public BerryHarvestResult Harvest(GuestContext context, int treeId)
    {
        var before = Inspect(context, treeId);
        RequireIdleField(context);
        uint code = _game.Functions.Call(context, "ADMG_HarvestBerryTree", (uint)treeId).Value;
        var status = StatusOf(code);
        var after = InspectAfter(context, treeId, "harvest");
        if (status != BerryActionStatus.Completed) return new BerryHarvestResult(status, 0, 0, 0, before, after);
        uint mutation = code == Named("ADMG_BERRY_HARVESTED_WITH_MUTATION") ? ItemOf(before.MutationBerry) : 0;
        return new BerryHarvestResult(status, ItemOf(before.Berry), before.Yield, mutation, before, after);
    }

    /// <summary>The Pokémon pests bring to <paramref name="berry"/> (<c>BERRY_ID_*</c>) under the selected color preset, or 0.</summary>
    public uint PestSpecies(GuestContext context, uint berry)
    {
        ArgumentNullException.ThrowIfNull(context);
        _game.Validator.Require(Requirements, "berry pest species");
        return _game.Functions.Call(context, "ADMG_GetBerryPestSpecies", berry).Value;
    }

    /// <summary>
    /// Queues the pest interaction of the tree the player faces: at an idle field, the tree's own pest check runs (the same facing
    /// object the A button resolves) and its wild battle, through the tree script. Completion arrives when the field is idle again.
    /// </summary>
    public BerryPestRequest RequestPestInteraction(int treeId) =>
        _game.CreateOnce(ref _pests, () => new PestRequests(this)).Request(treeId);

    private BerryActionResult Act(GuestContext context, int treeId, string function, params uint[] arguments)
    {
        var before = Inspect(context, treeId);
        RequireIdleField(context);
        var status = StatusOf(_game.Functions.Call(context, function, arguments).Value);
        return new BerryActionResult(status, before, InspectAfter(context, treeId, function));
    }

    // The action is done by now: a failed read must not report it as failed, or a caller could do it twice
    private BerryTreeState? InspectAfter(GuestContext context, int treeId, string action)
    {
        try
        {
            return Inspect(context, treeId);
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException or NotSupportedException or KeyNotFoundException)
        {
            _game.Mod.Log.Warn($"Berry tree {treeId} couldn't be read after {action}, which happened: {e.Message}");
            return null;
        }
    }

    private void RequireIdleField(GuestContext context)
    {
        if (!_game.IsFieldIdle(context))
            throw new InvalidOperationException("Berry cultivation runs at an idle field boundary (ExpansionGame.RunAtFieldBoundary).");
    }

    private uint TreeAddress(int treeId) =>
        _game.Layout.Access("SaveBlock1", "berryTrees").ElementAddress(Guest.Memory.Read32(_game.Symbols.Address("gSaveBlock1Ptr")), treeId);

    private uint ItemOf(uint berry) => berry == 0 ? 0 : Named("ITEM_CHERI_BERRY") + berry - 1;

    private BerryStage StageOf(uint value)
    {
        foreach (var stage in Enum.GetValues<BerryStage>())
            if (Named(StageConstant(stage)) == value) return stage;
        throw new InvalidDataException($"Berry tree stage {value} is not one the build defines.");
    }

    private static string StageConstant(BerryStage stage) => stage switch
    {
        BerryStage.NoBerry => "BERRY_STAGE_NO_BERRY", BerryStage.Planted => "BERRY_STAGE_PLANTED", BerryStage.Sprouted => "BERRY_STAGE_SPROUTED",
        BerryStage.Taller => "BERRY_STAGE_TALLER", BerryStage.Flowering => "BERRY_STAGE_FLOWERING", BerryStage.Berries => "BERRY_STAGE_BERRIES",
        BerryStage.Trunk => "BERRY_STAGE_TRUNK", _ => "BERRY_STAGE_BUDDING",
    };

    private BerryActionStatus StatusOf(uint code)
    {
        foreach (var (name, status) in new (string, BerryActionStatus)[] {
            ("OK", BerryActionStatus.Completed), ("HARVESTED_WITH_MUTATION", BerryActionStatus.Completed),
            ("INVALID_TREE", BerryActionStatus.InvalidTree), ("PLOT_OCCUPIED", BerryActionStatus.PlotOccupied),
            ("NOT_A_BERRY", BerryActionStatus.NotABerry), ("NOT_IN_BAG", BerryActionStatus.NotInBag),
            ("NOT_WATERABLE", BerryActionStatus.NotWaterable), ("NO_WAILMER_PAIL", BerryActionStatus.NoWailmerPail),
            ("SOIL_NOT_DRY", BerryActionStatus.SoilNotDry), ("MULCH_DISABLED", BerryActionStatus.MulchDisabled),
            ("NOT_MULCH", BerryActionStatus.NotMulch), ("WEEDS_DISABLED", BerryActionStatus.WeedsDisabled),
            ("NO_WEEDS", BerryActionStatus.NoWeeds), ("NOT_RIPE", BerryActionStatus.NotRipe),
            ("BAG_FULL", BerryActionStatus.BagFull), ("MUTATION_BAG_FULL", BerryActionStatus.MutationBagFull) })
            if (code == Named("ADMG_BERRY_" + name)) return status;
        throw new InvalidDataException($"The native berry transaction returned unknown result {code}.");
    }

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value)
        ? checked((uint)value) : throw new InvalidDataException($"The build's descriptor has no {name}.");

    private sealed class PestRequests
    {
        private readonly GameBerries _berries;
        private readonly ExpansionGame _game;
        private readonly Lock _sync = new();
        private HashSet<BerryPestRequest> _requests => _inFlight.Current.Requests;
        private ref BerryPestRequest? _active => ref _inFlight.Current.Active;

        // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
        // its reset
        private readonly PerMachine<InFlight> _inFlight = new();

        private sealed class InFlight
        {
            internal readonly HashSet<BerryPestRequest> Requests = [];
            internal BerryPestRequest? Active;
        }

        internal PestRequests(GameBerries berries)
        {
            _berries = berries;
            _game = berries._game;
            _game.Validator.Require(Requirements, "berry pest interaction");
            _game.Validator.Require(PestRequirements, "berry pest interaction");
            _game.RequireCapability(Capabilities.FieldBoundary);
            _game.Mod.Resetting += Reset;
        }

        internal BerryPestRequest Request(int treeId)
        {
            var request = new BerryPestRequest(treeId);
            lock (_sync) _requests.Add(request);
            _game.RunAtFieldBoundary(context => Start(context, request));
            return request;
        }

        private void Start(GuestContext context, BerryPestRequest request)
        {
            if (!request.Begin()) { Remove(request); return; }
            try
            {
                bool busy;
                lock (_sync) busy = _active is not null;
                if (busy)
                {
                    // One of this mod's interactions is still running: the game would answer Busy too
                    request.Finish(BerryPestRequestState.Rejected, BerryPestStartStatus.Busy);
                    Remove(request);
                    return;
                }
                uint code = _game.Functions.Call(context, "ADMG_StartBerryPestInteraction", (uint)request.TreeId).Value;
                var status = StartStatusOf(code);
                if (status != BerryPestStartStatus.Started)
                {
                    request.Finish(BerryPestRequestState.Rejected, status);
                    Remove(request);
                    return;
                }
                lock (_sync) _active = request;
                request.Finish(BerryPestRequestState.Running, status);
                _game.RunAtFieldBoundary(Collect); // the field is idle again only after the script and any battle ended
            }
            catch (Exception error)
            {
                request.Finish(BerryPestRequestState.Faulted, failure: error);
                lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
                throw;
            }
        }

        private void Collect(GuestContext context)
        {
            BerryPestRequest? request;
            lock (_sync) request = _active;
            if (request is null) return;
            try
            {
                uint Call(string name) => _game.Functions.Call(context, name).Value;
                bool interrupted = Call("ADMG_GetBerryPestInteractionState") == _berries.Named("ADMG_BERRY_PEST_RUNNING")
                    && Call("ADMG_EndInterruptedBerryPestInteraction") != 0;
                uint state = Call("ADMG_GetBerryPestInteractionState");
                if (state != _berries.Named("ADMG_BERRY_PEST_FINISHED") && state != _berries.Named("ADMG_BERRY_PEST_INTERRUPTED"))
                    throw new InvalidDataException($"The native pest interaction ended in state {state}.");
                uint species = Call("ADMG_GetBerryPestInteractionSpecies"), outcome = Call("ADMG_GetBerryPestInteractionOutcome");
                _game.Functions.Call(context, "ADMG_ClearBerryPestInteraction");
                request.Complete(species == 0 ? null : species, species == 0 ? null : outcome, OutcomeName(outcome, species), interrupted);
            }
            catch (Exception error)
            {
                request.Finish(BerryPestRequestState.Faulted, failure: error);
                // Don't leave the native interaction running, or every later start is Busy until a reset.
                try
                {
                    _game.Functions.Call(context, "ADMG_EndInterruptedBerryPestInteraction");
                    _game.Functions.Call(context, "ADMG_ClearBerryPestInteraction");
                }
                catch (Exception) { /* The first error is the one reported; one from this cleanup is not. */ }
                throw;
            }
            finally { lock (_sync) { _active = null; _requests.Remove(request); } }
        }

        private string? OutcomeName(uint outcome, uint species)
        {
            if (species == 0) return null;
            foreach (string name in new[] { "B_OUTCOME_WON", "B_OUTCOME_LOST", "B_OUTCOME_DREW", "B_OUTCOME_RAN", "B_OUTCOME_PLAYER_TELEPORTED",
                "B_OUTCOME_MON_FLED", "B_OUTCOME_CAUGHT", "B_OUTCOME_NO_SAFARI_BALLS", "B_OUTCOME_FORFEITED", "B_OUTCOME_MON_TELEPORTED" })
                if (_game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value == outcome) return name;
            return null;
        }

        private BerryPestStartStatus StartStatusOf(uint code)
        {
            foreach (var (name, status) in new (string, BerryPestStartStatus)[] {
                ("STARTED", BerryPestStartStatus.Started), ("INVALID_TREE", BerryPestStartStatus.InvalidTree),
                ("DISABLED", BerryPestStartStatus.Disabled), ("BUSY", BerryPestStartStatus.Busy),
                ("NOT_FACING", BerryPestStartStatus.NotFacing), ("NO_PESTS", BerryPestStartStatus.NoPests),
                ("NO_SPECIES", BerryPestStartStatus.NoSpecies) })
                if (code == _berries.Named("ADMG_BERRY_PEST_" + name)) return status;
            throw new InvalidDataException($"The native pest interaction returned unknown start status {code}.");
        }

        private void Remove(BerryPestRequest request) { lock (_sync) _requests.Remove(request); }

        private void Reset()
        {
            lock (_sync) { foreach (var request in _requests) request.Finish(BerryPestRequestState.Cancelled); _requests.Clear(); _active = null; }
        }
    }
}

/// <summary>Where a pest-interaction request is.</summary>
public enum BerryPestRequestState
{
    /// <summary>Waiting for an idle field.</summary>
    Queued,
    /// <summary>Being started.</summary>
    Starting,
    /// <summary>The tree's pest script (and battle) is running.</summary>
    Running,
    /// <summary>The interaction ended; see the outcome.</summary>
    Completed,
    /// <summary>The native start refused it; see <see cref="BerryPestRequest.StartStatus"/>.</summary>
    Rejected,
    /// <summary>Cancelled while queued, or discarded on mod reset.</summary>
    Cancelled,
    /// <summary>A native or API-contract failure.</summary>
    Faulted,
}

/// <summary>The native start's answer.</summary>
public enum BerryPestStartStatus
{
    /// <summary>The tree's pest check is running.</summary>
    Started,
    /// <summary>No such tree.</summary>
    InvalidTree,
    /// <summary>The pests control is off.</summary>
    Disabled,
    /// <summary>Another pest interaction is running.</summary>
    Busy,
    /// <summary>The player is not facing that tree.</summary>
    NotFacing,
    /// <summary>The tree has no pests.</summary>
    NoPests,
    /// <summary>No Pokémon matches the berry's color (its family is not in this build).</summary>
    NoSpecies,
}

/// <summary>One pest interaction a mod asked for, and what actually happened.</summary>
public sealed class BerryPestRequest
{
    private readonly Lock _sync = new();
    private BerryPestRequestState _state = BerryPestRequestState.Queued;
    private BerryPestStartStatus? _startStatus;
    private uint? _species, _outcome;
    private string? _outcomeName;
    private bool _interrupted;
    private Exception? _failure;

    internal BerryPestRequest(int treeId) => TreeId = treeId;

    /// <summary>The ID of the berry tree the request is for.</summary>
    public int TreeId { get; }
    /// <summary>Where the request is.</summary>
    public BerryPestRequestState State { get { lock (_sync) return _state; } }
    /// <summary>The native start's answer, once it ran.</summary>
    public BerryPestStartStatus? StartStatus { get { lock (_sync) return _startStatus; } }
    /// <summary>The Pokémon that appeared, or null when none did.</summary>
    public uint? Species { get { lock (_sync) return _species; } }
    /// <summary>The battle's <c>gBattleOutcome</c>, or null without a battle.</summary>
    public uint? BattleOutcome { get { lock (_sync) return _outcome; } }
    /// <summary>The outcome's <c>B_OUTCOME_*</c> name, when the build defines it.</summary>
    public string? BattleOutcomeName { get { lock (_sync) return _outcomeName; } }
    /// <summary>The script did not reach its end (the player whited out); the battle outcome is still reported.</summary>
    public bool Interrupted { get { lock (_sync) return _interrupted; } }
    /// <summary>Why it faulted.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }

    /// <summary>Only a queued request can be cancelled; a running interaction ends through the game.</summary>
    public bool Cancel()
    {
        lock (_sync) { if (_state != BerryPestRequestState.Queued) return false; _state = BerryPestRequestState.Cancelled; return true; }
    }

    internal bool Begin()
    {
        lock (_sync) { if (_state != BerryPestRequestState.Queued) return false; _state = BerryPestRequestState.Starting; return true; }
    }

    internal void Finish(BerryPestRequestState state, BerryPestStartStatus? status = null, Exception? failure = null)
    {
        lock (_sync) { _state = state; if (status.HasValue) _startStatus = status; _failure = failure; }
    }

    internal void Complete(uint? species, uint? outcome, string? outcomeName, bool interrupted)
    {
        lock (_sync) { _state = BerryPestRequestState.Completed; _species = species; _outcome = outcome; _outcomeName = outcomeName; _interrupted = interrupted; }
    }
}

public sealed partial class ExpansionGame
{
    private GameBerries? _berries;

    /// <summary>Berry cultivation through the game's own transactions.</summary>
    public GameBerries Berries => CreateOnce(ref _berries, () => new GameBerries(this));
}
