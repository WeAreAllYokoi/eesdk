using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.World;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Moments of the game your mod can listen for. Each event hooks one or more game functions, through your mod's own
/// <see cref="Mod"/>, the first time your mod subscribes to it; until then it costs the game nothing. The hooks belong to your
/// mod like any other: they join the hook chains of those functions, the mod runtime takes them back if your mod fails to
/// load, and what a handler throws is blamed on your mod. Unsubscribing stops your handler; the hook stays until your mod
/// is unloaded and then only checks that nobody listens.
/// <para>
/// Each event needs its SDK capability (<see cref="Capabilities"/>): the first subscription checks it before anything is
/// hooked and throws, naming the missing item, when the running build lacks it (or has no API descriptor and the event needs
/// one). Getting <see cref="ExpansionGame.Events"/> never throws; only subscribing does.
/// </para>
/// <para>
/// Handlers run on the game thread, inside the game function the event comes from, and get a <see cref="GameEventContext"/>
/// whose <see cref="GameEventContext.Guest"/> is valid only while the handler runs. Call game functions through it
/// (<see cref="IGameFunctions.Call"/>, <see cref="ExpansionFlags.Get"/>); for anything that changes gameplay state outside
/// the moment itself, queue it with <see cref="ExpansionGame.RunAtFieldBoundary"/>.
/// </para>
/// <para>
/// <b>Exceptions: fail-stop.</b> A handler that throws is not caught, skipped or disabled. The exception leaves the game
/// function the event was raised from, the mod runtime records your mod as the one at fault (with the function's name),
/// and the host stops the game, as for any other hook of your mod. Handlers after the failing one, of your mod or later
/// in the same event, do not run for that occurrence. No event isolates handler failures: every event is raised in the
/// middle of a game function whose callers go on to use what it did, and a handler may already have changed game state
/// (called <c>FlagSet</c>, written memory) before it threw, so carrying on with the handler disabled could leave the game
/// in a state it never reaches by itself. Catch inside your handler what you can recover from.
/// </para>
/// <para>
/// A named function is hookable, and every call of it reaches the hook; what the game does without calling it does not.
/// None of the anchors below is inlined into a caller, and each event lists the paths that reach the same state without
/// passing through its anchor. No event claims to see every way the game can get there.
/// </para>
/// </summary>
/// <example>
/// <code>
/// var game = ExpansionSdk.Attach(mod);
/// game.Events.MapEntered += e => mod.Log.Info($"entered {e.MapName ?? e.Map.ToString()}");
/// game.Events.BattleStarted += e => mod.Log.Info("battle");
/// game.Events.FlagChanged += e => mod.Log.Info($"{e.Name}: {e.OldValue} -> {e.NewValue}");
/// </code>
/// </example>
public sealed class GameEvents
{
    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private readonly HashSet<string> _installed = new(StringComparer.Ordinal);

    // Resolved when the event that needs them is first subscribed, after its capability check: never in the constructor, so
    // a build without a descriptor can still hand out Events (and subscribe to events that need none of these)
    private uint _main;
    private FieldAccess? _inBattle;
    private uint _saveBlock1Pointer;
    private FieldAccess? _location;
    private MapField? _map;
    private uint _mapHeader;
    private FieldAccess? _regionMapSectionId;
    private uint _battleTypeFlags;
    private uint _battleTypeLink;
    private uint _battleTypeTrainer;
    private bool _battleTrackingInstalled;
    private bool _faintTracking;
    private readonly PerMachine<BattleState> _battleState = new();
    private readonly PerMachine<FaintState> _faintState = new();
    private readonly PerMachine<WildSourceState> _wildSourceState = new();

    private sealed class BattleState
    {
        public BattleInfo? Info;
    }

    private sealed class FaintState
    {
        public int[]? PreviousHp;
    }

    private sealed class WildSourceState
    {
        public WildBattleSource? PendingSource;
    }

    private static readonly (string Function, WildBattleSource Source)[] WildBattleSetupAnchors =
    [
        ("BattleSetup_StartWildBattle", WildBattleSource.Encounter),
        ("BattleSetup_StartDoubleWildBattle", WildBattleSource.Encounter),
        ("BattleSetup_StartScriptedWildBattle", WildBattleSource.Scripted),
        ("BattleSetup_StartScriptedDoubleWildBattle", WildBattleSource.Scripted),
        ("BattleSetup_StartLegendaryBattle", WildBattleSource.Scripted),
        ("BattleSetup_StartLatiBattle", WildBattleSource.Scripted),
        ("StartGroudonKyogreBattle", WildBattleSource.Scripted),
        ("StartRegiBattle", WildBattleSource.Scripted),
        ("StartMarowakBattle", WildBattleSource.Scripted),
        ("BattleSetup_StartRoamerBattle", WildBattleSource.Roamer),
    ];

    private Action<GameEventContext>? _newGame;
    private Action<GameEventContext>? _continueGame;
    private Action<GameEventContext>? _saveLoaded;
    private Action<GameEventContext>? _saving;
    private Action<MapEnteredContext>? _mapEntered;
    private Action<GameEventContext>? _battleStarted;
    private Action<GameEventContext>? _battleEnded;
    private Action<PokemonFaintedContext>? _pokemonFainted;
    private Action<MonCreatedContext>? _monCreated;
    private Action<FlagChangedContext>? _flagChanged;
    private Action<VarChangedContext>? _varChanged;

    internal GameEvents(ExpansionGame game)
    {
        _game = game;
    }

    /// <summary>
    /// A new game has just been set up: raised when <c>NewGameInitData</c> returns. <c>CB2_NewGame</c> calls it once, when the
    /// player starts a new game, before the first map loads; by then the save blocks, flags, vars, party, bag and PC are reset
    /// and the warp to the truck is set, so what your handler sets is part of the new game. <see cref="MapEntered"/> for the
    /// truck follows.
    /// <para>
    /// <c>NewGameInitData</c> clears every flag and var with <c>memset</c> (<c>InitEventData</c>), which raises no
    /// <see cref="FlagChanged"/>, and then runs the script that sets the initial map flags, which raises one for each.
    /// </para>
    /// </summary>
    public event Action<GameEventContext>? NewGame
    {
        add => Subscribe(ref _newGame, value, "NewGame", () => _game.Functions.HookReturn("NewGameInitData", RaiseNewGame));
        remove => Unsubscribe(ref _newGame, value);
    }

    /// <summary>
    /// The player chose Continue: raised when <c>CB2_ContinueSavedGame</c> starts. The main menu makes it the main callback
    /// once, and it replaces itself before it returns, so it runs once per continue. The save was read at boot
    /// (<see cref="SaveLoaded"/>), so saved flags and vars and the party are the save's; the map has not been set up yet.
    /// <para>
    /// It is also raised when the game reloads the save after a wireless link error (<c>ReloadSave</c> makes
    /// <c>CB2_ContinueSavedGame</c> the main callback too), without the player choosing anything.
    /// </para>
    /// <para>
    /// A continue goes straight back to the saved spot without loading the map through a warp, so no <see cref="MapEntered"/>
    /// follows, unless the save has its continue warp set (after the Hall of Fame, for one), which loads the map through a warp.
    /// </para>
    /// </summary>
    public event Action<GameEventContext>? ContinueGame
    {
        add => Subscribe(ref _continueGame, value, "ContinueGame", () => _game.Functions.Hook("CB2_ContinueSavedGame", RaiseContinueGame));
        remove => Unsubscribe(ref _continueGame, value);
    }

    /// <summary>
    /// The game has read its save into the save blocks and copied the party and the object events out of them: raised when
    /// <c>CopyPartyAndObjectsFromSave</c> returns. <c>LoadGameSave(SAVE_NORMAL)</c> calls it, which the game does once at boot,
    /// before the title screen, and again when it reloads the save after a wireless link error (<c>ReloadSave</c>).
    /// <para>
    /// The game calls it whether or not the slot held a save: on an empty or corrupt save you see the cleared save blocks. The
    /// game records what it found in <c>gSaveFileStatus</c> only after this returns. The Hall of Fame reads its own sectors
    /// without it.
    /// </para>
    /// </summary>
    public event Action<GameEventContext>? SaveLoaded
    {
        add => Subscribe(ref _saveLoaded, value, "SaveLoaded", () => _game.Functions.HookReturn("CopyPartyAndObjectsFromSave", RaiseSaveLoaded));
        remove => Unsubscribe(ref _saveLoaded, value);
    }

    /// <summary>
    /// The game is about to save: raised when <c>CopyPartyAndObjectsToSave</c> starts, before the party and object events are
    /// copied into the save blocks and the blocks are written. What your handler changes is saved. Every kind of save calls it:
    /// the player's save, the Hall of Fame, and the partial saves of link play and the Battle Frontier.
    /// <para>
    /// When the write is done, the host raises <see cref="Mod.SaveWritten"/>: on build 41 after each native save it
    /// commits (and when the save is erased).
    /// </para>
    /// </summary>
    public event Action<GameEventContext>? Saving
    {
        add => Subscribe(ref _saving, value, "Saving", () => _game.Functions.Hook("CopyPartyAndObjectsToSave", RaiseSaving));
        remove => Unsubscribe(ref _saving, value);
    }

    /// <summary>
    /// The player is entering a map: raised when <c>RunOnTransitionMapScript</c> starts, with the map from
    /// <c>gSaveBlock1Ptr-&gt;location</c>. Both ways the game loads a map call it: <c>LoadMapFromWarp</c> (warps, doors, the new
    /// game's truck, whiting out, the continue warp, the credits) and <c>LoadMapFromCameraTransition</c> (walking across a
    /// map's edge into the next). By then the location and map header are the new map's and its temp flags and vars are
    /// cleared; the map's own on-transition script runs right after your handler, so it sees what you set.
    /// <para>
    /// Not raised when the game returns to the map it was on without loading it again: after a battle, a menu or the bag, and
    /// on an ordinary continue (see <see cref="ContinueGame"/>).
    /// </para>
    /// </summary>
    public event Action<MapEnteredContext>? MapEntered
    {
        add => Subscribe(ref _mapEntered, value, "MapEntered", () =>
        {
            _saveBlock1Pointer = _game.Symbols.Address("gSaveBlock1Ptr");
            _location = _game.Layout.Access("SaveBlock1", "location");
            _map = new MapField(_game.Layout, "WarpData");
            _game.Functions.Hook("RunOnTransitionMapScript", RaiseMapEntered);
        });
        remove => Unsubscribe(ref _mapEntered, value);
    }

    /// <summary>
    /// A battle has started: raised when <c>CB2_InitBattleInternal</c> returns having set <c>gMain.inBattle</c> (it was clear when
    /// the function started). That is the battle's commit point: the main callback is now <c>CB2_HandleStart*</c>, and the
    /// parties and <c>gBattleTypeFlags</c> are the battle's. It is raised once per battle, for every kind of battle: wild,
    /// trainer, scripted, link and recorded.
    /// <para>
    /// <c>CB2_InitBattle</c> is not used for this because it runs more than once per battle: when ADMG's state-access check fails
    /// it returns early (also from inside <c>CB2_InitBattleInternal</c>), leaves itself as the main callback and runs again the
    /// next frame. Those early returns leave <c>gMain.inBattle</c> clear and raise nothing. A battle the game abandons that way
    /// for good raises nothing at all.
    /// </para>
    /// <para>
    /// Read <see cref="CurrentBattle"/> for where and what kind of battle it is.
    /// </para>
    /// </summary>
    public event Action<GameEventContext>? BattleStarted
    {
        add => Subscribe(ref _battleStarted, value, "BattleStarted", EnsureBattleTrackingInstalled);
        remove => Unsubscribe(ref _battleStarted, value);
    }

    /// <summary>
    /// A battle has ended and the game is going back to where it came from: raised when <c>ReturnFromBattleToOverworld</c>
    /// returns having cleared <c>gMain.inBattle</c> (it was set when the function started). The battle engine's end of battle
    /// (<c>FreeResetData_ReturnToOvOrDoEvolutions</c>, then any evolutions) makes it the battle's main function, which runs
    /// every frame until it clears the flag, so it is raised once per battle: wild and trainer battles in the field, won, lost or fled, and Safari and Battle Frontier
    /// battles end this way. <c>gSpecialVar_Result</c> holds the battle's outcome; the main callback is the one the battle
    /// returns to.
    /// <para>
    /// Not raised for link battles: the function returns early while linked players are connected, and the link controllers
    /// clear <c>gMain.inBattle</c> and leave the battle themselves. Recorded battles played back can be ended by their
    /// controller (<c>SetBattleEndCallbacks</c>) or quit with B (<c>CB2_QuitRecordedBattle</c>), both of which clear
    /// <c>gMain.inBattle</c> without this function; whether it is raised for them is not verified. A wireless link error that
    /// reloads the save (<c>ReloadSave</c>) clears <c>gMain.inBattle</c> directly, and the FRLG Oak/Old Man tutorial controller
    /// and the Safari controller of a link battle end the battle themselves; none of these raise it. Where it is not raised,
    /// <see cref="BattleStarted"/> has no matching <see cref="BattleEnded"/>.
    /// </para>
    /// </summary>
    public event Action<GameEventContext>? BattleEnded
    {
        add => Subscribe(ref _battleEnded, value, "BattleEnded", EnsureBattleTrackingInstalled);
        remove => Unsubscribe(ref _battleEnded, value);
    }

    /// <summary>
    /// A player-party Pokémon's HP reached 0 during a battle: raised once for each slot in <see cref="ExpansionGame.Party"/>
    /// whose HP goes from above 0 to 0, checked when <c>BattleMainCB2</c> returns while <c>gMain.inBattle</c> is set. Per-game
    /// HP tracking resets at battle start (<c>CB2_InitBattleInternal</c> setting <c>gMain.inBattle</c>), so a Pokémon that enters
    /// battle already at 0 HP raises nothing, while a Pokémon revived above 0 HP and knocked out again in the same battle raises
    /// the event again.
    /// <para>
    /// <c>BattleMainCB2</c> is used instead of <c>Cmd_tryfaintmon</c> because <c>BattleMainCB2</c> runs every battle frame and
    /// reading <see cref="ExpansionGame.Party"/> sees the exact frame a player Pokémon's HP drops to 0, whereas
    /// <c>Cmd_tryfaintmon</c> runs a few frames later and for both sides.
    /// </para>
    /// <para>
    /// Not seen: HP reaching 0 outside battle (such as field poison).
    /// </para>
    /// </summary>
    public event Action<PokemonFaintedContext>? PokemonFainted
    {
        add => Subscribe(ref _pokemonFainted, value, "PokemonFainted", () =>
        {
            EnsureBattleTrackingInstalled();
            _faintTracking = true;
            _game.Functions.HookReturn("BattleMainCB2", OnBattleMainReturn);
        });
        remove => Unsubscribe(ref _pokemonFainted, value);
    }

    /// <summary>
    /// A Pokémon has been built: raised when <c>CreateBoxMon</c> returns, with the address of the <c>struct BoxPokemon</c> it
    /// filled in and the species, level and personality it was called with. <c>CreateMon</c> and all its variants call it
    /// (<c>CreateMon</c> itself is inlined into some callers, but every copy still calls <c>CreateBoxMon</c>, which is never
    /// inlined), so it is raised for gifts, eggs (when the egg is made, not when it hatches: hatching changes the egg in
    /// place), in-game trades, roamers, wild Pokémon, and trainer and facility parties: the enemy's Pokémon too. The debug
    /// menu's PC fill calls it on a local too.
    /// <para>
    /// The callers finish the Pokémon after it returns: <c>CreateMon</c> sets its level and mail, others its IVs, nature, moves
    /// and stats, and many build it in a local on the stack and copy it into the party or a box afterwards. Read what
    /// <c>CreateBoxMon</c> wrote here, and find the finished Pokémon later (<see cref="BattleStarted"/>, a field boundary).
    /// Pokémon that arrive whole, by trade, link, mystery gift or Union Room, are copied, not created, and raise nothing.
    /// </para>
    /// </summary>
    public event Action<MonCreatedContext>? MonCreated
    {
        add => Subscribe(ref _monCreated, value, "MonCreated", () => _game.Functions.Wrap("CreateBoxMon", OnCreateBoxMon));
        remove => Unsubscribe(ref _monCreated, value);
    }

    /// <summary>
    /// A flag changed: raised when <c>FlagSet</c>, <c>FlagClear</c> or <c>FlagToggle</c> returns and the flag holds something else
    /// than before the call. Setting a flag that was already set raises nothing. Script commands (<c>setflag</c>,
    /// <c>clearflag</c>), trainer defeats and the game's C code all use these functions, and so do <see cref="ExpansionFlags.Set"/>
    /// and <see cref="ExpansionFlags.Clear"/>. Saved flags are read from <c>SaveBlock1</c> before and after the call; other flags
    /// with the game's <c>FlagGet</c>, which other mods' hooks on <c>FlagGet</c> see. Calls with an id the game refuses, and flag
    /// 0, raise nothing and add no read of their own.
    /// <para>
    /// Not seen: flags the game clears in bulk with <c>memset</c>: the temp flags on every map load (<c>ClearTempFieldEventData</c>,
    /// whose five <c>FlagClear</c> calls on system flags are seen), the daily flags and the Kanto daily flags when the day changes
    /// (<c>ClearDailyFlags</c>), and every flag on a new game (<c>InitEventData</c>).
    /// </para>
    /// </summary>
    public event Action<FlagChangedContext>? FlagChanged
    {
        add => Subscribe(ref _flagChanged, value, "FlagChanged", () =>
        {
            foreach (string function in (string[])["FlagSet", "FlagClear", "FlagToggle"])
            {
                _game.Functions.Wrap(function, (context, next) => OnFlagAccessor(function, context, next));
            }
        });
        remove => Unsubscribe(ref _flagChanged, value);
    }

    /// <summary>
    /// A var changed through <c>VarSet</c>: raised when it returns and the var holds something else than before the call. Saved
    /// vars are read from <c>SaveBlock1</c> before and after; other vars with the game's <c>VarGet</c>. Calls with an id the game
    /// refuses raise nothing and add no read of their own. <see cref="ExpansionVars.Set"/> uses <c>VarSet</c>, and so does part
    /// of the game's C code.
    /// <para>
    /// Much of the game writes vars without <c>VarSet</c>, and none of that is seen: the script commands <c>setvar</c>,
    /// <c>addvar</c>, <c>subvar</c>, <c>copyvar</c> and <c>setorcopyvar</c>, which write through the var's pointer; C code that
    /// writes through ADMG's var spans or <c>gSaveBlock1Ptr-&gt;vars</c> directly; the special vars, which the game mostly sets
    /// through their own globals (<c>gSpecialVar_Result</c>); and the bulk clears of the temp vars on every map load and of every
    /// var on a new game. Watch a var you care about by reading it (<see cref="ExpansionVars.ReadSaved"/>) instead.
    /// </para>
    /// </summary>
    public event Action<VarChangedContext>? VarChanged
    {
        add => Subscribe(ref _varChanged, value, "VarChanged", () => _game.Functions.Wrap("VarSet", OnVarSet));
        remove => Unsubscribe(ref _varChanged, value);
    }

    /// <summary>
    /// Installs the battle-tracking hooks so <see cref="CurrentBattle"/> can report the active battle without subscribing to
    /// <see cref="BattleStarted"/>, <see cref="BattleEnded"/> or <see cref="PokemonFainted"/>. Call during mod load.
    /// Needs <see cref="Capabilities.EventsBattle"/>.
    /// </summary>
    public void TrackBattles()
    {
        lock (_sync)
        {
            if (_battleTrackingInstalled)
            {
                return;
            }

            _game.RequireCapability(Capabilities.EventsBattle);
            EnsureBattleTrackingInstalled();
        }
    }

    /// <summary>
    /// The battle this game instance is currently in, captured when <c>CB2_InitBattleInternal</c> commits and cleared when
    /// <c>ReturnFromBattleToOverworld</c> clears <c>gMain.inBattle</c>, when <c>CB2_WhiteOut</c> runs, or when the next battle
    /// starts, whichever comes first.
    /// <para>
    /// Returns null outside a battle, or if none of <see cref="TrackBattles"/>, <see cref="BattleStarted"/>,
    /// <see cref="BattleEnded"/> or <see cref="PokemonFainted"/> was called or subscribed before the battle started. Must be
    /// called on the game thread with <paramref name="context"/> current.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Not on the game thread or <paramref name="context"/> is not current.</exception>
    public BattleInfo? CurrentBattle(GuestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!Guest.Machine.IsGameThread)
        {
            throw new InvalidOperationException("CurrentBattle can only be called on the game thread.");
        }

        context.ThrowIfNotCurrent();
        return _battleState.Current.Info;
    }

    /// <summary>The events whose hooks are installed, for tests.</summary>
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

    // The bits of a register argument that are the argument: a parameter narrower than 32 bits leaves the bits above it to
    // the caller. The width is the build's prototype's; whatever reads arguments with it pins the width in its capability.
    internal uint ArgumentMask(string function, int index) =>
        _game.Layout.Descriptor.TryGetPrototype(function, out var prototype) && index < prototype.Parameters.Count && prototype.Parameters[index].Bits is > 0 and < 32 and var bits
            ? (1u << bits) - 1
            : uint.MaxValue;

    // gMain.inBattle: the battle capability has checked that the build has it and that it is still a one-bit flag the SDK reads as u8
    private bool InBattle => (_inBattle ?? throw new InvalidOperationException("gMain.inBattle is read before a battle event bound it.")).ReadBool(_main);

    private void BindInBattle()
    {
        _main = _game.Symbols.Address("gMain");
        _inBattle = _game.Layout.Access("Main", "inBattle");
    }

    private void BindBattleContext()
    {
        _battleTypeFlags = _game.Symbols.Address("gBattleTypeFlags");
        _battleTypeLink = checked((uint)_game.Layout.Constant("BATTLE_TYPE_LINK"));
        _mapHeader = _game.Symbols.Address("gMapHeader");
        _regionMapSectionId = _game.Layout.Access("MapHeader", "regionMapSectionId");
        _battleTypeTrainer = checked((uint)_game.Layout.Constant("BATTLE_TYPE_TRAINER"));
    }

    private void HookWildBattleSources()
    {
        foreach (var (function, source) in WildBattleSetupAnchors)
        {
            if (_game.Functions.Exists(function))
            {
                _game.Functions.Hook(function, _ => _wildSourceState.Current.PendingSource = source);
            }
        }
    }

    private void EnsureBattleTrackingInstalled()
    {
        if (_battleTrackingInstalled)
        {
            return;
        }

        BindInBattle();
        BindBattleContext();
        HookWildBattleSources();
        _game.Functions.Wrap("CB2_InitBattleInternal", OnInitBattleInternal);
        _game.Functions.Wrap("ReturnFromBattleToOverworld", OnReturnFromBattle);
        if (_game.Functions.Exists("CB2_WhiteOut"))
        {
            _game.Functions.Hook("CB2_WhiteOut", _ => _battleState.Current.Info = null);
        }

        _battleTrackingInstalled = true;
    }

    // Installs the event's hooks the first time anyone subscribes, then adds the handler. A hook the mod runtime refuses adds
    // no handler.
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
                // The event's built-in requirements are checked before anything is hooked
                _game.RequireCapability(CapabilityOf(name));
                install();
                _installed.Add(name);
            }

            handlers += handler;
        }
    }

    private static string CapabilityOf(string eventName) => eventName switch
    {
        "NewGame" => Capabilities.EventsNewGame,
        "ContinueGame" => Capabilities.EventsContinue,
        "SaveLoaded" or "Saving" => Capabilities.EventsSave,
        "MapEntered" => Capabilities.EventsMap,
        "BattleStarted" or "BattleEnded" => Capabilities.EventsBattle,
        "PokemonFainted" => Capabilities.EventsPokemonFainted,
        "MonCreated" => Capabilities.EventsMonCreated,
        _ => Capabilities.EventsFlags,
    };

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

    // Return hooks: a jump the recompiled code could not follow unwinds through them, and the function did not finish then
    private void RaiseNewGame(GuestContext context)
    {
        if (Guest.Machine.IsUnwinding)
        {
            return;
        }

        Raise(Volatile.Read(ref _newGame), context);
    }

    private void RaiseContinueGame(GuestContext context) => Raise(Volatile.Read(ref _continueGame), context);

    private void RaiseSaveLoaded(GuestContext context)
    {
        if (Guest.Machine.IsUnwinding)
        {
            return;
        }

        Raise(Volatile.Read(ref _saveLoaded), context);
    }

    private void RaiseSaving(GuestContext context) => Raise(Volatile.Read(ref _saving), context);

    private void Raise(Action<GameEventContext>? handlers, GuestContext context) => handlers?.Invoke(new GameEventContext(_game, context));

    private void RaiseMapEntered(GuestContext context)
    {
        if (Volatile.Read(ref _mapEntered) is not { } handlers)
        {
            return;
        }

        // Both callers have loaded the new map's header from this location already, so it is never NULL here in the game
        uint saveBlock1 = Guest.Memory.Peek<uint>(_saveBlock1Pointer);
        if (saveBlock1 == 0)
        {
            return;
        }

        // The MapEntered subscription binds both before it hooks this
        if (_location is null || _map is null)
        {
            throw new InvalidOperationException("MapEntered was raised before its subscription bound the location fields.");
        }

        uint location = _location.AddressIn(saveBlock1);
        handlers(new MapEnteredContext(_game, context, _map.Read(location)));
    }

    private void OnInitBattleInternal(GuestContext context, Action next)
    {
        bool wasInBattle = InBattle;
        if (!wasInBattle)
        {
            _battleState.Current.Info = null;
        }

        next();
        if (wasInBattle || Guest.Machine.IsUnwinding || !InBattle)
        {
            return;
        }

        WildBattleSource? pendingSource = _wildSourceState.Current.PendingSource;
        _wildSourceState.Current.PendingSource = null;

        int regionMapSectionId = checked((int)_regionMapSectionId!.ReadUInt(_mapHeader));
        uint flags = Guest.Memory.Read32(_battleTypeFlags);
        BattleKind kind = ClassifyBattle(flags, _battleTypeLink, _battleTypeTrainer);
        WildBattleSource wildSource = ResolveWildSource(kind, pendingSource);
        _battleState.Current.Info = new BattleInfo(regionMapSectionId, kind, wildSource, flags);

        if (Volatile.Read(ref _faintTracking))
        {
            _faintState.Current.PreviousHp = ReadParty(_game.Party).Hp;
        }

        if (Volatile.Read(ref _battleStarted) is { } handlers)
        {
            handlers(new GameEventContext(_game, context));
        }
    }

    private void OnBattleMainReturn(GuestContext context)
    {
        if (Guest.Machine.IsUnwinding || !InBattle || Volatile.Read(ref _pokemonFainted) is not { } handlers)
        {
            return;
        }

        var state = _faintState.Current;
        var (currentHp, mons) = ReadParty(_game.Party);
        if (state.PreviousHp is null)
        {
            state.PreviousHp = currentHp;
            return;
        }

        int[] fainted = FindFaintedSlots(state.PreviousHp, currentHp);
        state.PreviousHp = currentHp;
        if (fainted.Length == 0)
        {
            return;
        }

        BattleInfo? battle = _battleState.Current.Info;
        foreach (int slot in fainted)
        {
            PartyMon mon = mons[slot]!;
            handlers(new PokemonFaintedContext(_game, context, slot, mon.Personality, mon.OtId, mon.Species, battle));
        }
    }

    private static (int[] Hp, PartyMon?[] Mons) ReadParty(Party party)
    {
        int count = party.Count;
        int[] hp = new int[count];
        PartyMon?[] mons = new PartyMon?[count];
        for (int slot = 0; slot < count; slot++)
        {
            PartyMon mon = party[slot];
            mons[slot] = mon;
            hp[slot] = mon.ChecksumValid && mon.HasSpecies && !mon.IsEgg ? mon.Hp : -1;
        }

        return (hp, mons);
    }

    /// <summary>Returns the party slots whose HP went from above 0 in <paramref name="previousHp"/> to 0 in <paramref name="currentHp"/>.</summary>
    internal static int[] FindFaintedSlots(int[] previousHp, int[] currentHp)
    {
        ArgumentNullException.ThrowIfNull(previousHp);
        ArgumentNullException.ThrowIfNull(currentHp);
        int count = Math.Min(previousHp.Length, currentHp.Length);
        var fainted = new List<int>(count);
        for (int slot = 0; slot < count; slot++)
        {
            if (previousHp[slot] > 0 && currentHp[slot] == 0)
            {
                fainted.Add(slot);
            }
        }

        return [.. fainted];
    }

    /// <summary>Classifies a battle from <c>gBattleTypeFlags</c> using the build's resolved flag masks.</summary>
    internal static BattleKind ClassifyBattle(uint battleTypeFlags, uint? linkFlag, uint? trainerFlag)
    {
        if (linkFlag is not { } link || trainerFlag is not { } trainer)
        {
            return BattleKind.Unknown;
        }

        if ((battleTypeFlags & link) != 0)
        {
            return BattleKind.Link;
        }

        return (battleTypeFlags & trainer) != 0 ? BattleKind.Trainer : BattleKind.Wild;
    }

    /// <summary>Resolves the wild battle source from the classified battle kind and any pending <c>BattleSetup_Start*</c> marker.</summary>
    internal static WildBattleSource ResolveWildSource(BattleKind kind, WildBattleSource? pendingSource) =>
        kind != BattleKind.Wild
            ? WildBattleSource.NotWild
            : pendingSource ?? WildBattleSource.Unknown;

    private void OnReturnFromBattle(GuestContext context, Action next)
    {
        bool wasInBattle = InBattle;
        next();
        if (wasInBattle && !Guest.Machine.IsUnwinding && !InBattle)
        {
            _battleState.Current.Info = null;
            if (Volatile.Read(ref _battleEnded) is { } handlers)
            {
                handlers(new GameEventContext(_game, context));
            }
        }
    }

    // CreateBoxMon(struct BoxPokemon *boxMon, enum Species species, u8 level, u32 personality, struct OriginalTrainerId trainerId):
    // the arguments are gone from the registers once it returns, so they are taken first
    private void OnCreateBoxMon(GuestContext context, Action next)
    {
        if (Volatile.Read(ref _monCreated) is null)
        {
            next();
            return;
        }

        uint boxMon = context.Argument(0);
        int species = (int)(context.Argument(1) & ArgumentMask("CreateBoxMon", 1));
        int level = (int)(context.Argument(2) & ArgumentMask("CreateBoxMon", 2));
        uint personality = context.Argument(3);
        next();
        if (!Guest.Machine.IsUnwinding && Volatile.Read(ref _monCreated) is { } handlers)
        {
            handlers(new MonCreatedContext(_game, context, boxMon, species, level, personality));
        }
    }

    // u8 FlagSet(u32 id), FlagClear(u32 id), FlagToggle(u32 id) on build 41 (u16 id before it): the id is as wide as the
    // build's prototype says, so an added trainer's defeat flag (0x10000 and up) is itself, not the low flag it would cut to
    private void OnFlagAccessor(string function, GuestContext context, Action next)
    {
        if (Volatile.Read(ref _flagChanged) is null)
        {
            next();
            return;
        }

        var flags = _game.Flags;
        uint id = context.Argument(0) & ArgumentMask(function, 0);
        bool isReadable = flags.TryRead(context, id, out bool before);
        next();
        if (!isReadable || Guest.Machine.IsUnwinding || !flags.TryRead(context, id, out bool after) || after == before)
        {
            return;
        }

        if (Volatile.Read(ref _flagChanged) is { } handlers)
        {
            handlers(new FlagChangedContext(_game, context, function, id, before, after));
        }
    }

    // bool8 VarSet(u16 id, u16 value), or u32 value in a registry-capable build: var ids stay 16 bits on build 41
    private void OnVarSet(GuestContext context, Action next)
    {
        if (Volatile.Read(ref _varChanged) is null)
        {
            next();
            return;
        }

        var vars = _game.Vars;
        uint id = context.Argument(0) & ArgumentMask("VarSet", 0);
        bool isReadable = vars.TryRead(context, id, out uint before);
        next();
        if (!isReadable || Guest.Machine.IsUnwinding || !vars.TryRead(context, id, out uint after) || after == before)
        {
            return;
        }

        if (Volatile.Read(ref _varChanged) is { } handlers)
        {
            handlers(new VarChangedContext(_game, context, id, before, after));
        }
    }
}
