using EmeraldExpansion.Sdk.World;
using ADMG101.ModApi.Link;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Link play, as one mod sees it (<see cref="ExpansionGame.Link"/>): the host's link session (cable, wireless adapter or hosted
/// stream), a way to end it, and the moments the game's own link workflows complete. It changes nothing in the game.
/// <para>
/// Two layers, kept apart. The <b>session</b> is the host's link port: <see cref="Session"/> and <see cref="SessionChanged"/>
/// come from the host (<see cref="ILinkSessionSource"/>) and say whether the other seats answered, not what the games do. The
/// <b>workflows</b> are the game's: a trade or a battle in the Cable Club or Direct Corner, which the SDK reports from the game
/// functions that complete them (<see cref="TradeCompleted"/>, <see cref="BattleEnded"/>, <see cref="LinkError"/>). A
/// workflow the game abandons without reaching that function raises nothing.
/// </para>
/// <para>
/// Retail-game compatibility is not offered: every seat runs this build with the same mods (the lobby admits no other).
/// </para>
/// </summary>
public sealed class ExpansionLink
{
    // CB2_ReturnFromCableClubBattle reads gSpecialVar_0x8004 as the Cable Club service: USING_SINGLE_BATTLE 1,
    // USING_DOUBLE_BATTLE 2 and USING_MULTI_BATTLE 5 (3 and 4 are the Trade Center and Record Corner), include/constants/cable_club.h
    private const int UsingSingleBattle = 1, UsingDoubleBattle = 2, UsingMultiBattle = 5;

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private readonly HashSet<string> _installed = new(StringComparer.Ordinal);
    private Action<LinkSessionInfo>? _sessionChanged;
    private Action<LinkTradeCompletedContext>? _tradeCompleted;
    private Action<LinkBattleEndedContext>? _battleEnded;
    private Action<GameEventContext>? _linkError;

    // Resolved when a workflow event is first subscribed, after the capability check
    private uint _callback2;
    private uint _updateLinkTrade;
    private uint _tradePositions;
    private uint _battleOutcome;
    private uint _service;
    private uint _wirelessCommType;

    internal ExpansionLink(ExpansionGame game)
    {
        _game = game;
    }

    /// <summary>
    /// The host's link session now; <see cref="LinkSessionInfo.None"/> when the game runs without link play or the host
    /// provides no session (a host from before link play, a test).
    /// </summary>
    public LinkSessionInfo Session => LinkSessionHub.Current;

    /// <summary>
    /// The host's link session changed: connecting, linked, lost, ended. Raised on the thread that changed it, which is not
    /// always the game's: do not call game functions from the handler; queue work with <see cref="ExpansionGame.RunAtFieldBoundary"/>.
    /// A mod that subscribes while it loads sees the session the host sets up as the game starts.
    /// </summary>
    public event Action<LinkSessionInfo>? SessionChanged
    {
        add
        {
            lock (_sync)
            {
                if (_sessionChanged is null && value is not null) LinkSessionHub.Changed += RaiseSessionChanged;
                _sessionChanged += value;
            }
        }
        remove
        {
            lock (_sync)
            {
                _sessionChanged -= value;
                if (_sessionChanged is null) LinkSessionHub.Changed -= RaiseSessionChanged;
            }
        }
    }

    /// <summary>
    /// Asks the host to end the link session, as pulling the cable or switching off the adapter would: at the end of the current
    /// frame the host unplugs the game's link port. This game and the other seats' games then show the game's own link error;
    /// nothing resumes and nothing is saved by this. Use it to cancel a session a mod decides must not go on.
    /// </summary>
    /// <param name="reason">Why, for the host log and <see cref="LinkSessionInfo.Detail"/>.</param>
    /// <returns>False when there is no active session (none, not linked, already lost or ended).</returns>
    public bool RequestEnd(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return LinkSessionHub.RequestEnd($"{_game.Mod.Manifest.Id}: {reason}");
    }

    /// <summary>
    /// A link trade swapped the two Pokémon: raised when <c>TradeMons</c> returns while the main callback is
    /// <c>CB2_UpdateLinkTrade</c>, the trade animation of the Cable Club and Direct Corner (in-game trades call <c>TradeMons</c>
    /// from their own callbacks and raise nothing). The Pokémon in the player's party is now the partner's.
    /// <para>
    /// Raised on each seat for its own side, before the game's link save: the save follows (<c>CB2_SaveAndEndTrade</c>, then
    /// <see cref="GameEvents.Saving"/>), and a link error between the two leaves the save without the trade. Trade evolutions run
    /// after this, on the received Pokémon. Union Room trades use the same animation callback and are expected to raise it; they
    /// were not run.
    /// </para>
    /// </summary>
    public event Action<LinkTradeCompletedContext>? TradeCompleted
    {
        add => Subscribe(ref _tradeCompleted, value, "TradeCompleted", () =>
        {
            BindMain();
            _updateLinkTrade = _game.Symbols.Address("CB2_UpdateLinkTrade") & ~1u;
            _tradePositions = _game.Symbols.Address("gSelectedTradeMonPositions");
            _game.Functions.Wrap("TradeMons", OnTradeMons);
        });
        remove => Unsubscribe(ref _tradeCompleted, value);
    }

    /// <summary>
    /// A Cable Club, Direct Corner or Union Room battle ended: raised when <c>CB2_ReturnFromCableClubBattle</c> starts, the
    /// callback a link battle returns to (the Union Room's <c>StartUnionRoomBattle</c> sets it too), with <c>gBattleOutcome</c> and
    /// the battle mode (single, double, multi) read from <c>gSpecialVar_0x8004</c>. The game then restores the party, updates the
    /// link battle records and saves.
    /// <para>
    /// For a Union Room battle the mode isn't reliable: the Union Room doesn't set <c>gSpecialVar_0x8004</c> for its battles, so
    /// it holds whatever an earlier script left there. Not raised when a link error ends the battle (<see cref="LinkError"/> is).
    /// <see cref="GameEvents.BattleEnded"/> is never raised for link battles.
    /// </para>
    /// </summary>
    public event Action<LinkBattleEndedContext>? BattleEnded
    {
        add => Subscribe(ref _battleEnded, value, "BattleEnded", () =>
        {
            _battleOutcome = _game.Symbols.Address("gBattleOutcome");
            _service = _game.Symbols.Address("gSpecialVar_0x8004");
            _wirelessCommType = _game.Symbols.Address("gWirelessCommType");
            _game.Functions.Hook("CB2_ReturnFromCableClubBattle", OnReturnFromCableClubBattle);
        });
        remove => Unsubscribe(ref _battleEnded, value);
    }

    /// <summary>
    /// The game gave up on the link: raised when <c>CB2_LinkError</c> starts, which every link workflow makes the main callback
    /// when the other side stops answering (a lost cable or adapter, a session the host ended), a transfer fails its check, or the
    /// wireless adapter reports an error. The game shows its link error screen next and, for wireless play, reloads the save.
    /// </summary>
    public event Action<GameEventContext>? LinkError
    {
        add => Subscribe(ref _linkError, value, "LinkError", () => _game.Functions.Hook("CB2_LinkError", OnLinkError));
        remove => Unsubscribe(ref _linkError, value);
    }

    /// <summary>The workflow events whose hooks are installed, for tests.</summary>
    internal IReadOnlyCollection<string> Installed
    {
        get
        {
            lock (_sync)
            {
                return [.. _installed];
            }
        }
    }

    private void BindMain() => _callback2 = _game.Layout.Access("Main", "callback2").AddressIn(_game.Symbols.Address("gMain"));

    private void RaiseSessionChanged(LinkSessionInfo session) => Volatile.Read(ref _sessionChanged)?.Invoke(session);

    // static void TradeMons(u8 playerPartyIdx, u8 partnerPartyIdx)
    private void OnTradeMons(GuestContext context, Action next)
    {
        if (Volatile.Read(ref _tradeCompleted) is null || (Guest.Memory.Peek<uint>(_callback2) & ~1u) != _updateLinkTrade)
        {
            next();
            return;
        }

        int playerSlot = (int)(context.Argument(0) & 0xFF);
        int partnerSlot = (int)(context.Argument(1) & 0xFF);
        // Slots beyond the party are the PC choice of in-game trades; the link animation passes party slots only
        bool partySlots = playerSlot < _game.Party.Capacity && partnerSlot < _game.EnemyParty.Capacity;
        var sent = partySlots ? _game.Party.Read(playerSlot) : null;
        var received = partySlots ? _game.EnemyParty.Read(partnerSlot) : null;
        next();
        // Both were read exactly when the slots are party slots
        if (Guest.Machine.IsUnwinding || sent is null || received is null || Volatile.Read(ref _tradeCompleted) is not { } handlers)
        {
            return;
        }

        var now = _game.Party.Read(playerSlot);
        handlers(new LinkTradeCompletedContext(_game, context, playerSlot, partnerSlot, sent, received, now,
            Guest.Memory.Peek<byte>(_tradePositions + 1) % _game.Party.Capacity == partnerSlot));
    }

    private void OnReturnFromCableClubBattle(GuestContext context)
    {
        if (Volatile.Read(ref _battleEnded) is not { } handlers)
        {
            return;
        }

        int outcome = Guest.Memory.Peek<byte>(_battleOutcome);
        var mode = BattleModeOf(Guest.Memory.Peek<ushort>(_service));
        handlers(new LinkBattleEndedContext(_game, context, outcome, mode, Guest.Memory.Peek<byte>(_wirelessCommType) != 0));
    }

    internal static LinkBattleMode BattleModeOf(int service) => service switch
    {
        UsingSingleBattle => LinkBattleMode.Single,
        UsingDoubleBattle => LinkBattleMode.Double,
        UsingMultiBattle => LinkBattleMode.Multi,
        _ => LinkBattleMode.Other,
    };

    private void OnLinkError(GuestContext context) => Volatile.Read(ref _linkError)?.Invoke(new GameEventContext(_game, context));

    private void Subscribe<T>(ref Action<T>? handlers, Action<T>? handler, string name, Action install)
    {
        if (handler is null)
        {
            return;
        }

        lock (_sync)
        {
            if (!_installed.Contains(name))
            {
                _game.RequireCapability(Capabilities.Link);
                install();
                _installed.Add(name);
            }

            handlers += handler;
        }
    }

    private void Unsubscribe<T>(ref Action<T>? handlers, Action<T>? handler)
    {
        if (handler is null)
        {
            return;
        }

        lock (_sync)
        {
            handlers -= handler;
        }
    }
}

/// <summary>The battle mode a Cable Club or Direct Corner battle was played in.</summary>
public enum LinkBattleMode
{
    /// <summary>A service the SDK does not name (the game set something else in <c>gSpecialVar_0x8004</c>).</summary>
    Other,
    /// <summary>A single battle (<c>USING_SINGLE_BATTLE</c>, 1).</summary>
    Single,
    /// <summary>A double battle (<c>USING_DOUBLE_BATTLE</c>, 2).</summary>
    Double,
    /// <summary>A multi battle (<c>USING_MULTI_BATTLE</c>, 5).</summary>
    Multi,
}

/// <summary>A link trade's swap. See <see cref="ExpansionLink.TradeCompleted"/>.</summary>
public sealed class LinkTradeCompletedContext : GameEventContext
{
    internal LinkTradeCompletedContext(ExpansionGame game, GuestContext guest, int playerSlot, int partnerSlot, PartyMon sent, PartyMon received,
        PartyMon now, bool matchesSelection)
        : base(game, guest)
    {
        PlayerSlot = playerSlot;
        PartnerSlot = partnerSlot;
        Sent = sent;
        Received = received;
        Swapped = now.Personality == received.Personality && now.OtId == received.OtId && now.Species == received.Species;
        MatchesSelection = matchesSelection;
    }

    /// <summary>The player's party slot that was traded, from 0.</summary>
    public int PlayerSlot { get; }

    /// <summary>The partner's party slot, from 0.</summary>
    public int PartnerSlot { get; }

    /// <summary>The player's Pokémon as it was before the swap.</summary>
    public PartyMon Sent { get; }

    /// <summary>The partner's Pokémon as it arrived, before the swap (the game then sets its friendship and mail).</summary>
    public PartyMon Received { get; }

    /// <summary>Whether the player's slot now holds the received Pokémon (same species, personality value and OT ID).</summary>
    public bool Swapped { get; }

    /// <summary>Whether the partner slot is the one both players chose (<c>gSelectedTradeMonPositions</c>).</summary>
    public bool MatchesSelection { get; }
}

/// <summary>A link battle's end. See <see cref="ExpansionLink.BattleEnded"/>.</summary>
public sealed class LinkBattleEndedContext : GameEventContext
{
    internal LinkBattleEndedContext(ExpansionGame game, GuestContext guest, int outcome, LinkBattleMode mode, bool isWireless)
        : base(game, guest)
    {
        Outcome = outcome;
        Mode = mode;
        IsWireless = isWireless;
    }

    /// <summary>
    /// <c>gBattleOutcome</c> for this player: <c>B_OUTCOME_WON</c> 1, <c>B_OUTCOME_LOST</c> 2, <c>B_OUTCOME_DREW</c> 3, or
    /// <c>B_OUTCOME_FORFEITED</c> 9, possibly with <c>B_OUTCOME_LINK_BATTLE_RAN</c> (128) set (include/constants/battle.h).
    /// </summary>
    public int Outcome { get; }

    /// <summary>Single, double or multi.</summary>
    public LinkBattleMode Mode { get; }

    /// <summary>Whether it was played through the wireless adapter (<c>gWirelessCommType</c>), not a cable.</summary>
    public bool IsWireless { get; }
}

/// <summary>
/// The host's link session, shared by every mod's <see cref="ExpansionLink"/>: the SDK's plugin hands it over as the
/// relocations freeze (<see cref="ExpansionSdk.ProvideLinkSession"/>), after mods subscribed while they loaded.
/// </summary>
internal static class LinkSessionHub
{
    private static ILinkSessionSource? s_source;

    public static event Action<LinkSessionInfo>? Changed;

    public static LinkSessionInfo Current => Volatile.Read(ref s_source)?.Current ?? LinkSessionInfo.None;

    public static void Attach(ILinkSessionSource source)
    {
        var previous = Interlocked.Exchange(ref s_source, source);
        if (previous is not null) previous.Changed -= Forward;
        source.Changed += Forward;
        Forward(source.Current);
    }

    public static bool RequestEnd(string reason) => Volatile.Read(ref s_source)?.RequestEnd(reason) ?? false;

    private static void Forward(LinkSessionInfo session) => Changed?.Invoke(session);
}
