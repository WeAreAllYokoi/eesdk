
namespace EmeraldExpansion.Sdk;

/// <summary>Whether a battler can Mega Evolve now, or the first native rule that stops it (in <c>CanMegaEvolve</c>'s order).</summary>
public enum MegaEvolutionStatus
{
    /// <summary>The native rules allow it (<c>CanActivateGimmick(battler, GIMMICK_MEGA)</c>).</summary>
    Eligible,

    /// <summary>No battle is running (<c>gMain.inBattle</c> is clear or the battle has no <c>gBattleStruct</c>).</summary>
    NotInBattle,

    /// <summary>The battler index is not one of this battle's battlers (<c>gBattlersCount</c>).</summary>
    InvalidBattler,

    /// <summary>The battler's slot is absent or its Pokémon has fainted.</summary>
    BattlerNotActive,

    /// <summary>Link battles and recorded battles take their choices from another machine or a record; requests are refused there.</summary>
    UnsupportedBattle,

    /// <summary>The player's battler needs the Mega Ring in the bag.</summary>
    MissingKeyItem,

    /// <summary>The battler's trainer has already Mega Evolved this battle, or its partner from the same trainer is about to.</summary>
    AlreadyUsedByTrainer,

    /// <summary>The battler already has a gimmick active (it is Mega Evolved, Dynamaxed, Terastallized...).</summary>
    OtherGimmickActive,

    /// <summary>The species has no Mega form for its held item (no matching Mega Stone) or known moves.</summary>
    NoMegaForm,

    /// <summary>Another native rule stops it now: held by Sky Drop, holding a Z-Crystal, or not this turn's usable gimmick.</summary>
    BlockedByBattleState,

    /// <summary>A request for this battler is already open (from this mod or another).</summary>
    AlreadyRequested,
    /// <summary>The chosen move slot has no compatible Z-Move or usable PP.</summary>
    NoCompatibleMove,
    /// <summary>The Pokémon has no eligible Gigantamax form/factor.</summary>
    NoGigantamaxForm,
}

/// <summary>A battler's Mega Evolution eligibility as the native rules decide it now.</summary>
/// <param name="Battler">The battler (0-3).</param>
/// <param name="Status">Eligible, or the first rule that stops it.</param>
/// <param name="Species">Its species now, or 0 when there is no active battler.</param>
/// <param name="TargetSpecies">The species its Mega Evolution leads to (Mega Stone first, then a move such as Dragon Ascent), or <paramref name="Species"/> when it has none.</param>
public sealed record MegaEvolutionEligibility(int Battler, MegaEvolutionStatus Status, uint Species, uint TargetSpecies)
{
    /// <summary>Whether the battler can Mega Evolve now.</summary>
    public bool IsEligible => Status == MegaEvolutionStatus.Eligible;
}

/// <summary>Where a Mega Evolution request is in the battle's own workflow.</summary>
public enum MegaRequestState
{
    /// <summary>Accepted; the battler has not chosen its move yet. Queued is not completed.</summary>
    Pending,

    /// <summary>Joined to the battler's move choice (<c>RET_GIMMICK</c>), which the battle recorded; it activates before moves this turn.</summary>
    Submitted,

    /// <summary>The battle Mega Evolved the battler (<c>ActivateMegaEvolution</c> ran); <see cref="MegaEvolutionRequest.ResultSpecies"/> is its new species.</summary>
    Completed,

    /// <summary>The native rules refused it; <see cref="MegaEvolutionRequest.Reason"/> says why.</summary>
    Refused,

    /// <summary>It ended without activating: withdrawn, the turn passed or the battle ended; <see cref="MegaEvolutionRequest.Reason"/> says why.</summary>
    Cancelled,
}

/// <summary>Why a request was cancelled.</summary>
public enum MegaRequestCancellation
{
    /// <summary>Not cancelled.</summary>
    None,

    /// <summary>The mod withdrew it before the battler chose its move.</summary>
    Withdrawn,

    /// <summary>The battler chose no move this turn (switched, used an item, ran, or its move was forced).</summary>
    NotSelected,

    /// <summary>The battle did not activate it (the battler could not move, fainted, or its partner cancelled the choice).</summary>
    NotActivated,

    /// <summary>The battle ended before the request activated.</summary>
    BattleEnded,
}

/// <summary>
/// One request to Mega Evolve a battler, from <see cref="GameMegaEvolution.Request"/>. It covers the battler's move choice in the
/// turn being selected, or in the next turn when no selection is running. Read its state from any callback; it changes only on
/// the game thread.
/// </summary>
public sealed class MegaEvolutionRequest
{
    internal MegaEvolutionRequest(GameMegaEvolution owner, int battler, bool armed, BattleGimmick gimmick = BattleGimmick.MegaEvolution, int moveSlot = 0)
    {
        Owner = owner;
        Battler = battler;
        Armed = armed;
        Gimmick = gimmick;
        MoveSlot = moveSlot;
    }

    /// <summary>The battler (0-3).</summary>
    public int Battler { get; }

    /// <summary>Where the request is.</summary>
    public MegaRequestState State { get; internal set; }

    /// <summary>For <see cref="MegaRequestState.Refused"/>, the rule that refused it; otherwise <see cref="MegaEvolutionStatus.Eligible"/>.</summary>
    public MegaEvolutionStatus Reason { get; internal set; }

    /// <summary>For <see cref="MegaRequestState.Cancelled"/>, why.</summary>
    public MegaRequestCancellation Cancellation { get; internal set; }

    /// <summary>For <see cref="MegaRequestState.Completed"/>, the battler's species after Mega Evolving; otherwise 0.</summary>
    public uint ResultSpecies { get; internal set; }

    /// <summary>Whether the request is still open (pending or submitted).</summary>
    public bool IsOpen => State is MegaRequestState.Pending or MegaRequestState.Submitted;

    internal GameMegaEvolution Owner { get; }
    internal BattleGimmick Gimmick { get; }
    internal int MoveSlot { get; }
    internal uint ResultMove { get; set; }
    internal uint ResultType { get; set; }

    // Set once the request covers a running selection; a turn boundary then ends it if it has not activated.
    internal bool Armed { get; set; }

    /// <summary>Withdraws a pending request. A submitted one belongs to the battle's choice and cannot be withdrawn.</summary>
    /// <returns>True when it was pending and is now cancelled.</returns>
    public bool Cancel() => Owner.Withdraw(this);
}

/// <summary>
/// Mega Evolution through the battle's own workflow. <see cref="Query"/> asks the native rules
/// (<c>CanActivateGimmick</c>, <c>CanMegaEvolve</c>). <see cref="Request"/> joins the request to the battler's move choice the way
/// the player's trigger does: the move choice returned to the battle engine carries <c>RET_GIMMICK</c>, the engine records it and
/// marks the battler, and <c>TryActivateGimmick</c> runs <c>ActivateMegaEvolution</c> and its battle script before moves. The
/// result arrives in the <see cref="MegaEvolutionRequest"/>.
/// <para>
/// Call these from a callback the battle runs (a behaviour provider, <see cref="SelectionStarted"/>, or a hook on a battle
/// function); a field boundary is not one. Only calls that go through the named functions reach the request.
/// </para>
/// </summary>
public sealed class GameMegaEvolution
{
    private static readonly object s_sync = new();
    // The open requests by battler, in each game's own battle
    private static MegaEvolutionRequest?[] s_open => s_battles.Current.Open;
    private static readonly PerMachine<Battle> s_battles = new();

    private sealed class Battle
    {
        internal readonly MegaEvolutionRequest?[] Open = new MegaEvolutionRequest?[4];
    }

    private readonly ExpansionGame _game;
    private bool _installed;

    // Whether this mod's selection handlers are running, in the battle of the game that raised them
    private ref bool _raisingSelection => ref _selection.Current.Raising;
    private readonly PerMachine<Selection> _selection = new();

    private sealed class Selection
    {
        internal bool Raising;
    }

    private bool _observingPrimal;
    private Action<GuestContext>? _selectionStarted;

    internal GameMegaEvolution(ExpansionGame game)
    {
        _game = game;
        game.Mod.Resetting += ResetOwnedRequests;
    }

    /// <summary>The native functions, globals and constants the queries and requests use.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["CanActivateGimmick", "HasTrainerUsedGimmick", "GetActiveGimmick", "GetBattleFormChangeTargetSpecies", "GetBattlerAbility",
            "CheckBagHasItem", "AssignUsableGimmicks", "TryActivateGimmick", "BtlController_EmitTwoReturnValues", "FreeBattleResources",
            "HandleTurnActionSelectionState", "SetFinalChosenTarget", "SetAIUsingGimmick"],
        symbols: ["gMain", "gBattleStruct", "gBattleMons", "gBattlersCount", "gBattleTypeFlags", "gBattlerPositions", "gAbsentBattlerFlags",
            "gBattleMainFunc", "gChosenActionByBattler", "gAiBattleData"],
        fields: ["BattlePokemon.species:u32", "BattlePokemon.hp:u16", "BattleGimmickData.usableGimmick:u8[]", "BattleGimmickData.toActivate:u8",
            "AiBattleData.chosenMoveIndex:u8[]", "Main.inBattle", "BattleStruct.gimmick"],
        constants: ["GIMMICK_NONE", "GIMMICK_MEGA", "B_COMM_TO_ENGINE", "B_ACTION_USE_MOVE", "B_ACTION_EXEC_SCRIPT", "RET_GIMMICK",
            "FORM_CHANGE_BATTLE_MEGA_EVOLUTION_ITEM", "FORM_CHANGE_BATTLE_MEGA_EVOLUTION_MOVE", "BATTLE_TYPE_LINK", "BATTLE_TYPE_MULTI",
            "BATTLE_TYPE_RECORDED", "USE_GIMMICK", "B_POSITION_PLAYER_LEFT", "B_POSITION_PLAYER_RIGHT", "ITEM_MEGA_RING"]);

    /// <summary>
    /// Raised each turn once the battle has decided which gimmick each battler may use (<c>AssignUsableGimmicks</c> returned)
    /// and before any battler chooses: the place to <see cref="Query"/> and <see cref="Request"/> for this turn.
    /// </summary>
    public event Action<GuestContext>? SelectionStarted
    {
        add
        {
            if (value is null) return;
            Install();
            lock (s_sync) _selectionStarted += value;
        }
        remove
        {
            lock (s_sync) _selectionStarted -= value;
        }
    }

    /// <summary>Asks the native rules whether <paramref name="battler"/> can Mega Evolve now. Nothing changes.</summary>
    public MegaEvolutionEligibility Query(GuestContext context, int battler) => QueryCore(context, battler, BattleGimmick.MegaEvolution, 0);

    internal MegaEvolutionEligibility QueryCore(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot)
    {
        ValidateKind(gimmick, moveSlot);
        RequireKind(gimmick);
        ArgumentNullException.ThrowIfNull(context);
        _game.Validator.Require(Requirements, "Mega Evolution query");
        var status = Diagnose(context, battler, gimmick, moveSlot);
        if (status is MegaEvolutionStatus.NotInBattle or MegaEvolutionStatus.InvalidBattler or MegaEvolutionStatus.BattlerNotActive)
            return new MegaEvolutionEligibility(battler, status, 0, 0);
        uint species = Species(battler);
        return new MegaEvolutionEligibility(battler, status, species, TargetSpecies(context, battler, species, gimmick));
    }

    /// <summary>
    /// Asks the battle to Mega Evolve <paramref name="battler"/> with its next move choice. A request the rules refuse now comes
    /// back <see cref="MegaRequestState.Refused"/> with the reason; otherwise it is <see cref="MegaRequestState.Pending"/> and
    /// the rules are checked again when the battler chooses its move.
    /// </summary>
    public MegaEvolutionRequest Request(GuestContext context, int battler) => RequestCore(context, battler, BattleGimmick.MegaEvolution, 0);

    internal MegaEvolutionRequest RequestCore(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot)
    {
        ValidateKind(gimmick, moveSlot);
        RequireKind(gimmick);
        ArgumentNullException.ThrowIfNull(context);
        _game.Validator.Require(Requirements, "Mega Evolution request");
        Install();
        var request = new MegaEvolutionRequest(this, battler, armed: _raisingSelection || InSelection(), gimmick, moveSlot);
        var status = Diagnose(context, battler, gimmick, moveSlot);
        if (status == MegaEvolutionStatus.Eligible && (BattleTypeFlags() & (Constant("BATTLE_TYPE_LINK") | Constant("BATTLE_TYPE_RECORDED"))) != 0)
            status = MegaEvolutionStatus.UnsupportedBattle;
        lock (s_sync)
        {
            if (status == MegaEvolutionStatus.Eligible && s_open[battler] is { IsOpen: true })
                status = MegaEvolutionStatus.AlreadyRequested;
            if (status != MegaEvolutionStatus.Eligible)
            {
                request.State = MegaRequestState.Refused;
                request.Reason = status;
                return request;
            }

            s_open[battler] = request;
        }

        return request;
    }

    internal bool Withdraw(MegaEvolutionRequest request)
    {
        lock (s_sync)
        {
            if (request.State != MegaRequestState.Pending) return false;
            Close(request, MegaRequestState.Cancelled, MegaRequestCancellation.Withdrawn);
            return true;
        }
    }

    private void Install()
    {
        lock (s_sync)
        {
            if (_installed) return;
            _game.Validator.Require(Requirements, "Mega Evolution request");
            _game.Functions.Wrap("AssignUsableGimmicks", OnAssignUsableGimmicks);
            _game.Functions.Wrap("BtlController_EmitTwoReturnValues", OnEmitTwoReturnValues);
            _game.Functions.Wrap("SetFinalChosenTarget", OnSetFinalChosenTarget);
            _game.Functions.Wrap("TryActivateGimmick", OnTryActivateGimmick);
            _game.Functions.Wrap("FreeBattleResources", OnFreeBattleResources);
            if (_game.Functions.Exists("TryPrimalReversion"))
            {
                _game.Functions.Wrap("TryPrimalReversion", OnPrimalReversion);
                _observingPrimal = true;
            }
            _installed = true;
        }
    }

    // A turn's selection starts: requests that covered the last selection and did not activate end; the rest now cover this one.
    private void OnAssignUsableGimmicks(GuestContext context, Action next)
    {
        next();
        lock (s_sync)
        {
            foreach (var request in Owned())
            {
                if (request.Gimmick == BattleGimmick.PrimalReversion) continue;
                if (!request.Armed)
                    request.Armed = true;
                else
                    Close(request, MegaRequestState.Cancelled,
                        request.State == MegaRequestState.Submitted ? MegaRequestCancellation.NotActivated : MegaRequestCancellation.NotSelected);
            }
        }

        if (_selectionStarted is { } handlers)
        {
            _raisingSelection = true;
            try { handlers(context); }
            finally { _raisingSelection = false; }
        }
    }

    // BtlController_EmitTwoReturnValues(battler, bufferId, ret8, ret32): a move choice to the engine carries RET_GIMMICK in ret32.
    private void OnEmitTwoReturnValues(GuestContext context, Action next)
    {
        int battler = (int)context.Argument(0);
        MegaEvolutionRequest? request;
        lock (s_sync) request = (uint)battler < s_open.Length ? s_open[battler] : null;
        if (request is { IsOpen: true, Armed: true } && request.Gimmick != BattleGimmick.PrimalReversion && request.Owner == this && IsMoveChoice(context, battler))
        {
            var registers = context.Registers;
            uint gimmickBit = (uint)Constant("RET_GIMMICK");
            if ((registers.R3 & gimmickBit) == 0)
            {
                var status = CheckJoin(context, battler, request, registers.R3 & 0xFF);
                if (status != MegaEvolutionStatus.Eligible)
                {
                    lock (s_sync) Refuse(request, status);
                    next();
                    return;
                }

                registers.R3 |= gimmickBit;
            }

            if (request.Gimmick == BattleGimmick.ZMove) request.ResultMove = ZMove(context, battler, request.MoveSlot);
            lock (s_sync) request.State = MegaRequestState.Submitted;
        }

        next();
    }

    // SetFinalChosenTarget(battler, checkPartner) submits an AI-chosen move: an opponent with trainer, Safari, roamer or smart
    // wild AI, and the player's partner. Build 41 inlines BtlController_EmitTwoReturnValues into it, so the request joins here,
    // the way the AI joins its own gimmick: with the battler's gAiBattleData->aiUsingGimmick bit set (SetAIUsingGimmick), the
    // function marks the battler to activate and sends RET_GIMMICK with the move it chose.
    private void OnSetFinalChosenTarget(GuestContext context, Action next)
    {
        int battler = (int)context.Argument(0);
        MegaEvolutionRequest? request;
        lock (s_sync) request = (uint)battler < s_open.Length ? s_open[battler] : null;
        if (request is not { State: MegaRequestState.Pending, Armed: true } || request.Gimmick == BattleGimmick.PrimalReversion || request.Owner != this
            || !InSelection() || Guest.Memory.Read8(Address("gChosenActionByBattler") + (uint)battler) != Constant("B_ACTION_USE_MOVE"))
        {
            next();
            return;
        }

        uint aiData = Guest.Memory.Read32(Address("gAiBattleData"));
        uint chosenSlot = aiData == 0 ? 0xFF : _game.Layout.Access("AiBattleData", "chosenMoveIndex").ReadElement(aiData, battler);
        var status = CheckJoin(context, battler, request, chosenSlot);
        if (status == MegaEvolutionStatus.Eligible)
            _game.Functions.Call(context, "SetAIUsingGimmick", (uint)battler, (uint)Constant("USE_GIMMICK"));
        next();
        // The function sends RET_GIMMICK only when it marks the battler in gBattleStruct->gimmick.toActivate
        bool marked = ((ToActivate() >> battler) & 1) != 0 && UsableGimmick(battler) == GimmickId(request.Gimmick);
        if (status == MegaEvolutionStatus.Eligible && !marked)
            status = MegaEvolutionStatus.BlockedByBattleState;
        if (status != MegaEvolutionStatus.Eligible)
        {
            lock (s_sync) Refuse(request, status);
            return;
        }

        if (request.Gimmick == BattleGimmick.ZMove) request.ResultMove = ZMove(context, battler, request.MoveSlot);
        lock (s_sync) request.State = MegaRequestState.Submitted;
    }

    // The rules again at the move choice: still eligible, a Z-Move on the slot the battler chose, and the mechanic is the
    // battler's usable one this turn (ADMG_SelectBattleGimmick switches it; Mega Evolution cannot be switched).
    private MegaEvolutionStatus CheckJoin(GuestContext context, int battler, MegaEvolutionRequest request, uint chosenSlot)
    {
        var status = Diagnose(context, battler, request.Gimmick, request.MoveSlot);
        if (status == MegaEvolutionStatus.Eligible && request.Gimmick == BattleGimmick.ZMove && chosenSlot != request.MoveSlot)
            status = MegaEvolutionStatus.NoCompatibleMove;
        if (status == MegaEvolutionStatus.Eligible && UsableGimmick(battler) != GimmickId(request.Gimmick)
            && (request.Gimmick == BattleGimmick.MegaEvolution
                || _game.Functions.Call(context, "ADMG_SelectBattleGimmick", (uint)battler, (uint)GimmickId(request.Gimmick)).Value == 0))
            status = MegaEvolutionStatus.BlockedByBattleState;
        return status;
    }

    // TryActivateGimmick(battler) runs the battler's gimmick (ActivateMegaEvolution) unless a trainer slide plays first.
    private void OnTryActivateGimmick(GuestContext context, Action next)
    {
        int battler = (int)context.Argument(0);
        next();
        MegaEvolutionRequest? request;
        lock (s_sync) request = (uint)battler < s_open.Length ? s_open[battler] : null;
        if (request is not { State: MegaRequestState.Submitted } || request.Owner != this) return;
        if (_game.Functions.Call(context, "GetActiveGimmick", (uint)battler).Value != GimmickId(request.Gimmick)) return;
        if (request.Gimmick == BattleGimmick.Gigantamax && _game.Functions.Call(context, "IsGigantamaxed", (uint)battler).Value == 0) return;
        if (request.Gimmick == BattleGimmick.Terastallization)
            request.ResultType = _game.Functions.Call(context, "GetBattlerTeraType", (uint)battler).Value;
        lock (s_sync)
        {
            request.ResultSpecies = Species(battler);
            Close(request, MegaRequestState.Completed, MegaRequestCancellation.None);
        }
    }

    private void OnFreeBattleResources(GuestContext context, Action next)
    {
        lock (s_sync)
        {
            foreach (var request in Owned()) Close(request, MegaRequestState.Cancelled, MegaRequestCancellation.BattleEnded);
        }

        next();
    }

    private void OnPrimalReversion(GuestContext context, Action next)
    {
        int battler = (int)context.Argument(0);
        uint before = (uint)battler < 4 ? Species(battler) : 0;
        next();
        MegaEvolutionRequest? request;
        lock (s_sync) request = (uint)battler < s_open.Length ? s_open[battler] : null;
        if (request is not { State: MegaRequestState.Pending, Gimmick: BattleGimmick.PrimalReversion } || request.Owner != this) return;
        lock (s_sync)
        {
            if (context.Result != 0 && Species(battler) != before)
            {
                request.ResultSpecies = Species(battler);
                Close(request, MegaRequestState.Completed, MegaRequestCancellation.None);
            }
            else Refuse(request, MegaEvolutionStatus.NoMegaForm);
        }
    }

    private static void ValidateKind(BattleGimmick gimmick, int moveSlot)
    {
        if (!Enum.IsDefined(gimmick)) throw new ArgumentOutOfRangeException(nameof(gimmick));
        if ((uint)moveSlot >= 4) throw new ArgumentOutOfRangeException(nameof(moveSlot));
    }

    private long GimmickId(BattleGimmick gimmick) => Constant(gimmick switch
    {
        BattleGimmick.MegaEvolution => "GIMMICK_MEGA",
        BattleGimmick.UltraBurst => "GIMMICK_ULTRA_BURST",
        BattleGimmick.ZMove => "GIMMICK_Z_MOVE",
        BattleGimmick.Dynamax or BattleGimmick.Gigantamax => "GIMMICK_DYNAMAX",
        BattleGimmick.Terastallization => "GIMMICK_TERA",
        _ => throw new ArgumentOutOfRangeException(nameof(gimmick)),
    });

    private void RequireKind(BattleGimmick gimmick)
    {
        if (gimmick == BattleGimmick.MegaEvolution) return;
        _game.Validator.Require(GameBattleGimmicks.RequirementsFor(gimmick), gimmick + " native battle workflow");
        if (_installed && gimmick == BattleGimmick.PrimalReversion && !_observingPrimal)
            throw new InvalidOperationException("This battle session did not install the native Primal Reversion observer.");
    }

    internal uint ZMove(GuestContext context, int battler, int moveSlot)
    {
        uint move = _game.Layout.Access("BattlePokemon", "moves").ReadElement(BattlerAddress(battler), moveSlot);
        return _game.Functions.Call(context, "GetUsableZMove", (uint)battler, move).Value;
    }

    private IEnumerable<MegaEvolutionRequest> Owned() =>
        s_open.Where(r => r is { IsOpen: true } && r.Owner == this).Cast<MegaEvolutionRequest>().ToList();

    private void ResetOwnedRequests()
    {
        lock (s_sync)
        {
            // The wraps and the SelectionStarted handlers stay: mods don't load again, and wrapping again would run every hook twice
            foreach (var request in Owned()) Close(request, MegaRequestState.Cancelled, MegaRequestCancellation.BattleEnded);
        }
    }

    private static void Close(MegaEvolutionRequest request, MegaRequestState state, MegaRequestCancellation cancellation)
    {
        request.State = state;
        request.Cancellation = cancellation;
        if (ReferenceEquals(s_open[request.Battler], request)) s_open[request.Battler] = null;
    }

    private static void Refuse(MegaEvolutionRequest request, MegaEvolutionStatus status)
    {
        request.Reason = status;
        Close(request, MegaRequestState.Refused, MegaRequestCancellation.None);
    }

    // The move choice of a battler choosing this turn: the engine reads RET_GIMMICK from it in HandleTurnActionSelectionState.
    private bool IsMoveChoice(GuestContext context, int battler) =>
        context.Argument(1) == Constant("B_COMM_TO_ENGINE")
        && (context.Argument(2) & 0xFF) == Constant("B_ACTION_EXEC_SCRIPT")
        && (context.Argument(3) & 0xFF) != 0xFF // a cancelled move menu
        && InSelection()
        && Guest.Memory.Read8(Address("gChosenActionByBattler") + (uint)battler) == Constant("B_ACTION_USE_MOVE");

    private bool InSelection() =>
        (Guest.Memory.Read32(Address("gBattleMainFunc")) & ~1u) == (Address("HandleTurnActionSelectionState") & ~1u);

    // The native verdict first; when it refuses, the reason is the first of CanMegaEvolve's checks that fails.
    private MegaEvolutionStatus Diagnose(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot)
    {
        if (_game.Layout.Access("Main", "inBattle").ReadUInt(Address("gMain")) == 0 || Guest.Memory.Read32(Address("gBattleStruct")) == 0)
            return MegaEvolutionStatus.NotInBattle;
        if (battler < 0 || battler >= Guest.Memory.Read8(Address("gBattlersCount")))
            return MegaEvolutionStatus.InvalidBattler;
        if ((Guest.Memory.Read8(Address("gAbsentBattlerFlags")) & (1 << battler)) != 0
            || _game.Layout.Access("BattlePokemon", "hp").ReadUInt(BattlerAddress(battler)) == 0)
            return MegaEvolutionStatus.BattlerNotActive;

        uint Call(string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
        if (gimmick == BattleGimmick.PrimalReversion)
            return Call("ADMG_CanPrimalRevert", (uint)battler) != 0
                ? MegaEvolutionStatus.Eligible : MegaEvolutionStatus.NoMegaForm;
        uint nativeGimmick = (uint)GimmickId(gimmick);
        if (Call("CanActivateGimmick", (uint)battler, nativeGimmick) != 0)
        {
            if (gimmick == BattleGimmick.ZMove && (ZMove(context, battler, moveSlot) == 0
                || _game.Layout.Access("BattlePokemon", "pp").ReadElement(BattlerAddress(battler), moveSlot) == 0))
                return MegaEvolutionStatus.NoCompatibleMove;
            if (gimmick == BattleGimmick.Gigantamax && Call("ADMG_CanGigantamax", (uint)battler) == 0)
                return MegaEvolutionStatus.NoGigantamaxForm;
            return MegaEvolutionStatus.Eligible;
        }

        long position = Guest.Memory.Read8(Address("gBattlerPositions") + (uint)battler);
        bool playerControlled = position == NamedValue("B_POSITION_PLAYER_LEFT")
            || ((BattleTypeFlags() & Constant("BATTLE_TYPE_MULTI")) == 0 && position == NamedValue("B_POSITION_PLAYER_RIGHT"));
        string keyItem = gimmick switch
        {
            BattleGimmick.MegaEvolution => "ITEM_MEGA_RING",
            BattleGimmick.UltraBurst or BattleGimmick.ZMove => "ITEM_Z_POWER_RING",
            BattleGimmick.Dynamax or BattleGimmick.Gigantamax => "ITEM_DYNAMAX_BAND",
            BattleGimmick.Terastallization => "ITEM_TERA_ORB",
            _ => throw new ArgumentOutOfRangeException(nameof(gimmick)),
        };
        if (playerControlled && Call("CheckBagHasItem", (uint)NamedValue(keyItem), 1) == 0)
            return MegaEvolutionStatus.MissingKeyItem;
        if (Call("HasTrainerUsedGimmick", (uint)battler, nativeGimmick) != 0)
            return MegaEvolutionStatus.AlreadyUsedByTrainer;
        uint active = Call("GetActiveGimmick", (uint)battler);
        if (active != Constant("GIMMICK_NONE") && !(gimmick == BattleGimmick.ZMove && active == Constant("GIMMICK_ULTRA_BURST")))
            return MegaEvolutionStatus.OtherGimmickActive;
        uint species = Species(battler);
        return gimmick is BattleGimmick.MegaEvolution or BattleGimmick.UltraBurst
            && TargetSpecies(context, battler, species, gimmick) == species
            ? MegaEvolutionStatus.NoMegaForm : MegaEvolutionStatus.BlockedByBattleState;
    }

    private uint TargetSpecies(GuestContext context, int battler, uint species, BattleGimmick gimmick)
    {
        uint ability = _game.Functions.Call(context, "GetBattlerAbility", (uint)battler).Value;
        string[] methods = gimmick switch
        {
            BattleGimmick.MegaEvolution => ["FORM_CHANGE_BATTLE_MEGA_EVOLUTION_ITEM", "FORM_CHANGE_BATTLE_MEGA_EVOLUTION_MOVE"],
            BattleGimmick.UltraBurst => ["FORM_CHANGE_BATTLE_ULTRA_BURST"],
            BattleGimmick.Gigantamax or BattleGimmick.Dynamax => ["FORM_CHANGE_BATTLE_GIGANTAMAX"],
            BattleGimmick.PrimalReversion => ["FORM_CHANGE_BATTLE_PRIMAL_REVERSION"],
            BattleGimmick.Terastallization => ["FORM_CHANGE_BATTLE_TERASTALLIZATION"],
            _ => [],
        };
        foreach (string method in methods)
        {
            uint target = _game.Functions.Call(context, "GetBattleFormChangeTargetSpecies", (uint)battler, (uint)Constant(method), ability).Value;
            if (target != species) return target;
        }

        return species;
    }

    private long UsableGimmick(int battler)
    {
        uint gimmick = Guest.Memory.Read32(Address("gBattleStruct")) + (uint)_game.Layout.Struct("BattleStruct")["gimmick"].Offset;
        return _game.Layout.Access("BattleGimmickData", "usableGimmick").ReadElement(gimmick, battler);
    }

    private long ToActivate()
    {
        uint gimmick = Guest.Memory.Read32(Address("gBattleStruct")) + (uint)_game.Layout.Struct("BattleStruct")["gimmick"].Offset;
        return _game.Layout.Access("BattleGimmickData", "toActivate").ReadUInt(gimmick);
    }

    private uint Species(int battler) => _game.Layout.Access("BattlePokemon", "species").ReadUInt(BattlerAddress(battler));

    private uint BattlerAddress(int battler) => Address("gBattleMons") + (uint)(battler * _game.Layout.Struct("BattlePokemon").Size);

    private long BattleTypeFlags() => Guest.Memory.Read32(Address("gBattleTypeFlags"));

    private uint Address(string symbol) => _game.Symbols.Address(symbol);

    private long Constant(string name) => _game.Layout.Constant(name);

    private long NamedValue(string name) =>
        _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? value : throw new InvalidDataException($"The build's descriptor has no {name}.");
}

public sealed partial class ExpansionGame
{
    private GameMegaEvolution? _megaEvolution;

    /// <summary>Mega Evolution eligibility and requests through the battle's own workflow.</summary>
    public GameMegaEvolution MegaEvolution => CreateOnce(ref _megaEvolution, () => new GameMegaEvolution(this));
}
