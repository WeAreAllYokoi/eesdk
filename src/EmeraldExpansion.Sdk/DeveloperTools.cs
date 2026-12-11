
namespace EmeraldExpansion.Sdk;

/// <summary>The upstream developer screens a session can open; each is also its ordinary input.</summary>
[Flags]
public enum DeveloperTool
{
    /// <summary>No developer screens at all.</summary>
    None = 0,
    /// <summary>The field debug menu (R+START in the field, <c>Debug_ShowMainMenu</c>).</summary>
    FieldMenu = 1 << 0,
    /// <summary>The battle debug menu (SELECT while choosing an action, <c>CB2_BattleDebugMenu</c>).</summary>
    BattleMenu = 1 << 1,
    /// <summary>The Pokémon sprite visualizer (SELECT in the summary screen, <c>CB2_Pokemon_Sprite_Visualizer</c>).</summary>
    SpriteVisualizer = 1 << 2,
    /// <summary>Quickstart (SELECT on the title screen).</summary>
    Quickstart = 1 << 3,
    /// <summary>The quickstart sprite on the title screen.</summary>
    QuickstartHud = 1 << 4,
    /// <summary>Every developer screen listed here.</summary>
    All = FieldMenu | BattleMenu | SpriteVisualizer | Quickstart | QuickstartHud,
}

/// <summary>Why a developer request did what it did.</summary>
public enum DeveloperToolsStatus
{
    /// <summary>The game did it.</summary>
    Done,
    /// <summary>The session had already ended, so the request was refused.</summary>
    SessionEnded,
    /// <summary>The session did not enable the tool the request needs.</summary>
    ToolDisabled,
    /// <summary>Not at the boundary the request needs: an idle field, the waiting title screen, a battle's debug menu.</summary>
    WrongState,
    /// <summary>A value outside the build's range, or one the game refuses (a full bag, no daycare parents).</summary>
    Refused,
    /// <summary>The in-game clock is not active, so time cannot change.</summary>
    ClockInactive,
}

/// <summary>A request's status and, when refused, why.</summary>
public sealed record DeveloperToolsResult(DeveloperToolsStatus Status, string? Detail = null)
{
    /// <summary>Whether the game did what was asked, meaning the status is <see cref="DeveloperToolsStatus.Done"/>.</summary>
    public bool Succeeded => Status == DeveloperToolsStatus.Done;
    internal static DeveloperToolsResult Ok { get; } = new(DeveloperToolsStatus.Done);
}

/// <summary>A flag or variable as the field debug menu shows it: its ID, name, region and value.</summary>
public sealed record EventStateInspection(uint Id, string? Name, FlagVarKind Kind, bool Saved, uint Value);

/// <summary>A trainer as the debug menu's trainer page shows it: the record, whether the player beat it, its party.</summary>
public sealed record TrainerInspection(int Id, string? ConstantName, string Name, int TrainerClass, bool Defeated, bool DoubleBattle,
    IReadOnlyList<(int Species, int Level, int HeldItem)> Party);

/// <summary>The four times of day the debug menu's "Set time of day" moves to.</summary>
public enum DebugTimeOfDay
{
    /// <summary>
    /// Morning. The clock moves forward to the hour morning begins, which depends on the build's times-of-day setting; the
    /// game looks it up for <c>ADMG_MORNING_HOUR_BEGIN</c>.
    /// </summary>
    Morning,

    /// <summary>
    /// Day. The clock moves forward to the hour day begins, which depends on the build's times-of-day setting; the
    /// game looks it up for <c>ADMG_DAY_HOUR_BEGIN</c>.
    /// </summary>
    Day,

    /// <summary>
    /// Evening. The clock moves forward to the hour evening begins, which depends on the build's times-of-day setting; the
    /// game looks it up for <c>ADMG_EVENING_HOUR_BEGIN</c>.
    /// </summary>
    Evening,

    /// <summary>
    /// Night. The clock moves forward to the hour night begins, which depends on the build's times-of-day setting; the
    /// game looks it up for <c>ADMG_NIGHT_HOUR_BEGIN</c>.
    /// </summary>
    Night
}

/// <summary>
/// A development start: who the player is, where the game begins and with which party. Used by a session that enables
/// <see cref="DeveloperTool.Quickstart"/>; applied inside <c>CB2_NewGame</c> of a quickstart game only, after
/// <c>NewGameInitData</c>, so it never changes an existing save or an ordinary new game.
/// </summary>
public sealed record QuickstartDefinition
{
    /// <summary>The player's gender (<c>MALE</c> 0, <c>FEMALE</c> 1); null keeps quickstart's own choice.</summary>
    public int? Gender { get; init; }
    /// <summary>The player's name (game text, at most <c>PLAYER_NAME_LENGTH</c> characters); null keeps quickstart's.</summary>
    public string? PlayerName { get; init; }
    /// <summary>Where the game begins instead of the moving truck; null keeps the truck.</summary>
    public MapId? Map { get; init; }
    /// <summary>The column of the tile the player starts on in <see cref="Map"/>, 0 to 32767. Ignored without a <see cref="Map"/>.</summary>
    public int X { get; init; }
    /// <summary>The row of the tile the player starts on in <see cref="Map"/>, 0 to 32767. Ignored without a <see cref="Map"/>.</summary>
    public int Y { get; init; }
    /// <summary>The party, created by the game's own <see cref="GamePokemonFactory"/>; at most <c>PARTY_SIZE</c>.</summary>
    public IReadOnlyList<PokemonCreation> Party { get; init; } = [];
}

/// <summary>A battler as the battle debug menu shows it.</summary>
public sealed record BattlerInspection(int Battler, int Species, int Level, int Hp, int MaxHp, uint Status1, int Ability, int HeldItem,
    IReadOnlyList<int> Moves, IReadOnlyList<int> Pp, IReadOnlyList<int> StatStages, bool Absent);

/// <summary>A value the battle debug menu edits on a battler (<c>ADMG_BATTLE_DEBUG_*</c>).</summary>
public enum BattleDebugField
{
    /// <summary>Current HP. The new value can't be above the battler's max HP.</summary>
    Hp,

    /// <summary>Max HP, from 1 to 65535. It can't go below the battler's current HP.</summary>
    MaxHp,

    /// <summary>The status condition word (<c>status1</c>). The value goes in exactly as given; nothing checks it.</summary>
    Status1,

    /// <summary>The held item. Any item ID below <c>ITEMS_COUNT</c> is accepted.</summary>
    HeldItem,

    /// <summary>The ability. Any ability ID below <c>ABILITIES_COUNT</c> is accepted.</summary>
    Ability,

    /// <summary>One of the battler's moves: the index picks the move slot, and the value is any move ID below <c>MOVES_COUNT</c>.</summary>
    Move,

    /// <summary>The PP of one move: the index picks the move slot, and the value is 0 to 255.</summary>
    Pp,

    /// <summary>
    /// One stat stage: the index picks the stat (a <c>STAT_*</c> value below <c>NUM_BATTLE_STATS</c>), and the value is the
    /// stored stage, from 0 to <c>MAX_STAT_STAGE</c> (12) with 6 as neutral. The menu itself shows it as -6 to +6.
    /// </summary>
    StatStage
}

/// <summary>Where the battle debug menu is.</summary>
public enum BattleDebugState
{
    /// <summary>The menu isn't open, and no request to open it is waiting.</summary>
    Closed,

    /// <summary>
    /// <see cref="BattleDebug.Open"/> has asked for the menu. It opens at the player's next action choice, as long as the
    /// menu is still enabled then.
    /// </summary>
    Queued,

    /// <summary>The menu screen is starting up or fading in.</summary>
    Opening,

    /// <summary>The menu is up and taking input. This is the only state in which values can be changed or the battle ended.</summary>
    Open,

    /// <summary>The menu is fading out on its way back to the battle.</summary>
    Closing
}

/// <summary>Ordinary battle outcomes a development battle can be ended with.</summary>
public enum BattleDebugOutcome
{
    /// <summary>The player wins (<c>B_OUTCOME_WON</c>). Every outcome here ends the battle the way the menu's Instant Win does.</summary>
    Won,

    /// <summary>The player loses (<c>B_OUTCOME_LOST</c>).</summary>
    Lost,

    /// <summary>The battle ends in a draw (<c>B_OUTCOME_DREW</c>).</summary>
    Drew,

    /// <summary>The player runs away (<c>B_OUTCOME_RAN</c>). Trainer battles don't allow running, so it's refused there.</summary>
    Ran
}

/// <summary>What the sprite visualizer shows.</summary>
public sealed record SpriteVisualizerState(int Species, bool Shiny, bool Female, int FrontAnim, int BackAnim, int BattleEnvironment,
    int MoveBackground, int Submenu, int OptionRow, bool FrontAnimating, bool BackAnimating, uint IconImage, int FrontSprite, int BackSprite, int IconSprite);

/// <summary>
/// The Expansion's developer screens and actions, for development sessions only. Nothing opens in ordinary play: the
/// upstream entry points (R+START, SELECT in battle, in the summary and on the title screen) answer only while a
/// <see cref="DeveloperSession"/> enables them. Field actions run the game's own operations (the ones the debug menu runs) at
/// an idle field; battle edits and outcomes apply only while the battle debug menu is open, the boundary at which the menu
/// itself edits. One session at a time; its owner is the mod that began it.
/// </summary>
public sealed class GameDeveloperTools
{
    /// <summary>The native developer tools, version 1.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetDeveloperTools()->u32", "ADMG_OpenFieldDebugMenu()->u32", "ADMG_IsFieldDebugMenuOpen()->u32",
                    "ADMG_StartQuickstart()->u32", "ADMG_QuickstartPrepare()->u32", "ADMG_IsQuickstartGame()->u32",
                    "ADMG_RequestBattleDebugMenu()->u32", "ADMG_CancelBattleDebugRequest()->u32", "ADMG_GetBattleDebugMenuState()->u32",
                    "ADMG_GetBattleDebugBattler()->u32", "ADMG_BattleDebugSetValue(u32,u32,u32,u32)->u32", "ADMG_BattleDebugForceOutcome(u32)->u32",
                    "ADMG_CloseBattleDebugMenu()->u32", "ADMG_OpenSpriteVisualizer(u32,u32,u32)->u32", "ADMG_GetSpriteVisualizerValue(u32)->u32"],
        constants: ["ADMG_DEVELOPER_TOOLS_VERSION", "ADMG_DEVTOOL_FIELD_MENU", "ADMG_DEVTOOL_BATTLE_MENU", "ADMG_DEVTOOL_SPRITE_VISUALIZER",
                    "ADMG_DEVTOOL_QUICKSTART", "ADMG_DEVTOOL_QUICKSTART_HUD", "ADMG_BATTLE_DEBUG_OPEN", "B_OUTCOME_WON", "WARP_ID_NONE",
                    "ADMG_VISUALIZER_SPECIES", "ADMG_VISUALIZER_SHINY", "ADMG_VISUALIZER_FEMALE", "ADMG_VISUALIZER_FRONT_ANIM", "ADMG_VISUALIZER_BACK_ANIM",
                    "ADMG_VISUALIZER_BATTLE_ENVIRONMENT", "ADMG_VISUALIZER_MOVE_BACKGROUND", "ADMG_VISUALIZER_SUBMENU", "ADMG_VISUALIZER_OPTION_ROW",
                    "ADMG_VISUALIZER_FRONT_ANIMATING", "ADMG_VISUALIZER_BACK_ANIMATING", "ADMG_VISUALIZER_ICON_IMAGE", "ADMG_VISUALIZER_FRONT_SPRITE",
                    "ADMG_VISUALIZER_BACK_SPRITE", "ADMG_VISUALIZER_ICON_SPRITE"]);

    private static readonly Lock s_sync = new();
    private static DeveloperSession? s_session;
    private readonly ExpansionGame _game;
    private bool _installed;

    internal GameDeveloperTools(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "developer tools");
        if (Named("ADMG_DEVELOPER_TOOLS_VERSION") != 1) throw new NotSupportedException("This target has no version 1 native developer tools.");
    }

    /// <summary>The running session, whichever mod owns it.</summary>
    public static DeveloperSession? Current { get { lock (s_sync) return s_session; } }

    /// <summary>
    /// Begin the one development session, owned by this mod, with the screens it enables and an optional quickstart definition.
    /// It can begin before the game starts (the title screen reads it) and ends with <see cref="DeveloperSession.End"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another session is running.</exception>
    public DeveloperSession BeginSession(DeveloperTool tools, QuickstartDefinition? quickstart = null)
    {
        if ((tools & ~DeveloperTool.All) != 0) throw new ArgumentOutOfRangeException(nameof(tools));
        if (quickstart is not null) ValidateQuickstart(quickstart);
        lock (s_sync)
        {
            if (s_session is { } running) throw new InvalidOperationException($"A developer session owned by {running.Owner} is running; it must end first.");
            Install();
            s_session = new DeveloperSession(this, _game.Mod.Manifest.Id, tools, quickstart);
            return s_session;
        }
    }

    internal void End(DeveloperSession session)
    {
        lock (s_sync) if (ReferenceEquals(s_session, session)) s_session = null;
    }

    internal ExpansionGame Game => _game;
    internal uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value)
        : throw new NotSupportedException("This build does not define " + name + ".");
    internal uint Call(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;

    internal uint NativeMask(DeveloperTool tools)
    {
        uint mask = 0;
        if (tools.HasFlag(DeveloperTool.FieldMenu)) mask |= Named("ADMG_DEVTOOL_FIELD_MENU");
        if (tools.HasFlag(DeveloperTool.BattleMenu)) mask |= Named("ADMG_DEVTOOL_BATTLE_MENU");
        if (tools.HasFlag(DeveloperTool.SpriteVisualizer)) mask |= Named("ADMG_DEVTOOL_SPRITE_VISUALIZER");
        if (tools.HasFlag(DeveloperTool.Quickstart)) mask |= Named("ADMG_DEVTOOL_QUICKSTART");
        if (tools.HasFlag(DeveloperTool.QuickstartHud)) mask |= Named("ADMG_DEVTOOL_QUICKSTART_HUD");
        return mask;
    }

    private void Install()
    {
        if (_installed) return;
        // Every mod that began a session keeps its wraps, so each acts only for its own mod's session: a quickstart is applied once
        // The enabled set is the running session's; with none, the build's default (none).
        _game.Functions.Wrap("ADMG_GetDeveloperTools", (context, next) =>
        {
            if (Owned() is { } session) context.Result = NativeMask(session.Tools);
            else next();
        });
        // A quickstart game, inside CB2_NewGame after NewGameInitData: the session's definition prepares it.
        _game.Functions.Wrap("ADMG_QuickstartPrepare", (context, next) =>
        {
            next();
            if (Owned() is { Quickstart: { } definition } session && session.Tools.HasFlag(DeveloperTool.Quickstart))
                context.Result = ApplyQuickstart(context, definition) ? 1u : context.Result;
        });
        _installed = true;
    }

    private DeveloperSession? Owned() => Current is { IsActive: true } session && session.Owner == _game.Mod.Manifest.Id ? session : null;

    private void ValidateQuickstart(QuickstartDefinition definition)
    {
        if (definition.Gender is { } gender && gender is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(definition), "Gender is MALE (0) or FEMALE (1).");
        if (definition.Party.Count > Named("PARTY_SIZE")) throw new ArgumentOutOfRangeException(nameof(definition), "The party holds at most PARTY_SIZE Pokémon.");
        if (definition.PlayerName is { } name && (name.Length == 0 || name.Length > Named("PLAYER_NAME_LENGTH")))
            throw new ArgumentOutOfRangeException(nameof(definition), "The player's name has 1 to PLAYER_NAME_LENGTH characters.");
        if (definition.Map is { } map && _game.Ids.Maps.NameOf(map) is null) throw new ArgumentOutOfRangeException(nameof(definition), $"This build has no map {map}.");
        if (definition.Map is not null && (definition.X is < 0 or > 0x7FFF || definition.Y is < 0 or > 0x7FFF))
            throw new ArgumentOutOfRangeException(nameof(definition), "The starting coordinates are map tiles.");
    }

    private bool ApplyQuickstart(GuestContext context, QuickstartDefinition definition)
    {
        uint save2 = Guest.Memory.Read32(_game.Symbols.Address("gSaveBlock2Ptr"));
        var save2Layout = _game.Layout.Struct("SaveBlock2");
        if (definition.Gender is { } gender) Guest.Memory.Write8(save2 + (uint)save2Layout["playerGender"].Offset, (byte)gender);
        if (definition.PlayerName is { } name)
        {
            byte[] text = Scripts.ScriptEncoding.For(_game.Layout).EncodeText(name);
            uint at = save2 + (uint)save2Layout["playerName"].Offset;
            int length = Array.IndexOf(text, (byte)0xFF) is var end and >= 0 ? end : text.Length;
            for (int i = 0; i <= Named("PLAYER_NAME_LENGTH"); i++) Guest.Memory.Write8(at + (uint)i, i < length ? text[i] : (byte)0xFF);
        }
        foreach (var creation in definition.Party)
        {
            var given = _game.PokemonFactory.Give(context, creation, allowStorage: false);
            if (given.Destination != GiveDestination.Party) throw new InvalidOperationException($"The quickstart party member {creation.Species} was not given ({given.Destination}).");
        }
        if (definition.Map is not { } map) return false;
        Call(context, "SetWarpDestination", map.Value, Named("WARP_ID_NONE"), (uint)definition.X, (uint)definition.Y);
        Call(context, "WarpIntoMap");
        return true;
    }
}

/// <summary>
/// One development session: the screens it enables and the actions it may run. Requests made after <see cref="End"/> are
/// refused (<see cref="DeveloperToolsStatus.SessionEnded"/>).
/// </summary>
public sealed class DeveloperSession
{
    private readonly GameDeveloperTools _tools;
    private volatile bool _active = true;

    internal DeveloperSession(GameDeveloperTools tools, string owner, DeveloperTool enabled, QuickstartDefinition? quickstart)
    {
        _tools = tools;
        Owner = owner;
        Tools = enabled;
        Quickstart = quickstart;
        Field = new DeveloperField(this);
        Battle = new BattleDebug(this);
        Visualizer = new SpriteVisualizer(this);
    }

    /// <summary>The mod that began the session.</summary>
    public string Owner { get; }
    /// <summary>
    /// The developer screens this session switches on. An entry point opens only when its screen is in this set and the
    /// build's own debug setting for it is on as well.
    /// </summary>
    public DeveloperTool Tools { get; }
    /// <summary>
    /// How a quickstart game should begin, or null to leave quickstart's own setup alone. It only takes effect when
    /// <see cref="Tools"/> includes <see cref="DeveloperTool.Quickstart"/>.
    /// </summary>
    public QuickstartDefinition? Quickstart { get; }
    /// <summary>Whether the session is still running. It becomes false as soon as <see cref="End"/> is called.</summary>
    public bool IsActive => _active;

    /// <summary>The field debug menu and the field actions it offers.</summary>
    public DeveloperField Field { get; }
    /// <summary>The battle debug menu: Query, Open, Apply and a forced result.</summary>
    public BattleDebug Battle { get; }
    /// <summary>The Pokémon sprite visualizer.</summary>
    public SpriteVisualizer Visualizer { get; }

    /// <summary>End the session: every entry point closes again and later requests are refused. Open screens close normally.</summary>
    public void End()
    {
        _active = false;
        _tools.End(this);
    }

    /// <summary>Start a quickstart game from the waiting title screen, as SELECT does there.</summary>
    public DeveloperToolsResult StartQuickstart(GuestContext context)
    {
        if (Refuse(DeveloperTool.Quickstart) is { } refused) return refused;
        return Call(context, "ADMG_StartQuickstart") != 0 ? DeveloperToolsResult.Ok
            : new(DeveloperToolsStatus.WrongState, "Quickstart starts from the title screen once it waits for input.");
    }

    /// <summary>Whether the running game began as a quickstart game.</summary>
    public bool IsQuickstartGame(GuestContext context) => Call(context, "ADMG_IsQuickstartGame") != 0;

    internal DeveloperToolsResult? Refuse(DeveloperTool tool)
    {
        if (!_active) return new(DeveloperToolsStatus.SessionEnded);
        if (!Tools.HasFlag(tool)) return new(DeveloperToolsStatus.ToolDisabled, tool + " is not enabled in this session.");
        return null;
    }

    internal DeveloperToolsResult? RefuseOutsideField(GuestContext context, DeveloperTool tool)
    {
        if (Refuse(tool) is { } refused) return refused;
        return _tools.Game.IsFieldIdle(context) ? null : new(DeveloperToolsStatus.WrongState, "The field is not idle.");
    }

    internal ExpansionGame Game => _tools.Game;
    internal uint Named(string name) => _tools.Named(name);
    internal uint Call(GuestContext context, string name, params uint[] args) => _tools.Call(context, name, args);
}

/// <summary>
/// The field debug menu and the actions it offers, run over the game's own operations at an idle field (use
/// <see cref="ExpansionGame.RunAtFieldBoundary"/>): warps, flags and variables, items, Pokémon and eggs, trainer and
/// random-generation inspection, and time.
/// </summary>
public sealed class DeveloperField
{
    private readonly DeveloperSession _session;
    internal DeveloperField(DeveloperSession session) => _session = session;
    private ExpansionGame Game => _session.Game;

    /// <summary>Open the upstream field debug menu, as R+START opens it.</summary>
    public DeveloperToolsResult OpenMenu(GuestContext context)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.FieldMenu) is { } refused) return refused;
        return _session.Call(context, "ADMG_OpenFieldDebugMenu") != 0 ? DeveloperToolsResult.Ok : new(DeveloperToolsStatus.WrongState, "The menu is open or the field is busy.");
    }

    /// <summary>
    /// Whether the field debug menu is open right now, however it was opened. It still answers after the session has ended.
    /// </summary>
    public bool IsMenuOpen(GuestContext context) => _session.Call(context, "ADMG_IsFieldDebugMenuOpen") != 0;

    /// <summary>Warp to a map's warp, as the menu's "Warp to map warp" does (<c>SetWarpDestinationToMapWarp</c>, <c>DoWarp</c>).</summary>
    public DeveloperToolsResult Warp(GuestContext context, MapId map, int warpId)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.FieldMenu) is { } refused) return refused;
        if (Game.Ids.Maps.NameOf(map) is null) return new(DeveloperToolsStatus.Refused, $"This build has no map {map}.");
        uint header = _session.Call(context, "GetMapHeader", map.Value);
        uint events = Game.Layout.Access("MapHeader", "events").ReadUInt(header);
        uint warps = events == 0 ? 0 : Game.Layout.Access("MapEvents", "warpCount").ReadUInt(events);
        if (warpId < 0 || warpId >= warps) return new(DeveloperToolsStatus.Refused, $"{Game.Ids.Maps.NameOf(map)} has {warps} warps.");
        _session.Call(context, "SetWarpDestinationToMapWarp", map.Value, (uint)warpId);
        _session.Call(context, "DoWarp");
        _session.Call(context, "ResetInitialPlayerAvatarState");
        return DeveloperToolsResult.Ok;
    }

    /// <summary>Warp to a tile of a map, the way a warp with no warp ID places the player.</summary>
    public DeveloperToolsResult WarpTo(GuestContext context, MapId map, int x, int y)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.FieldMenu) is { } refused) return refused;
        if (Game.Ids.Maps.NameOf(map) is null) return new(DeveloperToolsStatus.Refused, $"This build has no map {map}.");
        if (x is < 0 or > 0x7FFF || y is < 0 or > 0x7FFF) return new(DeveloperToolsStatus.Refused, "Coordinates are map tiles.");
        _session.Call(context, "SetWarpDestination", map.Value, _session.Named("WARP_ID_NONE"), (uint)x, (uint)y);
        _session.Call(context, "DoWarp");
        _session.Call(context, "ResetInitialPlayerAvatarState");
        return DeveloperToolsResult.Ok;
    }

    /// <summary>A flag as the menu's "Set flag" shows it.</summary>
    public EventStateInspection InspectFlag(GuestContext context, uint id)
    {
        var flags = Game.Flags;
        if (!flags.IsValid(id)) throw new ArgumentOutOfRangeException(nameof(id), $"Flag {id} is not a flag of this build.");
        return new(id, id <= int.MaxValue ? flags.Names.NameOf((int)id) : null, flags.Kind(id), flags.IsSaved(id), flags.Get(context, id) ? 1u : 0u);
    }

    /// <summary>A variable as the menu's "Set var" shows it.</summary>
    public EventStateInspection InspectVar(GuestContext context, uint id)
    {
        var vars = Game.Vars;
        if (!vars.IsValid(id)) throw new ArgumentOutOfRangeException(nameof(id), $"Variable {id} is not a variable of this build.");
        return new(id, id <= int.MaxValue ? vars.Names.NameOf((int)id) : null, vars.Kind(id), vars.IsSaved(id), vars.Get(context, id));
    }

    /// <summary>Set or clear a flag through the game's own rules (<see cref="ExpansionFlags"/>).</summary>
    public DeveloperToolsResult SetFlag(GuestContext context, uint id, bool value)
    {
        if (_session.Refuse(DeveloperTool.FieldMenu) is { } refused) return refused;
        if (value) Game.Flags.Set(context, id); else Game.Flags.Clear(context, id);
        return DeveloperToolsResult.Ok;
    }

    /// <summary>Set a variable through the game's own rules (<see cref="ExpansionVars"/>).</summary>
    public DeveloperToolsResult SetVar(GuestContext context, uint id, uint value)
    {
        if (_session.Refuse(DeveloperTool.FieldMenu) is { } refused) return refused;
        Game.Vars.Set(context, id, value);
        return DeveloperToolsResult.Ok;
    }

    /// <summary>Put items in the bag, as "Give item XYZ" does (<c>AddBagItem</c>); refused when the pocket is full.</summary>
    public DeveloperToolsResult GiveItem(GuestContext context, int item, int count)
    {
        if (_session.Refuse(DeveloperTool.FieldMenu) is { } refused) return refused;
        if (item <= 0 || item >= _session.Named("ITEMS_COUNT") || count is <= 0 or > 999) return new(DeveloperToolsStatus.Refused, "No such item or count.");
        return _session.Call(context, "AddBagItem", (uint)item, (uint)count) != 0 ? DeveloperToolsResult.Ok : new(DeveloperToolsStatus.Refused, "The bag has no room.");
    }

    /// <summary>Give a Pokémon made by the game's own factory, as "Pokémon (Complex)" does.</summary>
    public GiveResult GivePokemon(GuestContext context, PokemonCreation creation)
    {
        RequireField();
        return Game.PokemonFactory.Give(context, creation);
    }

    /// <summary>Give an egg of a species, as "Give Egg" does (the daycare's <c>CreateEgg</c>).</summary>
    public GiveResult GiveEgg(GuestContext context, uint species)
    {
        RequireField();
        return Game.PokemonFactory.GiveEgg(context, species);
    }

    /// <summary>Make the daycare's pending egg ready, as "Daycare Egg" does; refused without two compatible parents.</summary>
    public DeveloperToolsResult GiveDaycareEgg(GuestContext context)
    {
        if (_session.Refuse(DeveloperTool.FieldMenu) is { } refused) return refused;
        uint daycare = Guest.Memory.Read32(Game.Symbols.Address("gSaveBlock1Ptr")) + (uint)Game.Layout.Struct("SaveBlock1")["daycare"].Offset;
        int empty = unchecked((int)_session.Call(context, "Daycare_FindEmptySpot", daycare));
        if (empty is 0 or 1) return new(DeveloperToolsStatus.Refused, empty == 0 ? "The daycare holds no Pokémon." : "The daycare holds one Pokémon.");
        if (_session.Call(context, "GetDaycareCompatibilityScore", daycare) == _session.Named("PARENTS_INCOMPATIBLE"))
            return new(DeveloperToolsStatus.Refused, "The daycare's Pokémon are not compatible.");
        _session.Call(context, "TriggerPendingDaycareEgg");
        return DeveloperToolsResult.Ok;
    }

    /// <summary>A trainer as the menu's trainer page shows it, with whether the player has beaten it.</summary>
    public TrainerInspection InspectTrainer(GuestContext context, int trainerId)
    {
        RequireField();
        var trainer = Game.Trainers[trainerId];
        bool defeated = _session.Call(context, "HasTrainerBeenFought", (uint)trainerId) != 0;
        var party = trainer.Party.Select(m => (m.Species, m.Level, m.HeldItem)).ToList();
        return new(trainerId, trainer.ConstantName, trainer.Name, trainer.TrainerClass, defeated, trainer.BattleType != 0, party);
    }

    /// <summary>Draw <paramref name="count"/> species from a ruleset, as "Test Species Randomizer" lists 27 (it uses the game's random numbers).</summary>
    public IReadOnlyList<RandomResult> SampleSpecies(GuestContext context, RandomRuleset ruleset, int count = 27)
    {
        RequireField();
        if (count is <= 0 or > 1000) throw new ArgumentOutOfRangeException(nameof(count));
        return [.. Enumerable.Range(0, count).Select(_ => Game.RandomGeneration.GenerateSpecies(context, ruleset))];
    }

    /// <summary>Draw <paramref name="count"/> items from a ruleset, as "Test Item Randomizer" does.</summary>
    public IReadOnlyList<RandomResult> SampleItems(GuestContext context, RandomRuleset ruleset, int count = 27)
    {
        RequireField();
        if (count is <= 0 or > 1000) throw new ArgumentOutOfRangeException(nameof(count));
        return [.. Enumerable.Range(0, count).Select(_ => Game.RandomGeneration.GenerateItem(context, ruleset))];
    }

    /// <summary>Move the clock forward to the start of a time of day and reload the map, as "Set time of day" does.</summary>
    public DeveloperToolsResult SetTimeOfDay(GuestContext context, DebugTimeOfDay time)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.FieldMenu) is { } refused) return refused;
        if (!Game.Clock.IsActive(context)) return new(DeveloperToolsStatus.ClockInactive);
        string begin = time switch
        {
            DebugTimeOfDay.Morning => "ADMG_MORNING_HOUR_BEGIN", DebugTimeOfDay.Day => "ADMG_DAY_HOUR_BEGIN",
            DebugTimeOfDay.Evening => "ADMG_EVENING_HOUR_BEGIN", DebugTimeOfDay.Night => "ADMG_NIGHT_HOUR_BEGIN",
            _ => throw new ArgumentOutOfRangeException(nameof(time)),
        };
        uint hour = _session.Call(context, "ADMG_GetTimeOfDayHour", _session.Named(begin));
        if (_session.Call(context, "FakeRtc_TryForwardTimeTo", hour, 0, 0) != 1) return new(DeveloperToolsStatus.Refused, "The clock refused the change.");
        ReloadMap(context);
        return DeveloperToolsResult.Ok;
    }

    /// <summary>Advance the clock to a weekday (<c>WEEKDAY_SUN</c> 0 … <c>WEEKDAY_SAT</c> 6) and reload, as "Set weekday" does.</summary>
    public DeveloperToolsResult SetWeekday(GuestContext context, int weekday)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.FieldMenu) is { } refused) return refused;
        if (!Game.Clock.IsActive(context)) return new(DeveloperToolsStatus.ClockInactive);
        uint days = _session.Named("WEEKDAY_COUNT");
        if (weekday < 0 || weekday >= days) return new(DeveloperToolsStatus.Refused, "Weekdays are WEEKDAY_SUN to WEEKDAY_SAT.");
        uint rtc = _session.Call(context, "FakeRtc_GetCurrentTime");
        uint current = Game.Layout.Access("SiiRtcInfo", "dayOfWeek").ReadUInt(rtc);
        uint add = ((uint)weekday + days - current) % days;
        if (_session.Call(context, "FakeRtc_TryAdvanceTimeBy", add, 0, 0, 0) != 1) return new(DeveloperToolsStatus.Refused, "The clock refused the change.");
        ReloadMap(context);
        return DeveloperToolsResult.Ok;
    }

    /// <summary>Run the game's daily events again (<c>DoDailyEvents(1)</c>) and reload, as "Redo daily events" does.</summary>
    public DeveloperToolsResult RedoDailyEvents(GuestContext context)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.FieldMenu) is { } refused) return refused;
        _session.Call(context, "DoDailyEvents", 1);
        ReloadMap(context);
        return DeveloperToolsResult.Ok;
    }

    // The debug menu reloads with CB2_LoadMap after a time change; here the warp is set to where the player stands first.
    private void ReloadMap(GuestContext context)
    {
        uint save1 = Guest.Memory.Read32(Game.Symbols.Address("gSaveBlock1Ptr"));
        var layout = Game.Layout.Struct("SaveBlock1");
        uint pos = save1 + (uint)layout["pos"].Offset;
        uint x = Guest.Memory.Read16(pos + (uint)Game.Layout.Struct("Coords16")["x"].Offset), y = Guest.Memory.Read16(pos + (uint)Game.Layout.Struct("Coords16")["y"].Offset);
        uint map = Guest.Memory.Read32(save1 + (uint)layout["location"].Offset);
        _session.Call(context, "SetWarpDestination", map, _session.Named("WARP_ID_NONE"), x, y);
        _session.Call(context, "WarpIntoMap");
        _session.Call(context, "SetMainCallback2", Game.Symbols.Address("CB2_LoadMap") | 1u);
    }

    private void RequireField()
    {
        if (_session.Refuse(DeveloperTool.FieldMenu) is { } refused) throw new InvalidOperationException(refused.Detail ?? refused.Status.ToString());
    }
}

/// <summary>
/// The battle debug menu of a development battle. <see cref="Open"/> queues it for the player's next action choice (as SELECT);
/// <see cref="Apply"/> and <see cref="ForceResult"/> act while it is open and are written back by the menu itself when it
/// closes. Link and recorded battles are refused.
/// </summary>
public sealed class BattleDebug
{
    private readonly DeveloperSession _session;
    internal BattleDebug(DeveloperSession session) => _session = session;
    private ExpansionGame Game => _session.Game;

    /// <summary>Where the battle debug menu is right now. It still answers after the session has ended.</summary>
    public BattleDebugState State(GuestContext context) => (BattleDebugState)_session.Call(context, "ADMG_GetBattleDebugMenuState");

    /// <summary>The battler the open menu shows, or null when it is closed.</summary>
    public int? SelectedBattler(GuestContext context)
    {
        uint battler = _session.Call(context, "ADMG_GetBattleDebugBattler");
        return battler >= _session.Named("MAX_BATTLERS_COUNT") ? null : (int)battler;
    }

    /// <summary>Every battler of the running battle, as the menu shows them (gBattleMons).</summary>
    public IReadOnlyList<BattlerInspection> Query(GuestContext context)
    {
        if (_session.Refuse(DeveloperTool.BattleMenu) is { } refused) throw new InvalidOperationException(refused.Detail ?? refused.Status.ToString());
        uint main = Game.Symbols.Address("gMain");
        if (Game.Layout.Access("Main", "inBattle").ReadUInt(main) == 0) throw new InvalidOperationException("No battle is running.");
        int count = Guest.Memory.Read8(Game.Symbols.Address("gBattlersCount"));
        uint absent = Guest.Memory.Read8(Game.Symbols.Address("gAbsentBattlerFlags"));
        var layout = Game.Layout.Struct("BattlePokemon");
        uint stats = _session.Named("NUM_BATTLE_STATS"), moves = _session.Named("MAX_MON_MOVES");
        var list = new List<BattlerInspection>();
        for (int b = 0; b < count; b++)
        {
            uint mon = Game.Symbols.Address("gBattleMons") + (uint)(b * layout.Size);
            uint F(string field) => Game.Layout.Access("BattlePokemon", field).ReadUInt(mon);
            uint moveArray = mon + (uint)layout["moves"].Offset, ppArray = mon + (uint)layout["pp"].Offset, stageArray = mon + (uint)layout["statStages"].Offset;
            int moveSize = layout["moves"].Size / (int)moves;
            list.Add(new(b, (int)F("species"), (int)F("level"), (int)F("hp"), (int)F("maxHP"), F("status1"), (int)F("ability"), (int)F("item"),
                [.. Enumerable.Range(0, (int)moves).Select(i => moveSize == 4 ? (int)Guest.Memory.Read32(moveArray + (uint)(4 * i)) : (int)Guest.Memory.Read16(moveArray + (uint)(2 * i)))],
                [.. Enumerable.Range(0, (int)moves).Select(i => (int)Guest.Memory.Read8(ppArray + (uint)i))],
                [.. Enumerable.Range(0, (int)stats).Select(i => (int)(sbyte)Guest.Memory.Read8(stageArray + (uint)i))],
                (absent & (1u << b)) != 0));
        }
        return list;
    }

    /// <summary>Open the menu at the player's next action choice.</summary>
    public DeveloperToolsResult Open(GuestContext context)
    {
        if (_session.Refuse(DeveloperTool.BattleMenu) is { } refused) return refused;
        return _session.Call(context, "ADMG_RequestBattleDebugMenu") != 0 ? DeveloperToolsResult.Ok
            : new(DeveloperToolsStatus.WrongState, "No battle is running, or it is a link or recorded battle.");
    }

    /// <summary>Withdraw a request that has not opened the menu yet.</summary>
    public bool CancelOpen(GuestContext context) => _session.Call(context, "ADMG_CancelBattleDebugRequest") != 0;

    /// <summary>
    /// Change one value of a battler while the menu is open. A stat stage is the stored stage, 0–12 with 6 neutral; the menu
    /// shows it as -6 to +6 (value 8 shows as +2).
    /// </summary>
    public DeveloperToolsResult Apply(GuestContext context, int battler, BattleDebugField field, int value, int index = 0)
    {
        if (_session.Refuse(DeveloperTool.BattleMenu) is { } refused) return refused;
        if (State(context) != BattleDebugState.Open) return new(DeveloperToolsStatus.WrongState, "The battle debug menu is not open.");
        string name = field switch
        {
            BattleDebugField.Hp => "ADMG_BATTLE_DEBUG_HP", BattleDebugField.MaxHp => "ADMG_BATTLE_DEBUG_MAX_HP",
            BattleDebugField.Status1 => "ADMG_BATTLE_DEBUG_STATUS1", BattleDebugField.HeldItem => "ADMG_BATTLE_DEBUG_HELD_ITEM",
            BattleDebugField.Ability => "ADMG_BATTLE_DEBUG_ABILITY", BattleDebugField.Move => "ADMG_BATTLE_DEBUG_MOVE",
            BattleDebugField.Pp => "ADMG_BATTLE_DEBUG_PP", BattleDebugField.StatStage => "ADMG_BATTLE_DEBUG_STAT_STAGE",
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
        if (battler < 0 || index < 0 || value < 0) return new(DeveloperToolsStatus.Refused, "Negative battler, index or value.");
        return _session.Call(context, "ADMG_BattleDebugSetValue", (uint)battler, _session.Named(name), (uint)index, (uint)value) != 0
            ? DeveloperToolsResult.Ok : new(DeveloperToolsStatus.Refused, $"The game refused {field} = {value} for battler {battler}.");
    }

    /// <summary>End the battle with an outcome while the menu is open, as its Instant Win does; running is for wild battles.</summary>
    public DeveloperToolsResult ForceResult(GuestContext context, BattleDebugOutcome outcome)
    {
        if (_session.Refuse(DeveloperTool.BattleMenu) is { } refused) return refused;
        if (State(context) != BattleDebugState.Open) return new(DeveloperToolsStatus.WrongState, "The battle debug menu is not open.");
        uint value = _session.Named(outcome switch
        {
            BattleDebugOutcome.Won => "B_OUTCOME_WON", BattleDebugOutcome.Lost => "B_OUTCOME_LOST",
            BattleDebugOutcome.Drew => "B_OUTCOME_DREW", BattleDebugOutcome.Ran => "B_OUTCOME_RAN",
            _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
        });
        return _session.Call(context, "ADMG_BattleDebugForceOutcome", value) != 0 ? DeveloperToolsResult.Ok
            : new(DeveloperToolsStatus.Refused, "A trainer battle cannot be run from.");
    }

    /// <summary>Close the menu (as SELECT does); the menu writes the edited battlers back to their party Pokémon.</summary>
    public DeveloperToolsResult Close(GuestContext context)
    {
        if (!_session.IsActive) return new(DeveloperToolsStatus.SessionEnded);
        return _session.Call(context, "ADMG_CloseBattleDebugMenu") != 0 ? DeveloperToolsResult.Ok : new(DeveloperToolsStatus.WrongState, "The battle debug menu is not open.");
    }
}

/// <summary>The Pokémon sprite visualizer, opened from an idle field as a modal screen that returns to the field when closed (B).</summary>
public sealed class SpriteVisualizer
{
    private readonly DeveloperSession _session;
    internal SpriteVisualizer(DeveloperSession session) => _session = session;

    /// <summary>Open the visualizer on a species, shiny or not, female where the species looks different.</summary>
    public DeveloperToolsResult Open(GuestContext context, uint species, bool shiny = false, bool female = false)
    {
        if (_session.RefuseOutsideField(context, DeveloperTool.SpriteVisualizer) is { } refused) return refused;
        return _session.Call(context, "ADMG_OpenSpriteVisualizer", species, shiny ? 1u : 0u, female ? 1u : 0u) != 0 ? DeveloperToolsResult.Ok
            : new(DeveloperToolsStatus.Refused, $"Species {species} is not enabled in this build, or the field is busy.");
    }

    /// <summary>What the running visualizer shows, or null when it is not running.</summary>
    public SpriteVisualizerState? Query(GuestContext context)
    {
        uint V(string key) => _session.Call(context, "ADMG_GetSpriteVisualizerValue", _session.Named(key));
        uint species = V("ADMG_VISUALIZER_SPECIES");
        if (species == uint.MaxValue) return null;
        return new((int)species, V("ADMG_VISUALIZER_SHINY") != 0, V("ADMG_VISUALIZER_FEMALE") != 0, (int)V("ADMG_VISUALIZER_FRONT_ANIM"),
            (int)V("ADMG_VISUALIZER_BACK_ANIM"), (int)V("ADMG_VISUALIZER_BATTLE_ENVIRONMENT"), (int)V("ADMG_VISUALIZER_MOVE_BACKGROUND"),
            (int)V("ADMG_VISUALIZER_SUBMENU"), (int)V("ADMG_VISUALIZER_OPTION_ROW"), V("ADMG_VISUALIZER_FRONT_ANIMATING") != 0,
            V("ADMG_VISUALIZER_BACK_ANIMATING") != 0, V("ADMG_VISUALIZER_ICON_IMAGE"), (int)V("ADMG_VISUALIZER_FRONT_SPRITE"),
            (int)V("ADMG_VISUALIZER_BACK_SPRITE"), (int)V("ADMG_VISUALIZER_ICON_SPRITE"));
    }
}

public sealed partial class ExpansionGame
{
    private GameDeveloperTools? _developerTools;
    /// <summary>The Expansion's developer screens and actions, for development sessions (<see cref="GameDeveloperTools"/>).</summary>
    public GameDeveloperTools DeveloperTools => CreateOnce(ref _developerTools, () => new GameDeveloperTools(this));
}
