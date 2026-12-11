namespace EmeraldExpansion.Sdk;

/// <summary>How an overworld link session (<see cref="OverworldLink"/>) ended.</summary>
internal enum OverworldLinkEnd
{
    Returned,
    NotLinked,
    LinkError,
}

/// <summary>The trade- or battle-specific steps that run once <see cref="OverworldLink"/> has linked the two games.</summary>
internal interface IOverworldLinkOwner
{
    /// <summary>Called right after <c>SaveLinkPlayers</c> once both games have exchanged link player data.</summary>
    void OnLinked(GuestContext context);

    /// <summary>Called once a frame, before the frame's callbacks run, while the session is starting or open.</summary>
    void OnFrame(GuestContext context, bool cancel);

    /// <summary>Called once when the session ends (returned to the field, gave up, link error, or reset).</summary>
    void OnEnded(OverworldLinkEnd end, GuestContext? context);
}

/// <summary>
/// The linkup, give-up, return-to-field, continue-warp, link-error and reset handling shared by overworld link trades
/// (<see cref="GameLinkTrades"/>) and overworld link battles (<see cref="GameLinkBattles"/>). One instance belongs to
/// each <see cref="ExpansionGame"/>, so a game runs one link session at a time, trade or battle. The hooks go in when the
/// first session starts, so a game that never links this way carries none.
/// </summary>
internal sealed class OverworldLink
{
    // include/constants/field_weather.h:30-31
    internal const uint FadeFromBlack = 0, FadeToBlack = 1;

    // How long a game waits for its partner to link, from its own idle boundary, and then for each post-linkup step: ten
    // seconds each, the club's own timeout once the players are connected (TryLinkTimeout, src/cable_club.c:559-569)
    internal const int LinkupFrames = 600;

    // include/palette.h:57-68: gPaletteFade.active is bit 31 of the u32 at offset 12, after the u32 bitfields weight (9),
    // delayCounter (6), y (5), targetY (5) and multipurpose2 (6). PaletteFadeActive, which reads it, is inlined in the build,
    // and the descriptor has no PaletteFadeControl, so the bit is read here; if a build moves it, the fade's own limit
    // still ends the session as not linked.
    internal const uint FadeActiveWord = 12;
    internal const uint FadeActiveBit = 1u << 31;

    private readonly ExpansionGame _game;
    private readonly uint _linkType, _received, _localId, _fieldCount, _overworld;
    private readonly PerMachine<Session> _sessions = new();
    private readonly Lock _sync = new();
    private bool _hooked;

    private enum Phase
    {
        None,
        Waiting,
        Linking,
        Starting,
        Open,
        Returning,
    }

    private sealed class Session
    {
        internal Phase Phase;
        internal ushort LinkType;
        internal int Frames;
        internal bool Advanced;

        // A cancel asked for before the trade screens or battle open: the next frame's step closes the link (it needs a
        // guest context)
        internal bool Cancel;
        internal IOverworldLinkOwner? Owner;
    }

    public OverworldLink(ExpansionGame game)
    {
        _game = game;
        _linkType = game.Symbols.Address("gLinkType");
        _received = game.Symbols.Address("gReceivedRemoteLinkPlayers");
        _localId = game.Symbols.Address("gLocalLinkPlayerId");
        _fieldCount = game.Symbols.Address("gFieldLinkPlayerCount");
        _overworld = game.Symbols.Address("CB1_Overworld") | 1;
    }

    /// <summary>Starts a link session at the next idle field boundary with <paramref name="linkType"/>.</summary>
    /// <exception cref="InvalidOperationException">A link trade or battle is already under way in this game.</exception>
    public void Start(ushort linkType, IOverworldLinkOwner owner)
    {
        Hook();
        var session = _sessions.Current;
        if (session.Phase != Phase.None)
        {
            throw new InvalidOperationException("A link trade or battle is already under way in this game.");
        }

        (session.Phase, session.LinkType, session.Owner, session.Frames, session.Advanced, session.Cancel) =
            (Phase.Waiting, linkType, owner, 0, false, false);
        _game.RunAtFieldBoundary(Begin);
    }

    /// <summary>Cancels a session owned by <paramref name="owner"/> that has not opened yet.</summary>
    public bool Cancel(IOverworldLinkOwner owner)
    {
        var session = _sessions.Current;
        if (!ReferenceEquals(session.Owner, owner))
        {
            return false;
        }

        switch (session.Phase)
        {
            case Phase.Waiting:
                End(session, OverworldLinkEnd.NotLinked, context: null);
                return true;
            case Phase.Linking or Phase.Starting:
                session.Cancel = true;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Marks the session as open (trade screens or battle reached); cancels no longer apply.</summary>
    public void MarkOpen(IOverworldLinkOwner owner)
    {
        var session = _sessions.Current;
        if (ReferenceEquals(session.Owner, owner) && session.Phase == Phase.Starting)
        {
            session.Phase = Phase.Open;
        }
    }

    /// <summary>Whether <paramref name="owner"/> currently has an open session.</summary>
    public bool IsOpen(IOverworldLinkOwner owner)
    {
        var session = _sessions.Current;
        return ReferenceEquals(session.Owner, owner) && session.Phase == Phase.Open;
    }

    /// <summary>
    /// Closes the link, fades back in if it had faded, restarts map music if stopped, unlocks controls and ends as
    /// <see cref="OverworldLinkEnd.NotLinked"/>, as the club leaves a player whose linkup was cancelled.
    /// </summary>
    public void GiveUp(GuestContext context, IOverworldLinkOwner owner, bool faded, bool musicStopped)
    {
        var session = _sessions.Current;
        if (ReferenceEquals(session.Owner, owner))
        {
            GiveUpCore(context, session, faded, musicStopped);
        }
    }

    /// <summary>
    /// Fails an active session owned by <paramref name="owner"/>: closes the link, clears <c>gLinkType</c> and ends as
    /// <see cref="OverworldLinkEnd.LinkError"/>.
    /// </summary>
    public void Fail(GuestContext context, IOverworldLinkOwner owner)
    {
        var session = _sessions.Current;
        if (ReferenceEquals(session.Owner, owner))
        {
            session.Cancel = false;
            _game.Functions.Call(context, "CloseLink");
            Guest.Memory.Write16(_linkType, 0);
            End(session, OverworldLinkEnd.LinkError, context);
        }
    }

    // The hooks overworld link sessions need, once, owned by the SDK's mod
    private void Hook()
    {
        lock (_sync)
        {
            if (_hooked)
            {
                return;
            }

            _game.Functions.Hook(FieldBoundary.BoundaryFunction, Step);
            _game.Functions.Wrap("CB2_ReturnToFieldFromMultiplayer", OnReturnFromMultiplayer);
            _game.Functions.Wrap("SetContinueGameWarpStatusToDynamicWarp", OnSetContinueWarp);
            _game.Functions.Hook("CB2_LinkError", OnLinkError);
            _game.Mod.Resetting += OnReset;
            _hooked = true;
        }
    }

    // At an idle field boundary: the club's linkup, without its window or its save
    private void Begin(GuestContext context)
    {
        var session = _sessions.Current;
        if (session.Phase != Phase.Waiting)
        {
            return;
        }

        _game.Functions.Call(context, "LockPlayerFieldControls");
        Guest.Memory.Write16(_linkType, session.LinkType);
        _game.Functions.Call(context, "OpenLinkTimed");
        _game.Functions.Call(context, "ResetLinkPlayerCount");
        _game.Functions.Call(context, "ResetLinkPlayers");
        (session.Phase, session.Frames, session.Cancel) = (Phase.Linking, 0, false);
    }

    // Once a frame, before the frame's callbacks run: the steps that wait for the partner or drive the active session
    private void Step(GuestContext context)
    {
        var session = _sessions.Current;
        switch (session.Phase)
        {
            case Phase.Linking:
                StepLinking(context, session);
                break;
            case Phase.Starting or Phase.Open:
                session.Owner?.OnFrame(context, session.Cancel);
                break;
        }
    }

    private void StepLinking(GuestContext context, Session session)
    {
        if (session.Cancel)
        {
            GiveUpCore(context, session, faded: false, musicStopped: false);
            return;
        }

        session.Frames++;
        uint players = _game.Functions.Call(context, "GetLinkPlayerCount_2").Value & 0xFF;
        if (players >= 2 && !session.Advanced && (_game.Functions.Call(context, "IsLinkMaster").Value & 0xFF) != 0)
        {
            _game.Functions.Call(context, "CheckShouldAdvanceLinkState");
            session.Advanced = true;
        }

        if (Guest.Memory.Peek<byte>(_received) != 0
            && (_game.Functions.Call(context, "IsLinkPlayerDataExchangeComplete").Value & 0xFF) != 0)
        {
            uint count = _game.Functions.Call(context, "GetLinkPlayerCount_2").Value & 0xFF;
            Guest.Memory.Write8(_fieldCount, (byte)count);
            Guest.Memory.Write8(_localId, (byte)(_game.Functions.Call(context, "GetMultiplayerId").Value & 0xFF));
            _game.Functions.Call(context, "SaveLinkPlayers", count);
            (session.Phase, session.Frames) = (Phase.Starting, 0);
            session.Owner?.OnLinked(context);
            return;
        }

        if (session.Frames >= LinkupFrames)
        {
            GiveUpCore(context, session, faded: false, musicStopped: false);
        }
    }

    // The session never reached its screens: the link closes, the screen fades back in if it had faded, and the player has
    // their controls back, as the club leaves a player whose linkup was cancelled
    private void GiveUpCore(GuestContext context, Session session, bool faded, bool musicStopped)
    {
        session.Cancel = false;
        _game.Functions.Call(context, "CloseLink");
        Guest.Memory.Write16(_linkType, 0);
        if (faded)
        {
            _game.Functions.Call(context, "FadeScreen", FadeFromBlack, 0);
        }

        // The map's own music again, as the field plays it on a map load
        if (musicStopped)
        {
            _game.Functions.Call(context, "Overworld_ResetMapMusic");
            _game.Functions.Call(context, "Overworld_PlaySpecialMapMusic");
        }

        _game.Functions.Call(context, "UnlockPlayerFieldControls");
        End(session, OverworldLinkEnd.NotLinked, context);
    }

    // Both players left the trade or battle: during an overworld link session, back to the normal field where the player
    // stood
    private void OnReturnFromMultiplayer(GuestContext context, Action next)
    {
        var session = _sessions.Current;
        if (session.Phase != Phase.Open)
        {
            next();
            return;
        }

        session.Phase = Phase.Returning;
        _game.Functions.Call(context, "StopMapMusic");
        _game.Functions.Call(context, "SetMainCallback1", _overworld);
        _game.Functions.Call(context, "ResetAllMultiplayerState");
        _game.Functions.Call(context, "ScriptContext_Init");
        _game.Functions.Call(context, "UnlockPlayerFieldControls");
        _game.Functions.Call(context, "CB2_ReturnToFieldFadeFromBlack");
        _game.RunAtFieldBoundary(ctx =>
        {
            if (_sessions.Current.Phase == Phase.Returning)
            {
                End(_sessions.Current, OverworldLinkEnd.Returned, ctx);
            }
        });
    }

    // The trade's or battle's save: outside the club, continuing it starts where the player stood
    private void OnSetContinueWarp(GuestContext context, Action next)
    {
        if (_sessions.Current.Phase is Phase.None or Phase.Waiting)
        {
            next();
        }
    }

    private void OnLinkError(GuestContext context)
    {
        var session = _sessions.Current;
        if (session.Phase is not (Phase.None or Phase.Waiting))
        {
            End(session, OverworldLinkEnd.LinkError, context);
        }
    }

    // A reset drops the session: the game starts over from its save
    private void OnReset()
    {
        var session = _sessions.Current;
        if (session.Phase != Phase.None)
        {
            End(session, OverworldLinkEnd.LinkError, context: null);
        }
    }

    private static void End(Session session, OverworldLinkEnd end, GuestContext? context)
    {
        var owner = session.Owner;
        (session.Phase, session.Owner, session.Cancel) = (Phase.None, null, false);
        owner?.OnEnded(end, context);
    }
}
