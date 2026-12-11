namespace EmeraldExpansion.Sdk;

/// <summary>
/// Link trades started from the overworld (<see cref="IGameLinkTrades"/>), for a host that plugs the cable into both games
/// itself. It does what the Cable Club does before and after its Trade Center, with the game's own functions and nothing on
/// screen of its own (src/cable_club.c, src/trade.c, src/overworld.c):
/// <list type="bullet">
/// <item>at the next idle field boundary it locks the player's controls, sets <c>gLinkType</c> to
/// <c>LINKTYPE_TRADE_SETUP</c> (both games must agree on it) and opens the link with the club's linkup steps:
/// <c>OpenLinkTimed</c>, <c>ResetLinkPlayerCount</c>, <c>ResetLinkPlayers</c>, the master's
/// <c>CheckShouldAdvanceLinkState</c> once both are connected, then the link player exchange
/// (<c>IsLinkPlayerDataExchangeComplete</c>), <c>gLocalLinkPlayerId</c>, <c>gFieldLinkPlayerCount</c> and
/// <c>SaveLinkPlayers</c>, which the trade menu checks its partner against (Task_LinkupStart and its follow-ups);</item>
/// <item>then it starts the trade as <c>Task_StartWiredTrade</c> does once the players are seated: fade to black (waiting
/// for <c>gPaletteFade.active</c> to clear), stop sending keys, clear the trade selection, stop the music, close the link,
/// and <c>CB2_StartCreateTradeMenu</c>, which opens the link again itself;</item>
/// <item>when both players cancel, the trade leaves through <c>CB2_ReturnToFieldFromMultiplayer</c>, the Cable Club's
/// linked overworld. During an overworld trade that call comes back to the normal field instead:
/// <c>CB1_Overworld</c> first (the trade menu's <c>CB1_UpdateLink</c> is still set, over freed menu memory), the script
/// context reset, controls unlocked, and <c>CB2_ReturnToFieldFadeFromBlack</c>, at the player's own map and
/// position;</item>
/// <item>the trade's save points "continue" at <c>dynamicWarp</c> (<c>SetContinueGameWarpStatusToDynamicWarp</c>, the
/// Pokémon Center door in the club); during an overworld trade that is skipped, so continuing the save starts where the
/// player stood.</item>
/// </list>
/// The linkup leaves out the club's windows, its A-button confirmation and its trainer-card exchange. Each game waits
/// <see cref="OverworldLink.LinkupFrames"/> for the partner from its own idle boundary, and as long again for the fade and
/// the close; past either, it closes the link, fades back in if it had faded, plays the map's music again if it had
/// stopped it, gives the player their controls back and ends the trade as <see cref="LinkTradeEnd.NotLinked"/>, as
/// <see cref="CancelTrade"/> does. A link error (<c>CB2_LinkError</c>) or a reset ends it as
/// <see cref="LinkTradeEnd.LinkError"/>. The link's hooks go in when the first trade or battle starts
/// (<see cref="OverworldLink"/>), and the swap's hook when the first <see cref="Swapped"/> handler subscribes.
/// </summary>
internal sealed class GameLinkTrades : IGameLinkTrades, IOverworldLinkOwner
{
    // include/link.h:88
    private const ushort LinkTypeTradeSetup = 0x1133;

    private readonly ExpansionGame _game;
    private readonly OverworldLink _link;
    private readonly uint _received, _selected, _paletteFade, _tradeMenu;
    private readonly PerMachine<TradeState> _states = new();
    private readonly Lock _sync = new();
    private Action<LinkTradeSwap>? _swapped;
    private bool _swapHooked;

    private enum Stage
    {
        None,
        Fading,
        Closing,
        Trading,
    }

    private sealed class TradeState
    {
        internal Stage Stage;
        internal int Frames;

        // Whether the trade's start stopped the map music, which a give-up then starts again
        internal bool MusicStopped;
        internal Action<LinkTradeEnd>? Ended;
        internal Action? Opened;
    }

    /// <exception cref="InvalidOperationException">The build lacks something the trades need (<see cref="Capabilities.LinkTrades"/>).</exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public GameLinkTrades(ExpansionGame game)
    {
        game.RequireCapability(Capabilities.LinkTrades);
        _game = game;
        _link = game.OverworldLink;
        _received = game.Symbols.Address("gReceivedRemoteLinkPlayers");
        _selected = game.Symbols.Address("gSelectedTradeMonPositions");
        _paletteFade = game.Symbols.Address("gPaletteFade");
        _tradeMenu = game.Symbols.Address("CB2_StartCreateTradeMenu") | 1;
    }

    /// <inheritdoc/>
    public event Action<LinkTradeSwap>? Swapped
    {
        add
        {
            lock (_sync)
            {
                if (!_swapHooked && value is not null)
                {
                    _game.Link.TradeCompleted += OnTradeCompleted;
                    _swapHooked = true;
                }

                _swapped += value;
            }
        }

        remove
        {
            lock (_sync)
            {
                _swapped -= value;
            }
        }
    }

    /// <inheritdoc/>
    public void StartTrade(int seat, Action opened, Action<LinkTradeEnd> ended)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seat);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(seat, 1);
        ArgumentNullException.ThrowIfNull(opened);
        ArgumentNullException.ThrowIfNull(ended);
        var state = _states.Current;
        _link.Start(LinkTypeTradeSetup, this);
        (state.Stage, state.Frames, state.MusicStopped, state.Opened, state.Ended) =
            (Stage.None, 0, false, opened, ended);
    }

    /// <inheritdoc/>
    public bool CancelTrade() => _link.Cancel(this);

    void IOverworldLinkOwner.OnLinked(GuestContext context)
    {
        var state = _states.Current;
        _game.Functions.Call(context, "FadeScreen", OverworldLink.FadeToBlack, 0);
        _game.Functions.Call(context, "ClearLinkCallback_2");
        (state.Stage, state.Frames) = (Stage.Fading, 0);
    }

    void IOverworldLinkOwner.OnFrame(GuestContext context, bool cancel)
    {
        var state = _states.Current;
        switch (state.Stage)
        {
            case Stage.Closing when cancel:
                GiveUp(context, state, faded: true);
                break;
            case Stage.Fading:
                // A cancel waits for the fade to finish: the game starts no fade back in while one is running
                bool fadeDone = (Guest.Memory.Peek<uint>(_paletteFade + OverworldLink.FadeActiveWord)
                    & OverworldLink.FadeActiveBit) == 0;
                if (fadeDone && cancel)
                {
                    GiveUp(context, state, faded: true);
                }
                else if (fadeDone)
                {
                    Guest.Memory.Write8(_selected, 0);
                    Guest.Memory.Write8(_selected + 1, 0);
                    _game.Functions.Call(context, "m4aMPlayAllStop");
                    _game.Functions.Call(context, "SetCloseLinkCallback");
                    (state.Stage, state.MusicStopped) = (Stage.Closing, true);
                }
                else if (++state.Frames >= OverworldLink.LinkupFrames)
                {
                    GiveUp(context, state, faded: true);
                }

                break;
            case Stage.Closing:
                if (Guest.Memory.Peek<byte>(_received) == 0)
                {
                    state.Stage = Stage.Trading;
                    _link.MarkOpen(this);
                    _game.Functions.Call(context, "SetMainCallback2", _tradeMenu);
                    state.Opened?.Invoke();
                }
                else if (++state.Frames >= OverworldLink.LinkupFrames)
                {
                    GiveUp(context, state, faded: true);
                }

                break;
        }
    }

    void IOverworldLinkOwner.OnEnded(OverworldLinkEnd end, GuestContext? context)
    {
        var state = _states.Current;
        var ended = state.Ended;
        (state.Stage, state.MusicStopped, state.Opened, state.Ended) = (Stage.None, false, null, null);
        ended?.Invoke(end switch
        {
            OverworldLinkEnd.Returned => LinkTradeEnd.Returned,
            OverworldLinkEnd.NotLinked => LinkTradeEnd.NotLinked,
            _ => LinkTradeEnd.LinkError,
        });
    }

    private void GiveUp(GuestContext context, TradeState state, bool faded)
    {
        bool musicStopped = state.MusicStopped;
        state.MusicStopped = false;
        _link.GiveUp(context, this, faded, musicStopped);
    }

    private void OnTradeCompleted(LinkTradeCompletedContext context) =>
        Volatile.Read(ref _swapped)?.Invoke(new LinkTradeSwap(Traded(context.Sent), Traded(context.Received)));

    private static TradedMon Traded(World.PartyMon mon) => new(mon.Species, mon.Personality, mon.OtId, mon.SpeciesName);
}
