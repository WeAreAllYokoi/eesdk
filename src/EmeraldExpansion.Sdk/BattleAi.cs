using EmeraldExpansion.Sdk.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>Where a per-battle AI callback is in its life (<see cref="BattleAiRequest"/>).</summary>
public enum BattleAiRequestState
{
    /// <summary>Installed; the next battle uses it.</summary>
    Armed,

    /// <summary>A battle started with it.</summary>
    Active,

    /// <summary>The battle ended and the game cleared it (<c>ResetDynamicAiFunctions</c>).</summary>
    Completed,

    /// <summary>The game refused it: a battle is running.</summary>
    Refused,

    /// <summary>Withdrawn (<see cref="BattleAiRequest.Cancel"/>), replaced by a game script's <c>setdynamicaifunc</c>, it threw, or the game was reset.</summary>
    Cancelled,
}

/// <summary>The move scorer's question: <paramref name="Attacker"/> considers <paramref name="Move"/> against <paramref name="Defender"/>.</summary>
/// <param name="Attacker">The battler choosing; a player's battler while the AI predicts the player's move.</param>
/// <param name="Defender">The target considered.</param>
/// <param name="Move">The move.</param>
/// <param name="IsPrediction">The AI is predicting the player (<c>gAiLogicData->aiPredictionInProgress</c>).</param>
public readonly record struct BattleAiScoreQuery(int Attacker, int Defender, uint Move, bool IsPrediction);

/// <summary>The switching callback's question (<c>struct SwitchAiContext</c>): may <paramref name="Battler"/> switch out now?</summary>
/// <param name="Battler">The AI battler.</param>
/// <param name="OpposingBattler">The battler it faces.</param>
/// <param name="EligiblePartyMask">Party slots it may switch to (bit n = slot n).</param>
/// <param name="IsPrediction">The AI is predicting the player's switch.</param>
public readonly record struct BattleAiSwitchQuery(int Battler, int OpposingBattler, uint EligiblePartyMask, bool IsPrediction);

/// <summary>A switching callback's answer. The default value is <see cref="NativeRules"/>.</summary>
public readonly record struct BattleAiSwitchDecision
{
    // The slot plus one, so that default(BattleAiSwitchDecision) leaves the decision to the game's rules
    private readonly int _slotPlusOne;

    private BattleAiSwitchDecision(int slot) => _slotPlusOne = slot + 1;

    /// <summary>The party slot to switch to, <c>PARTY_SIZE</c> for the AI's own best choice, or -1 for no decision.</summary>
    public int Slot => _slotPlusOne - 1;

    /// <summary>The game's own switching rules decide (the callback returns FALSE).</summary>
    public static BattleAiSwitchDecision NativeRules => new(-1);

    /// <summary>Switch, to the Pokémon the AI's own rules pick (<c>AI_monToSwitchIntoId = PARTY_SIZE</c>).</summary>
    public static BattleAiSwitchDecision SwitchToBest => new(6);

    /// <summary>Switch to this party slot; one outside <see cref="BattleAiSwitchQuery.EligiblePartyMask"/> leaves it to the game's rules.</summary>
    public static BattleAiSwitchDecision SwitchTo(int partySlot) =>
        partySlot is >= 0 and < 6 ? new(partySlot) : throw new ArgumentOutOfRangeException(nameof(partySlot), partySlot, "A party slot is 0-5.");
}

/// <summary>One installed per-battle AI callback (<see cref="GameBattleAi.UseScorer"/>, <see cref="GameBattleAi.UseSwitching"/>).</summary>
public sealed class BattleAiRequest
{
    private readonly GameBattleAi _owner;

    internal BattleAiRequest(GameBattleAi owner, bool switching)
    {
        _owner = owner;
        IsSwitching = switching;
    }

    /// <summary>Whether it is a switching callback (else a move scorer).</summary>
    public bool IsSwitching { get; }

    /// <summary>Where it is.</summary>
    public BattleAiRequestState State { get; internal set; }

    /// <summary>Why it was cancelled or refused, or null.</summary>
    public string? Reason { get; internal set; }

    /// <summary>How many times the game asked it.</summary>
    public int Calls { get; internal set; }

    /// <summary>Whether it is still waiting for or in its battle.</summary>
    public bool IsOpen => State is BattleAiRequestState.Armed or BattleAiRequestState.Active;

    /// <summary>Withdraws an armed request before its battle (the game's pointer is cleared if it is still this one).</summary>
    public bool Cancel(GuestContext context) => _owner.Cancel(context, this);
}

/// <summary>
/// Temporary AI behaviour for one battle: upstream's <c>setdynamicaifunc</c> and <c>setdynamicswitchaifunc</c>
/// (docs/tutorials/ai_dynamic_functions.md) from C#. Install a scorer or a switching callback before a battle starts (in a script's
/// <c>callnative</c> right before <c>trainerbattle</c>, or at the field boundary); the next battle uses it, and the battle's end
/// clears it (every battle, link battles too). A scorer runs as AI flag 60 (<c>AI_FLAG_DYNAMIC_FUNC</c>), which the game
/// adds for every smart battle while one is installed, for each move the AI considers, in flag order; the switching callback runs
/// before the game's own switching rules. Both also run while the AI predicts the player (<c>IsPrediction</c>). One scorer and one
/// switching callback at a time per game; installing while one is open replaces it (the old one is cancelled).
/// </summary>
public sealed class GameBattleAi
{
    /// <summary>What the API needs from the build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_SetDynamicAiScoreFunc(u32)->u32", "ADMG_SetDynamicAiSwitchFunc(u32)->u32", "ADMG_GetDynamicAiScoreFunc()->u32",
            "ADMG_GetDynamicAiSwitchFunc()->u32", "ResetDynamicAiFunctions()->void", "BattleAI_SetupFlags"],
        symbols: ["gBattleStruct", "gAiLogicData"],
        fields: ["SwitchAiContext.battler", "SwitchAiContext.opposingBattler", "SwitchAiContext.eligiblePartyMons", "BattleStruct.AI_monToSwitchIntoId:u8[]",
            "AiLogicData.aiPredictionInProgress"]);

    private readonly ExpansionGame _game;
    private uint _scoreAddress, _switchAddress;
    private ref Func<BattleAiScoreQuery, int, int>? _scorer => ref _battles.Current.Scorer;
    private ref Func<BattleAiSwitchQuery, BattleAiSwitchDecision>? _switching => ref _battles.Current.Switching;
    private bool _installed;

    // The callbacks and requests belong to the battle of the game that asked
    private readonly PerMachine<Battle> _battles = new();

    private sealed class Battle
    {
        internal Func<BattleAiScoreQuery, int, int>? Scorer;
        internal Func<BattleAiSwitchQuery, BattleAiSwitchDecision>? Switching;
        internal BattleAiRequest? CurrentScorer;
        internal BattleAiRequest? CurrentSwitching;
    }

    internal GameBattleAi(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "per-battle AI");
        // A reset ends the battle without ResetDynamicAiFunctions: the open requests end with it
        game.Mod.Resetting += () =>
        {
            foreach (var request in new[] { CurrentScorer, CurrentSwitching })
                if (request is { IsOpen: true }) Retire(request, "the game was reset");
            _scorer = null;
            _switching = null;
        };
    }

    /// <summary>The running game's open move scorer, or null.</summary>
    public BattleAiRequest? CurrentScorer
    {
        get => _battles.Current.CurrentScorer;
        private set => _battles.Current.CurrentScorer = value;
    }

    /// <summary>The running game's open switching callback, or null.</summary>
    public BattleAiRequest? CurrentSwitching
    {
        get => _battles.Current.CurrentSwitching;
        private set => _battles.Current.CurrentSwitching = value;
    }

    /// <summary>Raised when a request completes (its battle ended).</summary>
    public event Action<BattleAiRequest>? Completed;

    /// <summary>
    /// Installs a move scorer for the next battle: <paramref name="scorer"/> gets the query and the score so far and returns the new
    /// score. Draw any randomness from the game's own <c>Random</c> so link and recorded battles stay in step.
    /// </summary>
    public BattleAiRequest UseScorer(GuestContext context, Func<BattleAiScoreQuery, int, int> scorer)
    {
        ArgumentNullException.ThrowIfNull(scorer);
        Install();
        var request = new BattleAiRequest(this, switching: false);
        if (!Set(context, "ADMG_SetDynamicAiScoreFunc", _scoreAddress, request)) return request;
        if (CurrentScorer is { IsOpen: true } old) { old.State = BattleAiRequestState.Cancelled; old.Reason = "replaced by another scorer"; }
        _scorer = scorer;
        CurrentScorer = request;
        return request;
    }

    /// <summary>Installs a switching callback for the next battle.</summary>
    public BattleAiRequest UseSwitching(GuestContext context, Func<BattleAiSwitchQuery, BattleAiSwitchDecision> switching)
    {
        ArgumentNullException.ThrowIfNull(switching);
        Install();
        var request = new BattleAiRequest(this, switching: true);
        if (!Set(context, "ADMG_SetDynamicAiSwitchFunc", _switchAddress, request)) return request;
        if (CurrentSwitching is { IsOpen: true } old) { old.State = BattleAiRequestState.Cancelled; old.Reason = "replaced by another switching callback"; }
        _switching = switching;
        CurrentSwitching = request;
        return request;
    }

    internal bool Cancel(GuestContext context, BattleAiRequest request)
    {
        if (request.State != BattleAiRequestState.Armed) return false;
        bool switching = request.IsSwitching;
        uint ours = switching ? _switchAddress : _scoreAddress;
        if (Call(context, switching ? "ADMG_GetDynamicAiSwitchFunc" : "ADMG_GetDynamicAiScoreFunc") == ours
            && Call(context, switching ? "ADMG_SetDynamicAiSwitchFunc" : "ADMG_SetDynamicAiScoreFunc", 0) == 0) return false;
        request.State = BattleAiRequestState.Cancelled;
        request.Reason = "withdrawn";
        return true;
    }

    private bool Set(GuestContext context, string setter, uint address, BattleAiRequest request)
    {
        if (Call(context, setter, address) != 0)
        {
            request.State = BattleAiRequestState.Armed;
            return true;
        }

        request.State = BattleAiRequestState.Refused;
        request.Reason = "a battle is running";
        return false;
    }

    private uint Call(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;

    private bool Predicting()
    {
        uint data = Guest.Memory.Read32(_game.Symbols.Address("gAiLogicData"));
        return data != 0 && _game.Layout.Access("AiLogicData", "aiPredictionInProgress").ReadUInt(data) != 0;
    }

    private void Install()
    {
        if (_installed) return;
        _installed = true;
        _scoreAddress = _game.Mod.RegisterNativeFunction("battle-ai:score", "s32(u32,u32,u32,s32)", call =>
        {
            int score = unchecked((int)call[3]);
            var request = CurrentScorer;
            if (_scorer is null || request is not { IsOpen: true }) return unchecked((uint)score);
            request.Calls++;
            try
            {
                return unchecked((uint)_scorer(new BattleAiScoreQuery((int)call[0], (int)call[1], call[2], Predicting()), score));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Retire(request, $"the scorer threw: {e.Message}");
                return unchecked((uint)score);
            }
        });
        _switchAddress = _game.Mod.RegisterNativeFunction("battle-ai:switch", "u32(ptr)", call =>
        {
            var request = CurrentSwitching;
            if (_switching is null || request is not { IsOpen: true }) return 0;
            request.Calls++;
            uint context = call[0];
            var layout = _game.Layout;
            var query = new BattleAiSwitchQuery((int)layout.Access("SwitchAiContext", "battler").ReadUInt(context),
                (int)layout.Access("SwitchAiContext", "opposingBattler").ReadUInt(context),
                layout.Access("SwitchAiContext", "eligiblePartyMons").ReadUInt(context), Predicting());
            BattleAiSwitchDecision decision;
            try
            {
                decision = _switching(query);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Retire(request, $"the switching callback threw: {e.Message}");
                return 0;
            }

            // SetSwitchinAndSwitch (inlined in battle_ai_switch.c): the slot into AI_monToSwitchIntoId[battler], then TRUE
            bool eligible = decision.Slot == 6 || (decision.Slot >= 0 && (query.EligiblePartyMask & (1u << decision.Slot)) != 0);
            if (!eligible) return 0;
            uint battle = Guest.Memory.Read32(_game.Symbols.Address("gBattleStruct"));
            Guest.Memory.Write8(_game.Layout.Access("BattleStruct", "AI_monToSwitchIntoId").AddressIn(battle) + (uint)query.Battler, (byte)decision.Slot);
            return 1;
        });
        _game.Functions.Wrap("BattleAI_SetupFlags", (context, next) =>
        {
            next();
            Activate(CurrentScorer, Call(context, "ADMG_GetDynamicAiScoreFunc"), _scoreAddress);
            Activate(CurrentSwitching, Call(context, "ADMG_GetDynamicAiSwitchFunc"), _switchAddress);
        });
        _game.Functions.Wrap("ResetDynamicAiFunctions", (context, next) =>
        {
            next();
            foreach (var request in new[] { CurrentScorer, CurrentSwitching })
            {
                if (request is not { IsOpen: true }) continue;
                request.State = BattleAiRequestState.Completed;
                Completed?.Invoke(request);
            }
        });
    }

    // A battle set up its AI: an armed request whose pointer is still installed is now in that battle; one a script replaced is not
    private static void Activate(BattleAiRequest? request, uint installed, uint ours)
    {
        if (request is not { State: BattleAiRequestState.Armed }) return;
        if (installed == ours) request.State = BattleAiRequestState.Active;
        else { request.State = BattleAiRequestState.Cancelled; request.Reason = "replaced by a game script's setdynamicaifunc"; }
    }

    private static void Retire(BattleAiRequest request, string reason)
    {
        request.State = BattleAiRequestState.Cancelled;
        request.Reason = reason;
    }
}
