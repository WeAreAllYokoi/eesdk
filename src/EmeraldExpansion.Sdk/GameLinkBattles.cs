namespace EmeraldExpansion.Sdk;

/// <summary>
/// Link single battles started from the overworld (<see cref="IGameLinkBattles"/>), for a host that plugs the cable into
/// both games itself. It reuses <see cref="OverworldLink"/> for the Cable Club's linkup, give-up, return to the normal
/// field, continue-warp suppression, link-error and reset handling, and adds the battle-specific steps
/// (src/cable_club.c, src/battle_main.c, src/battle_controller_player.c, src/party_menu.c):
/// <list type="bullet">
/// <item>exchanges trainer cards right after <c>SaveLinkPlayers</c> (<c>Task_LinkupCheckStatusAfterConfirm</c> and
/// <c>Task_LinkupAwaitTrainerCardData</c>);</item>
/// <item>backs up the party (<c>SavePlayerParty</c>) and the bag (<c>LoadPlayerBag</c>), heals each party Pokémon with
/// <c>HealPokemon</c> (leaving PC boxes and flags untouched, and returning the party unhealed when the game restores the
/// backup), sets <c>gSpecialVar_0x8004</c> to <c>USING_SINGLE_BATTLE</c>, and starts
/// <c>Task_StartWiredCableClubBattle</c>;</item>
/// <item>wraps <c>HandleTurnActionSelectionState</c> so choosing Run asks the forfeit question
/// (<see cref="GameLinkForfeitQuestion"/>) instead of forfeiting silently;</item>
/// <item>hooks the player battle-controller menus, <c>PlayerHandleLinkStandbyMsg</c> and <c>BtlController_Complete</c> for
/// <see cref="Choosing"/>, <see cref="AskingForfeit"/> and <see cref="GaveUp"/>, <c>CB2_ReturnFromCableClubBattle</c> for
/// <see cref="Finished"/>, and delegates early exits to <see cref="GameLinkBattleExit"/> (<see cref="EndBattle"/>).</item>
/// </list>
/// </summary>
internal sealed class GameLinkBattles : IGameLinkBattles, IOverworldLinkOwner
{
    // include/link.h:92, 111, 9, 249
    private const ushort LinkTypeSingleBattle = 0x2233;
    private const uint BlockReqSize100 = 2;
    private const uint BlockBufferSize = 0x400;

    // include/trainer_card.h:7-48 (enum Species is 32-bit, include/constants/species.h:1700; not in descriptor)
    private const uint TrainerCardSize = 0x68;

    // include/link.h:173-186 (version is u16 at offset 0; not in descriptor)
    private const uint LinkPlayerSize = 0x1C;

    // include/constants/cable_club.h:5; src/cable_club.c:1089, 1170
    private const uint UsingSingleBattle = 1;
    private const uint StartBattleTaskPriority = 80;
    private const byte TaskNone = 0xFF;

    // include/constants/battle.h:146-148, 156
    private const byte OutcomeWon = 1, OutcomeLost = 2, OutcomeDrew = 3;
    private const byte OutcomeMask = 0x7F;

    private const byte NoBattler = 0xFF;

    // include/gba/io_reg.h:703
    private const ushort KeyA = 0x0001;

    private readonly ExpansionGame _game;
    private readonly OverworldLink _link;
    private readonly GameLinkBattleExit _exit;
    private readonly GameLinkForfeitQuestion _question;
    private readonly LinkBattleIntro _intro;
    private readonly uint _blockSendBuffer, _blockRecvBuffer, _trainerCards, _linkPlayers;
    private readonly uint _specialVar8004, _paletteFade, _battleOutcome;
    private readonly uint _multiUsePlayerCursor, _battlerPositions;
    private readonly uint _startBattleTask;
    private readonly uint _callback2, _initBattle;
    private readonly uint _newKeys;
    private readonly PerMachine<BattleState> _states = new();
    private readonly Lock _sync = new();
    private bool _hooked;

    private enum Stage
    {
        None,
        ExchangingCards,
        StartingBattle,
        InBattle,
        Finished,
    }

    private enum OpenMenu
    {
        None,
        Other,
        YesNo,
    }

    private sealed class BattleState
    {
        internal Stage Stage;
        internal int Frames;
        internal byte TaskId = TaskNone;
        internal OpenMenu Menu;
        internal bool Choosing;
        internal bool PickingAction;
        internal bool AskingForfeit;
        internal byte PlayerBattler = NoBattler;
        internal Action<LinkBattleEnd>? Ended;
        internal Action? Opened;
        internal LinkBattleIntro.Opening Opening = LinkBattleIntro.Opening.Empty;
        internal bool OpeningShown;
    }

    /// <exception cref="InvalidOperationException">The build lacks something the battles need (<see cref="Capabilities.LinkBattles"/>).</exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public GameLinkBattles(ExpansionGame game)
    {
        game.RequireCapability(Capabilities.LinkBattles);
        _game = game;
        _link = game.OverworldLink;
        _exit = new GameLinkBattleExit(game);
        _question = new GameLinkForfeitQuestion(game);
        _intro = new LinkBattleIntro(game);
        _blockSendBuffer = game.Symbols.Address("gBlockSendBuffer");
        _blockRecvBuffer = game.Symbols.Address("gBlockRecvBuffer");
        _trainerCards = game.Symbols.Address("gTrainerCards");
        _linkPlayers = game.Symbols.Address("gLinkPlayers");
        _specialVar8004 = game.Symbols.Address("gSpecialVar_0x8004");
        _paletteFade = game.Symbols.Address("gPaletteFade");
        _battleOutcome = game.Symbols.Address("gBattleOutcome");
        _multiUsePlayerCursor = game.Symbols.Address("gMultiUsePlayerCursor");
        _battlerPositions = game.Symbols.Address("gBattlerPositions");
        _startBattleTask = game.Symbols.Address("Task_StartWiredCableClubBattle") | 1;

        uint main = game.Symbols.Address("gMain");
        _callback2 = game.Layout.Access("Main", "callback2").AddressIn(main);
        _initBattle = game.Symbols.Address("CB2_InitBattle") & ~1u;
        _newKeys = game.Layout.Access("Main", "newKeys").AddressIn(main);
    }

    /// <inheritdoc/>
    public event Action<LinkBattleOutcome>? Finished;

    /// <inheritdoc/>
    public event Action<bool>? Choosing;

    /// <inheritdoc/>
    public event Action<bool>? AskingForfeit;

    /// <inheritdoc/>
    public event Action? GaveUp;

    /// <inheritdoc/>
    public IReadOnlyList<LinkBattleMon> ReadParty() =>
        [.. _game.Party.Where(mon => mon.HasSpecies && mon.ChecksumValid && !mon.IsBadEgg)
            .Select(mon => new LinkBattleMon((ulong)mon.Personality << 32 | mon.OtId, mon.Level, mon.Hp, mon.MaxHp, mon.IsEgg))];

    /// <inheritdoc/>
    public byte[]? ReadLook() => _intro.ReadLook();

    /// <inheritdoc/>
    public void StartBattle(int seat, LinkBattleOpening opening, Action opened, Action<LinkBattleEnd> ended)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seat);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(seat, 1);
        ArgumentNullException.ThrowIfNull(opening);
        ArgumentNullException.ThrowIfNull(opened);
        ArgumentNullException.ThrowIfNull(ended);
        var prepared = _intro.Prepare(opening);
        Hook();
        var state = _states.Current;
        _link.Start(LinkTypeSingleBattle, this);
        _exit.Reset(context: null);
        (state.Stage, state.Frames, state.TaskId, state.Menu, state.Choosing, state.PickingAction, state.PlayerBattler,
            state.Opened, state.Ended) = (Stage.None, 0, TaskNone, OpenMenu.None, false, false, NoBattler, opened, ended);
        (state.Opening, state.OpeningShown) = (prepared, false);
    }

    /// <inheritdoc/>
    public bool CancelBattle() => _link.Cancel(this);

    /// <inheritdoc/>
    public bool EndBattle(LinkBattleOutcome outcome)
    {
        byte raw = outcome switch
        {
            LinkBattleOutcome.Won => OutcomeWon,
            LinkBattleOutcome.Lost => OutcomeLost,
            LinkBattleOutcome.Drew => OutcomeDrew,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
        };

        var state = _states.Current;
        if (state.Stage != Stage.InBattle || !_link.IsOpen(this) || _exit.IsActive || Guest.Memory.Peek<byte>(_battleOutcome) != 0)
        {
            return false;
        }

        _exit.Begin(raw);
        return true;
    }

    // The battle-specific hooks, installed once on the first battle, owned by the SDK's mod
    private void Hook()
    {
        lock (_sync)
        {
            if (_hooked)
            {
                return;
            }

            _game.Functions.Hook("CB2_InitBattle", OnInitBattle);
            _game.Functions.Hook("CB2_ReturnFromCableClubBattle", OnReturnFromCableClubBattle);
            _game.Functions.Wrap("HandleTurnActionSelectionState", OnHandleTurnActionSelectionState);
            _game.Functions.Hook("PlayerHandleChooseAction", OnChooseAction);
            _game.Functions.Hook("PlayerHandleChooseMove", ctx => OnMenuOpened(ctx, OpenMenu.Other));
            _game.Functions.Hook("PlayerHandleChooseItem", ctx => OnMenuOpened(ctx, OpenMenu.Other));
            _game.Functions.Hook("PlayerHandleChoosePokemon", ctx => OnMenuOpened(ctx, OpenMenu.Other));
            _game.Functions.Hook("PlayerHandleYesNoBox", OnYesNoBox);
            _game.Functions.Hook("PlayerHandleLinkStandbyMsg", OnLinkStandbyMsg);
            _game.Functions.Hook("BtlController_Complete", OnControllerComplete);
            _hooked = true;
        }
    }

    // Right after SaveLinkPlayers: exchange trainer cards as Task_LinkupCheckStatusAfterConfirm does (src/cable_club.c:421-426)
    void IOverworldLinkOwner.OnLinked(GuestContext context)
    {
        var state = _states.Current;
        _game.Functions.Call(context, "TrainerCard_GenerateCardForLinkPlayer", _blockSendBuffer);
        _game.Functions.Call(context, "SendBlockRequest", BlockReqSize100);
        (state.Stage, state.Frames) = (Stage.ExchangingCards, 0);
    }

    void IOverworldLinkOwner.OnFrame(GuestContext context, bool cancel)
    {
        var state = _states.Current;
        switch (state.Stage)
        {
            case Stage.ExchangingCards:
                StepCardExchange(context, state, cancel);
                break;
            case Stage.StartingBattle:
                StepStartingBattle(context, state, cancel);
                break;
            case Stage.InBattle when _exit.IsActive:
                if (_exit.Step(context))
                {
                    _link.Fail(context, this);
                }

                break;
        }
    }

    void IOverworldLinkOwner.OnEnded(OverworldLinkEnd end, GuestContext? context)
    {
        var state = _states.Current;
        var ended = state.Ended;
        _exit.Reset(context);
        (state.Stage, state.Frames, state.TaskId, state.Menu, state.Choosing, state.PickingAction, state.PlayerBattler,
            state.Opened, state.Ended) = (Stage.None, 0, TaskNone, OpenMenu.None, false, false, NoBattler, null, null);
        SetAskingForfeit(state, false);
        ended?.Invoke(end switch
        {
            OverworldLinkEnd.Returned => LinkBattleEnd.Returned,
            OverworldLinkEnd.NotLinked => LinkBattleEnd.NotLinked,
            _ => LinkBattleEnd.LinkError,
        });
    }

    private void StepCardExchange(GuestContext context, BattleState state, bool cancel)
    {
        if (cancel)
        {
            _link.GiveUp(context, this, faded: false, musicStopped: false);
            return;
        }

        uint received = _game.Functions.Call(context, "GetBlockReceivedStatus").Value & 0xFF;
        uint expected = _game.Functions.Call(context, "GetSavedLinkPlayerCountAsBitFlags").Value & 0xFF;
        if (received == expected)
        {
            // Task_LinkupAwaitTrainerCardData (src/cable_club.c:518-524)
            uint count = _game.Functions.Call(context, "GetLinkPlayerCount").Value & 0xFF;
            for (uint i = 0; i < count; i++)
            {
                uint dst = _trainerCards + i * TrainerCardSize;
                uint src = _blockRecvBuffer + i * BlockBufferSize;
                uint version = Guest.Memory.Peek<ushort>(_linkPlayers + i * LinkPlayerSize) & 0xFFu;
                _game.Functions.Call(context, "CopyTrainerCardData", dst, src, version);
            }

            _game.Functions.Call(context, "ResetBlockReceivedFlags");

            // The seat the player would have taken in the club (Task_EnterCableClubSeat): the battle finds players' names by it
            _game.Functions.Call(context, "SetLocalLinkPlayerId", _game.Functions.Call(context, "GetMultiplayerId").Value & 0xFF);

            // Heal after backing up the party so LoadPlayerParty restores the pre-battle party unhealed. Don't call
            // HealPlayerParty: it also heals PC boxes and touches a flag.
            _game.Functions.Call(context, "SavePlayerParty");
            _game.Functions.Call(context, "LoadPlayerBag");
            int partyCount = _game.Party.Count;
            for (int i = 0; i < partyCount; i++)
            {
                _game.Functions.Call(context, "HealPokemon", _game.Party.AddressOf(i));
            }

            Guest.Memory.Write32(_specialVar8004, UsingSingleBattle);
            state.OpeningShown = _intro.Write(context, state.Opening);
            state.TaskId = (byte)(_game.Functions.Call(context, "CreateTask", _startBattleTask,
                StartBattleTaskPriority).Value & 0xFF);
            (state.Stage, state.Frames) = (Stage.StartingBattle, 0);
            return;
        }

        if (++state.Frames >= OverworldLink.LinkupFrames)
        {
            _link.GiveUp(context, this, faded: false, musicStopped: false);
        }
    }

    private void StepStartingBattle(GuestContext context, BattleState state, bool cancel)
    {
        // The start task has set the battle opening: it opens this frame, and ends as an open battle does
        if ((Guest.Memory.Peek<uint>(_callback2) & ~1u) == _initBattle)
        {
            return;
        }

        bool timedOut = ++state.Frames >= OverworldLink.LinkupFrames;
        if (!cancel && !timedOut)
        {
            return;
        }

        // Destroy the task at once, so it can't start the battle while this waits for a fade
        if (state.TaskId != TaskNone)
        {
            _game.Functions.Call(context, "DestroyTask", state.TaskId);
            state.TaskId = TaskNone;
        }

        if (!_intro.Finish(context, state.OpeningShown) && !timedOut)
        {
            return;
        }

        bool fadeDone = (Guest.Memory.Peek<uint>(_paletteFade + OverworldLink.FadeActiveWord)
            & OverworldLink.FadeActiveBit) == 0;
        if (!fadeDone && !timedOut)
        {
            return;
        }

        _game.Functions.Call(context, "LoadPlayerParty");
        _intro.Clear();
        _link.GiveUp(context, this, faded: !state.OpeningShown, musicStopped: false);
        if (state.OpeningShown) // the Poké Balls covered the map, so it's drawn again
        {
            _game.Functions.Call(context, "CB2_ReturnToFieldFadeFromBlack");
        }
    }

    private void OnInitBattle(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage != Stage.StartingBattle)
        {
            return;
        }

        // The game clears the last battle's outcome only where the battle engine runs, which is the link's parent
        Guest.Memory.Write8(_battleOutcome, 0);
        state.Stage = Stage.InBattle;
        state.TaskId = TaskNone;
        _link.MarkOpen(this);
        state.Opened?.Invoke();
    }

    private void OnReturnFromCableClubBattle(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage != Stage.InBattle)
        {
            return;
        }

        state.Menu = OpenMenu.None;
        SetAskingForfeit(state, false);
        if (state.Choosing)
        {
            state.Choosing = false;
            Choosing?.Invoke(false);
        }

        state.Stage = Stage.Finished;

        byte raw = (byte)(Guest.Memory.Peek<byte>(_battleOutcome) & OutcomeMask);
        LinkBattleOutcome? outcome = raw switch
        {
            OutcomeWon => LinkBattleOutcome.Won,
            OutcomeLost => LinkBattleOutcome.Lost,
            OutcomeDrew => LinkBattleOutcome.Drew,
            _ => null,
        };
        if (outcome is { } value)
        {
            Finished?.Invoke(value);
        }
    }

    private void OnHandleTurnActionSelectionState(GuestContext context, Action next)
    {
        if (_states.Current.Stage == Stage.InBattle)
        {
            _question.Ask(next);
        }
        else
        {
            next();
        }
    }

    private void OnYesNoBox(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage != Stage.InBattle || _exit.IsActive)
        {
            return;
        }

        // PlayerHandleYesNoBox completes immediately for non-player-side battlers (src/battle_controller_player.c:2155)
        byte battler = (byte)(context.Argument(0) & 0xFF);
        if ((Guest.Memory.Peek<byte>(_battlerPositions + battler) & 1) != 0)
        {
            return;
        }

        OnMenuOpened(context, OpenMenu.YesNo);
        SetAskingForfeit(state, true);
    }

    private void SetAskingForfeit(BattleState state, bool asking)
    {
        if (state.AskingForfeit != asking)
        {
            state.AskingForfeit = asking;
            AskingForfeit?.Invoke(asking);
        }
    }

    // The action menu opened: the turn's choice has begun, and an action isn't final until it is confirmed
    private void OnChooseAction(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage == Stage.InBattle && !_exit.IsActive)
        {
            state.PickingAction = true;
        }

        OnMenuOpened(context, OpenMenu.Other);
    }

    private void OnMenuOpened(GuestContext context, OpenMenu menu)
    {
        var state = _states.Current;
        if (state.Stage != Stage.InBattle || _exit.IsActive)
        {
            return;
        }

        state.PlayerBattler = (byte)(context.Argument(0) & 0xFF);
        state.Menu = menu;
        if (!state.Choosing)
        {
            state.Choosing = true;
            Choosing?.Invoke(true);
        }
    }

    // The turn's choice is confirmed (src/battle_main.c, STATE_WAIT_ACTION_CONFIRMED_STANDBY)
    private void OnLinkStandbyMsg(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage != Stage.InBattle)
        {
            return;
        }

        state.PickingAction = false;
        if (state.Choosing)
        {
            state.Choosing = false;
            Choosing?.Invoke(false);
        }
    }

    private void OnControllerComplete(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage != Stage.InBattle || state.Menu == OpenMenu.None)
        {
            return;
        }

        byte battler = (byte)(context.Argument(0) & 0xFF);
        if (battler != state.PlayerBattler)
        {
            return;
        }

        // Yes to the forfeit question: A with the cursor on Yes (PlayerHandleYesNoInput handles A before B)
        bool gaveUp = !_exit.IsActive && state.Menu == OpenMenu.YesNo && Guest.Memory.Peek<byte>(_multiUsePlayerCursor) == 0
            && (Guest.Memory.Peek<ushort>(_newKeys) & KeyA) != 0;
        state.Menu = OpenMenu.None;
        SetAskingForfeit(state, false);

        // An action chosen in the action menu isn't final until the standby message; any other choice is
        if (state.Choosing && (!state.PickingAction || gaveUp))
        {
            state.Choosing = false;
            Choosing?.Invoke(false);
        }

        if (gaveUp)
        {
            GaveUp?.Invoke();
        }
    }
}
