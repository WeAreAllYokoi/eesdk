namespace EmeraldExpansion.Sdk;

/// <summary>The requested native battle mechanic. Gigantamax shares Dynamax's turn selection.</summary>
public enum BattleGimmick
{
    /// <summary>
    /// Mega Evolution, which the battle calls <c>GIMMICK_MEGA</c>. The battler takes the form its held Mega Stone unlocks;
    /// some species, such as Rayquaza, Mega Evolve through a move they know instead.
    /// </summary>
    MegaEvolution,

    /// <summary>
    /// Ultra Burst (<c>GIMMICK_ULTRA_BURST</c>). The battler changes into the form named by its
    /// <c>FORM_CHANGE_BATTLE_ULTRA_BURST</c> row.
    /// </summary>
    UltraBurst,

    /// <summary>
    /// A Z-Move (<c>GIMMICK_Z_MOVE</c>). It upgrades one particular move, so a request has to name the move slot; the
    /// battle then uses whatever Z-Move <c>GetUsableZMove</c> gives for the move in that slot.
    /// </summary>
    ZMove,

    /// <summary>
    /// Dynamax (<c>GIMMICK_DYNAMAX</c>). A battler with a Gigantamax form may take it at the same time, and a Dynamax
    /// request counts as completed either way.
    /// </summary>
    Dynamax,

    /// <summary>
    /// Gigantamax. The battle doesn't offer it as a choice of its own: it's a Dynamax that ends in the Gigantamax form.
    /// Ask for it when that form is what you need, because the request only completes if the battler really
    /// Gigantamaxed (<c>IsGigantamaxed</c>).
    /// </summary>
    Gigantamax,

    /// <summary>Terastallization (<c>GIMMICK_TERA</c>). The battler takes on its Tera type.</summary>
    Terastallization,

    /// <summary>
    /// Primal Reversion. Unlike the others, nobody chooses it: the battle tries it on its own when the battler switches
    /// in (<c>TryPrimalReversion</c>). That's why the SDK lets a mod query it and watch for it with
    /// <see cref="GameBattleGimmicks.ObservePrimalReversion"/>, but not request it.
    /// </summary>
    PrimalReversion,
}

/// <summary>Eligibility for a named battle mechanic, as checked by its native rules.</summary>
public enum BattleGimmickStatus
{
    /// <summary>
    /// The mechanic can be used right now. For one the player selects, <c>CanActivateGimmick</c> has agreed; a Z-Move
    /// also has a usable Z-Move with PP left in its slot, and Gigantamax has a form to change into. Primal Reversion only
    /// needs <c>ADMG_CanPrimalRevert</c> to agree.
    /// </summary>
    Eligible,

    /// <summary>There's no battle to check: <c>gMain.inBattle</c> is clear, or no <c>gBattleStruct</c> is set up.</summary>
    NotInBattle,

    /// <summary>The battler index doesn't exist in this battle: it's negative, or not below <c>gBattlersCount</c>.</summary>
    InvalidBattler,

    /// <summary>The position is empty (<c>gAbsentBattlerFlags</c>), or the Pokémon in it has fainted.</summary>
    BattlerNotActive,

    /// <summary>
    /// Requests aren't taken in link or recorded battles (<c>BATTLE_TYPE_LINK</c>, <c>BATTLE_TYPE_RECORDED</c>). In a
    /// link battle some of the choices arrive from another machine, and in a recorded one every choice comes from the
    /// recording. Requests and Primal Reversion observations report this; a query still says what the rules would
    /// allow.
    /// </summary>
    UnsupportedBattle,

    /// <summary>
    /// The player doesn't have the key item this mechanic needs: the Mega Ring, the Z-Power Ring for Ultra Burst and
    /// Z-Moves, the Dynamax Band for Dynamax and Gigantamax, or the Tera Orb. It's given as the reason only after the
    /// rules have said no, and only for a battler the player controls, which means the left player position, or the
    /// right one outside multi battles.
    /// </summary>
    MissingKeyItem,

    /// <summary>
    /// The trainer has already used this mechanic in this battle (<c>HasTrainerUsedGimmick</c>). In a double battle, a
    /// partner from the same trainer counts too, including one that's set to use it this turn. Dynamax, and so
    /// Gigantamax, goes further: there the partner counts even when it belongs to another trainer.
    /// </summary>
    AlreadyUsedByTrainer,

    /// <summary>
    /// The battler is already under a mechanic (<c>GetActiveGimmick</c>), and the rules said no. Ultra Burst
    /// followed by a Z-Move is the one combination that's never reported this way.
    /// </summary>
    OtherGimmickActive,

    /// <summary>
    /// There's no form to change into. For Mega Evolution and Ultra Burst, the rules said no and the form change would
    /// leave the species as it is. For Primal Reversion, <c>ADMG_CanPrimalRevert</c> said no, or, for an observation,
    /// the switch-in attempt didn't change the species.
    /// </summary>
    NoFormChangeTarget,

    /// <summary>
    /// The catch-all: the rules said no and none of the more specific reasons applies. It can also turn up at the move
    /// choice. If the battle hasn't made this mechanic the battler's usable one for the turn, the SDK asks
    /// <c>ADMG_SelectBattleGimmick</c> to switch it, and reports this when that fails. Mega Evolution can't be switched,
    /// so in that situation it always ends here.
    /// </summary>
    BlockedByBattleState,

    /// <summary>
    /// The battler already carries an open request, from any mod and for any mechanic. There's room for only one per
    /// battler, and that slot is shared with <see cref="GameMegaEvolution"/>. Requests and Primal Reversion
    /// observations report this.
    /// </summary>
    AlreadyRequested,

    /// <summary>
    /// A Z-Move problem. The move in the requested slot has no Z-Move the battler can use or no PP left, or the battler
    /// picked a different slot from the one the request named. That last check only happens when the request is what
    /// adds the Z-Move, or when the AI chose the move; if the player pressed the Z trigger themselves, the slot isn't compared.
    /// </summary>
    NoCompatibleMove,

    /// <summary>
    /// A Gigantamax problem. The battler could Dynamax, but <c>ADMG_CanGigantamax</c> said no, either because it's
    /// transformed, or because it has no Gigantamax form or lacks the Gigantamax Factor.
    /// </summary>
    NoGigantamaxForm,
}

/// <summary>Lifetime of a selected request or automatic Primal observation.</summary>
public enum BattleGimmickRequestState
{
    /// <summary>
    /// Accepted, and waiting for the moment it applies to. For a selected mechanic that's the battler's move choice,
    /// where the rules are checked again. For a Primal Reversion observation it's the switch-in.
    /// </summary>
    Pending,

    /// <summary>
    /// Attached to the battler's move choice, which now carries <c>RET_GIMMICK</c> to the battle engine. The mechanic
    /// itself hasn't happened yet.
    /// </summary>
    Submitted,

    /// <summary>
    /// The mechanic happened. For a selected mechanic, <c>TryActivateGimmick</c> ran and the battler now has it active;
    /// a Gigantamax request also needs <c>IsGigantamaxed</c> to agree. For Primal Reversion, <c>TryPrimalReversion</c>
    /// succeeded and changed the species.
    /// </summary>
    Completed,

    /// <summary>
    /// The request didn't go through, and <see cref="BattleGimmickRequest.Reason"/> says why. The rules may have said no
    /// when it was made, or when they were checked again at the move choice. A Primal Reversion observation is also
    /// refused when the switch-in attempt it was waiting for fails.
    /// </summary>
    Refused,

    /// <summary>It ended before the mechanic happened. <see cref="BattleGimmickRequest.Cancellation"/> says why.</summary>
    Cancelled
}

/// <summary>Why an open battle request ended without completing.</summary>
public enum BattleGimmickCancellation
{
    /// <summary>Not cancelled. Completed and refused requests report this too.</summary>
    None,

    /// <summary>The mod called <see cref="BattleGimmickRequest.Cancel"/> while the request was still pending.</summary>
    Withdrawn,

    /// <summary>
    /// The request covered a whole turn's move selection, but the battler never made a move choice it could join.
    /// Usually that means the battler switched out, used an item or ran. Primal Reversion observations never end this
    /// way.
    /// </summary>
    NotSelected,

    /// <summary>
    /// The request joined a move choice, but the next turn's selection started before the mechanic happened. Primal
    /// Reversion observations never end this way.
    /// </summary>
    NotActivated,

    /// <summary>The battle ended (<c>FreeBattleResources</c>) or the game reset while the request was still open.</summary>
    BattleEnded
}

/// <summary>A native eligibility result, including the chosen move's Z-Move when applicable.</summary>
// aislop-ignore-next-line complexity/too-many-params -- a positional record: these are its properties
public sealed record BattleGimmickEligibility(BattleGimmick Gimmick, int Battler, BattleGimmickStatus Status,
    uint Species, uint TargetSpecies, uint ResultMove, uint TargetType)
{
    /// <summary>Whether the native rules currently allow the mechanic.</summary>
    public bool IsEligible => Status == BattleGimmickStatus.Eligible;
}

/// <summary>An owned request using the same per-battler request bank as the Mega Evolution API.</summary>
public sealed class BattleGimmickRequest
{
    private readonly MegaEvolutionRequest _request;
    internal BattleGimmickRequest(MegaEvolutionRequest request) => _request = request;
    /// <summary>The mechanic that was requested.</summary>
    public BattleGimmick Gimmick => _request.Gimmick;
    /// <summary>The index of the battler the request is for.</summary>
    public int Battler => _request.Battler;
    /// <summary>The move slot (0–3) the request named. Only Z-Moves use it.</summary>
    public int MoveSlot => _request.MoveSlot;
    /// <summary>Pending until the native selection or automatic Primal stage runs; Submitted is not completion.</summary>
    public BattleGimmickRequestState State => Enum.Parse<BattleGimmickRequestState>(_request.State.ToString());
    /// <summary>Why the request was refused. A request that wasn't refused reports <see cref="BattleGimmickStatus.Eligible"/>.</summary>
    public BattleGimmickStatus Reason => GameBattleGimmicks.Status(_request.Reason);
    /// <summary>Why the request was cancelled. A request that wasn't cancelled reports <see cref="BattleGimmickCancellation.None"/>.</summary>
    public BattleGimmickCancellation Cancellation => Enum.Parse<BattleGimmickCancellation>(_request.Cancellation.ToString());
    /// <summary>
    /// For a completed request, the battler's species just after the mechanic happened; 0 otherwise. A Z-Move doesn't
    /// change the species, so it reports the one the battler already had.
    /// </summary>
    public uint ResultSpecies => _request.ResultSpecies;
    /// <summary>
    /// For a Z-Move request, once it is submitted: the Z-Move <c>GetUsableZMove</c> gives for the move in the requested slot
    /// (<see cref="MoveSlot"/>); 0 for other requests. When the player pressed the Z trigger themselves on another slot, the
    /// request is submitted with that choice and the battler uses that slot's Z-Move, which this does not report.
    /// </summary>
    public uint ResultMove => _request.ResultMove;
    /// <summary>The native Tera type after Terastallization activates; zero for other requests.</summary>
    public uint ResultType => _request.ResultType;
    /// <summary>Whether the request is still pending or submitted.</summary>
    public bool IsOpen => _request.IsOpen;
    /// <summary>
    /// Withdraws the request while it's still pending, freeing the battler for another one. Once it's submitted, the
    /// request belongs to the battle's own move choice and can't be taken back.
    /// </summary>
    /// <returns>
    /// True if the request was pending and is now cancelled as <see cref="BattleGimmickCancellation.Withdrawn"/>;
    /// otherwise false.
    /// </returns>
    public bool Cancel() => _request.Cancel();
}

/// <summary>
/// Native battle queries and owned requests. Selected mechanics join the real controller choice and activate through
/// TryActivateGimmick. Primal Reversion is automatic: its observation waits for the real switch-in stage and never forces it.
/// </summary>
public sealed class GameBattleGimmicks
{
    private readonly ExpansionGame _game;
    internal GameBattleGimmicks(ExpansionGame game) => _game = game;
    internal static BattleGimmickStatus Status(MegaEvolutionStatus status) => status == MegaEvolutionStatus.NoMegaForm
        ? BattleGimmickStatus.NoFormChangeTarget : Enum.Parse<BattleGimmickStatus>(status.ToString());

    /// <summary>The shared native battle surface. Additional per-kind requirements are checked before use.</summary>
    public static Requirements Requirements => GameMegaEvolution.Requirements;

    /// <summary>Additional native functions and measured identities needed by one mechanic.</summary>
    public static Requirements RequirementsFor(BattleGimmick gimmick) => gimmick switch
    {
        BattleGimmick.MegaEvolution => GameMegaEvolution.Requirements,
        BattleGimmick.PrimalReversion => Requirements.Create(functions: ["TryPrimalReversion", "ADMG_CanPrimalRevert(u32)->u32"],
            constants: ["FORM_CHANGE_BATTLE_PRIMAL_REVERSION"]),
        BattleGimmick.UltraBurst => Requirements.Create(functions: ["ADMG_SelectBattleGimmick(u32,u32)->u32"],
            constants: ["GIMMICK_ULTRA_BURST", "FORM_CHANGE_BATTLE_ULTRA_BURST", "ITEM_Z_POWER_RING"]),
        BattleGimmick.ZMove => Requirements.Create(functions: ["ADMG_SelectBattleGimmick(u32,u32)->u32", "GetUsableZMove"],
            fields: ["BattlePokemon.moves", "BattlePokemon.pp"], constants: ["GIMMICK_Z_MOVE", "GIMMICK_ULTRA_BURST", "ITEM_Z_POWER_RING"]),
        BattleGimmick.Dynamax => Requirements.Create(functions: ["ADMG_SelectBattleGimmick(u32,u32)->u32"],
            constants: ["GIMMICK_DYNAMAX", "FORM_CHANGE_BATTLE_GIGANTAMAX", "ITEM_DYNAMAX_BAND"]),
        BattleGimmick.Gigantamax => Requirements.Create(functions: ["ADMG_SelectBattleGimmick(u32,u32)->u32", "IsGigantamaxed", "ADMG_CanGigantamax(u32)->u32"],
            constants: ["GIMMICK_DYNAMAX", "FORM_CHANGE_BATTLE_GIGANTAMAX", "ITEM_DYNAMAX_BAND"]),
        BattleGimmick.Terastallization => Requirements.Create(functions: ["ADMG_SelectBattleGimmick(u32,u32)->u32", "GetBattlerTeraType"],
            constants: ["GIMMICK_TERA", "FORM_CHANGE_BATTLE_TERASTALLIZATION", "ITEM_TERA_ORB"]),
        _ => throw new ArgumentOutOfRangeException(nameof(gimmick)),
    };

    /// <summary>The turn-selection boundary shared with Mega Evolution.</summary>
    public event Action<GuestContext>? SelectionStarted
    {
        add => _game.MegaEvolution.SelectionStarted += value;
        remove => _game.MegaEvolution.SelectionStarted -= value;
    }

    /// <summary>
    /// Asks the native rules whether <paramref name="battler"/> can use <paramref name="gimmick"/> right now. When the
    /// answer is yes, the result also carries the Z-Move for a Z-Move and the battler's Tera type for Terastallization.
    /// <para>
    /// Two statuses never come from a query: <see cref="BattleGimmickStatus.UnsupportedBattle"/> and
    /// <see cref="BattleGimmickStatus.AlreadyRequested"/>. They're about whether a request would be accepted, so only
    /// <see cref="Request"/> and <see cref="ObservePrimalReversion"/> report them.
    /// </para>
    /// </summary>
    /// <param name="context">The guest context of a callback the battle runs.</param>
    /// <param name="battler">The battler to check.</param>
    /// <param name="gimmick">The mechanic to check.</param>
    /// <param name="moveSlot">
    /// For a Z-Move, the slot (0–3) whose move would be upgraded. Other mechanics ignore it, though it still has to be
    /// 0–3.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="gimmick"/> isn't a defined value, or <paramref name="moveSlot"/> isn't 0–3.
    /// </exception>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The build is missing something the mechanic needs (see <see cref="Requirements"/> and
    /// <see cref="RequirementsFor"/>), or Primal Reversion was asked about after the battle hooks were installed without
    /// its observer.
    /// </exception>
    public BattleGimmickEligibility Query(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot = 0)
    {
        var result = _game.MegaEvolution.QueryCore(context, battler, gimmick, moveSlot);
        return new(gimmick, battler, Status(result.Status), result.Species, result.TargetSpecies,
            result.IsEligible && gimmick == BattleGimmick.ZMove ? _game.MegaEvolution.ZMove(context, battler, moveSlot) : 0,
            result.IsEligible && gimmick == BattleGimmick.Terastallization
                ? _game.Functions.Call(context, "GetBattlerTeraType", (uint)battler).Value : 0);
    }

    /// <summary>Request a selected gimmick with the battler's next move choice. Z-Moves require the same viable move slot.</summary>
    public BattleGimmickRequest Request(GuestContext context, int battler, BattleGimmick gimmick, int moveSlot = 0)
    {
        if (gimmick == BattleGimmick.PrimalReversion)
            throw new ArgumentException("Primal Reversion is automatic. Use ObservePrimalReversion before the switch-in stage.", nameof(gimmick));
        return new(_game.MegaEvolution.RequestCore(context, battler, gimmick, moveSlot));
    }

    /// <summary>Watch the actual automatic switch-in attempt; this neither joins a move choice nor calls activation itself.</summary>
    public BattleGimmickRequest ObservePrimalReversion(GuestContext context, int battler) =>
        new(_game.MegaEvolution.RequestCore(context, battler, BattleGimmick.PrimalReversion, 0));
}

public sealed partial class ExpansionGame
{
    private GameBattleGimmicks? _battleGimmicks;
    /// <summary>
    /// Queries and requests for every battle mechanic. Each battler can carry one open request at a time, and that slot
    /// is shared with <see cref="MegaEvolution"/>.
    /// </summary>
    public GameBattleGimmicks BattleGimmicks => CreateOnce(ref _battleGimmicks, () => new(this));
}
