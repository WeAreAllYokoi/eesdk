namespace EmeraldExpansion.Sdk;

/// <summary>
/// The moments worth saving at once (<see cref="IGameSaveMoments"/>): the end of a battle
/// (<see cref="GameEvents.BattleEnded"/>), whose detail is its outcome as the battle leaves it in <c>gSpecialVar_Result</c>,
/// so a catch ends as <c>caught</c>; and a badge (<c>FlagSet</c> or <c>FlagToggle</c> setting one of the <c>NUM_BADGES</c> flags
/// from <c>FLAG_BADGE01_GET</c>), whose detail is the flag's name. Link battles raise no <see cref="GameEvents.BattleEnded"/>,
/// so they raise no moment. The hooks are installed when the first handler subscribes, so a game nobody listens to for moments
/// carries no hook of this.
/// <para>
/// Badges don't come from <see cref="GameEvents.FlagChanged"/>, which calls the game's <c>FlagGet</c> around every call that
/// sets, clears or toggles a flag outside <c>SaveBlock1</c>. Those calls take emulated time and write to the game's stack, so a
/// game a server listens to would not run exactly as it does on its own.
/// </para>
/// </summary>
internal sealed class GameSaveMoments : IGameSaveMoments
{
    // include/constants/battle.h:146-155, B_OUTCOME_WON to B_OUTCOME_MON_TELEPORTED
    private static readonly string[] Outcomes =
        ["none", "won", "lost", "drew", "ran", "player-teleported", "mon-fled", "caught", "no-safari-balls", "forfeited", "mon-teleported"];

    private readonly ExpansionGame _game;
    private readonly uint _result;
    private readonly uint _firstBadge;
    private readonly uint _badges;
    private readonly Lock _sync = new();
    private Action<GameSaveMoment>? _moment;
    private bool _hooked;

    /// <exception cref="InvalidOperationException">The build lacks something the moments need (<see cref="Capabilities.GameSaveMoments"/>).</exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public GameSaveMoments(ExpansionGame game)
    {
        game.RequireCapability(Capabilities.GameSaveMoments);
        _game = game;
        _result = game.Symbols.Address("gSpecialVar_Result");
        _firstBadge = game.Flags.IdOf("FLAG_BADGE01_GET");
        _badges = checked((uint)game.Layout.Constant("NUM_BADGES"));
    }

    /// <inheritdoc/>
    public event Action<GameSaveMoment>? Moment
    {
        add
        {
            lock (_sync)
            {
                _moment += value;
                if (!_hooked && value is not null)
                {
                    _game.Events.BattleEnded += OnBattleEnded;
                    _game.Functions.Wrap("FlagSet", (context, next) => OnFlagSetter("FlagSet", context, next));
                    _game.Functions.Wrap("FlagToggle", (context, next) => OnFlagSetter("FlagToggle", context, next));
                    _hooked = true;
                }
            }
        }

        remove
        {
            lock (_sync)
            {
                _moment -= value;
            }
        }
    }

    private void OnBattleEnded(GameEventContext context)
    {
        // gSpecialVar_Result is a u32 in ADMG-101's Expansion builds and a u16 upstream; an outcome fits the low half of either
        uint outcome = Guest.Memory.Peek<ushort>(_result);
        Raise(new GameSaveMoment(GameSaveMomentKind.BattleEnded, outcome < Outcomes.Length ? Outcomes[outcome] : $"outcome {outcome}"));
    }

    private void OnFlagSetter(string function, GuestContext context, Action next)
    {
        // Only a badge is read: its flag is in SaveBlock1, so reading it calls no game function
        uint id = context.Argument(0) & _game.Events.ArgumentMask(function, 0);
        if (id - _firstBadge >= _badges || !_game.Flags.TryRead(context, id, out bool before))
        {
            next();
            return;
        }

        next();
        if (!before && !Guest.Machine.IsUnwinding && _game.Flags.TryRead(context, id, out bool after) && after)
        {
            Raise(new GameSaveMoment(GameSaveMomentKind.BadgeEarned, _game.Ids.Flags.NameOf((int)id) ?? $"flag 0x{id:X}"));
        }
    }

    private void Raise(GameSaveMoment moment) => Volatile.Read(ref _moment)?.Invoke(moment);
}
