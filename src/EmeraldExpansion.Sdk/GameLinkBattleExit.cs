namespace EmeraldExpansion.Sdk;

/// <summary>
/// Takes one game out of an open link battle at once with a server-chosen outcome, following
/// <c>CB2_QuitRecordedBattle</c> (src/battle_main.c:1782-1809): suppresses link errors while the two games close
/// independently, backs out of any open party/bag/summary sub-screen to <c>BattleMainCB2</c>, writes
/// <c>gBattleOutcome</c>, fades to black into <c>CB2_QuitRecordedBattle</c>, and closes the link when the fade finishes.
/// The game goes on to <c>CB2_ReturnFromCableClubBattle</c>, which restores the party and bag, updates the records,
/// saves, and returns to the field. Stepped from <see cref="IOverworldLinkOwner.OnFrame"/>.
/// </summary>
internal sealed class GameLinkBattleExit
{
    // include/task.h:8-24: TaskFunc (4) + isActive/prev/next/priority (4) + s16 data[16] (32) + u32 contentIds[6] (24) = 64 bytes
    private const uint TaskSize = 64;
    private const byte TaskNone = 0xFF;

    // include/palette.h:16-20; include/constants/rgb.h
    private const uint PalettesAll = 0xFFFFFFFFu;
    private const uint RgbBlack = 0;

    // include/gba/io_reg.h:704
    private const ushort KeyB = 0x0002;

    // Press B every few frames rather than every frame when backing out of sub-screens (bag, summary, etc.)
    private const int PressBInterval = 4;

    // Every wait is bounded to 600 frames so a battle that cannot exit fails as LinkError rather than hanging
    internal const int MaxWaitFrames = 600;

    private readonly ExpansionGame _game;
    private readonly uint _callback2, _newKeys, _paletteFade, _battleOutcome;
    private readonly uint _tasks, _chooseMonInputTask, _closePartyMenu;
    private readonly uint _battleMainCB2, _quitRecordedBattle;
    private readonly PerMachine<ExitState> _states = new();

    private enum Stage
    {
        None,
        ReturningToBattle,
        WaitingForFadeClear,
        FadingOut,
        WaitingForReturn,
    }

    private sealed class ExitState
    {
        internal Stage Stage;
        internal byte Outcome;
        internal int Frames;
        internal bool LinkErrorSuppressed;
    }

    public GameLinkBattleExit(ExpansionGame game)
    {
        _game = game;
        uint main = game.Symbols.Address("gMain");
        _callback2 = game.Layout.Access("Main", "callback2").AddressIn(main);
        _newKeys = game.Layout.Access("Main", "newKeys").AddressIn(main);
        _paletteFade = game.Symbols.Address("gPaletteFade");
        _battleOutcome = game.Symbols.Address("gBattleOutcome");
        _tasks = game.Symbols.Address("gTasks");
        _chooseMonInputTask = game.Symbols.Address("Task_HandleChooseMonInput") | 1;
        _closePartyMenu = game.Symbols.Address("Task_ClosePartyMenu") | 1;
        _battleMainCB2 = game.Symbols.Address("BattleMainCB2") & ~1u;
        _quitRecordedBattle = game.Symbols.Address("CB2_QuitRecordedBattle") | 1;
    }

    internal bool IsActive => _states.Current.Stage != Stage.None;

    internal void Begin(byte outcome)
    {
        var state = _states.Current;
        (state.Stage, state.Outcome, state.Frames) = (Stage.ReturningToBattle, outcome, 0);
    }

    /// <summary>
    /// Clears exit state and restores <c>SetSuppressLinkErrorMessage(0)</c> if it had been set (skipped when
    /// <paramref name="context"/> is null, e.g. on reset).
    /// </summary>
    internal void Reset(GuestContext? context)
    {
        var state = _states.Current;
        if (state.LinkErrorSuppressed)
        {
            state.LinkErrorSuppressed = false;
            if (context is not null)
            {
                _game.Functions.Call(context, "SetSuppressLinkErrorMessage", 0);
            }
        }

        (state.Stage, state.Outcome, state.Frames) = (Stage.None, 0, 0);
    }

    /// <summary>
    /// Advances the battle exit by one frame. Returns <c>true</c> if any wait exceeded <see cref="MaxWaitFrames"/> so the
    /// caller can fail the link session as <see cref="OverworldLinkEnd.LinkError"/>.
    /// </summary>
    internal bool Step(GuestContext context)
    {
        var state = _states.Current;
        if (state.Stage == Stage.None)
        {
            return false;
        }

        if (!state.LinkErrorSuppressed)
        {
            _game.Functions.Call(context, "SetSuppressLinkErrorMessage", 1);
            state.LinkErrorSuppressed = true;
        }

        switch (state.Stage)
        {
            case Stage.ReturningToBattle:
                if (IsOnBattleScreen())
                {
                    (state.Stage, state.Frames) = (Stage.WaitingForFadeClear, 0);
                    return StepWaitingForFadeClear(context, state);
                }

                if (++state.Frames > MaxWaitFrames)
                {
                    return true;
                }

                byte taskId = (byte)(_game.Functions.Call(context, "FindTaskIdByFunc", _chooseMonInputTask).Value & 0xFF);
                if (taskId != TaskNone)
                {
                    Guest.Memory.Write32(_tasks + taskId * TaskSize, _closePartyMenu);
                }
                else if ((state.Frames - 1) % PressBInterval == 0)
                {
                    Guest.Memory.Write16(_newKeys, KeyB);
                }

                return false;

            case Stage.WaitingForFadeClear:
                return StepWaitingForFadeClear(context, state);

            case Stage.FadingOut:
                if (!IsFadeActive())
                {
                    _game.Functions.Call(context, "CloseLink");
                    (state.Stage, state.Frames) = (Stage.WaitingForReturn, 0);
                    return false;
                }

                return ++state.Frames > MaxWaitFrames;

            case Stage.WaitingForReturn:
                return ++state.Frames > MaxWaitFrames;

            default:
                return false;
        }
    }

    private bool StepWaitingForFadeClear(GuestContext context, ExitState state)
    {
        if (!IsOnBattleScreen() || IsFadeActive())
        {
            return ++state.Frames > MaxWaitFrames;
        }

        Guest.Memory.Write8(_battleOutcome, state.Outcome);
        // The battle engine (callback1) stops here, so it can't change the outcome during the fade; CB2_QuitRecordedBattle
        // puts the field's callback1 back
        _game.Functions.Call(context, "SetMainCallback1", 0);
        _game.Functions.Call(context, "ResetPaletteFadeControl");
        _game.Functions.Call(context, "BeginNormalPaletteFade", PalettesAll, 0, 0, 16, RgbBlack);
        _game.Functions.Call(context, "SetMainCallback2", _quitRecordedBattle);
        (state.Stage, state.Frames) = (Stage.FadingOut, 0);
        return false;
    }

    private bool IsOnBattleScreen() => (Guest.Memory.Peek<uint>(_callback2) & ~1u) == _battleMainCB2;

    private bool IsFadeActive() =>
        (Guest.Memory.Peek<uint>(_paletteFade + OverworldLink.FadeActiveWord) & OverworldLink.FadeActiveBit) != 0;
}
