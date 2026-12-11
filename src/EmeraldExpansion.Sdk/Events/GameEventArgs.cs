namespace EmeraldExpansion.Sdk;

/// <summary>
/// What a <see cref="GameEvents"/> handler gets: the game and the registers of the game function the event was raised from.
/// Like the <see cref="GuestContext"/> it carries, it is valid only while your handler runs.
/// </summary>
public class GameEventContext
{
    internal GameEventContext(ExpansionGame game, GuestContext guest)
    {
        Game = game;
        Guest = guest;
    }

    /// <summary>The game, as the mod that subscribed sees it.</summary>
    public ExpansionGame Game { get; }

    /// <summary>
    /// The game's registers inside the function the event was raised from. Pass it to <see cref="IGameFunctions.Call"/>,
    /// <see cref="ExpansionFlags.Get"/> and the like; leave the registers themselves alone unless the event says otherwise.
    /// </summary>
    public GuestContext Guest { get; }
}

/// <summary>The map the player is entering. See <see cref="GameEvents.MapEntered"/>.</summary>
public sealed class MapEnteredContext : GameEventContext
{
    internal MapEnteredContext(ExpansionGame game, GuestContext guest, MapId map)
        : base(game, guest)
    {
        Map = map;
    }

    /// <summary>
    /// The map, as <c>gSaveBlock1Ptr-&gt;location</c> holds it: its <c>mapId</c> on build 46, where a map added at run time has
    /// no group or number (<see cref="MapId.IsAdded"/>), or its group and number on a build before 37.
    /// </summary>
    public MapId Map { get; }

    /// <summary>The map's <c>MAP_</c> name, or null for a map the build has no name for (one added at run time, for one).</summary>
    public string? MapName => Game.Ids.Maps.NameOf(Map);
}

/// <summary>A Pokémon <c>CreateBoxMon</c> has just built. See <see cref="GameEvents.MonCreated"/>.</summary>
public sealed class MonCreatedContext : GameEventContext
{
    internal MonCreatedContext(ExpansionGame game, GuestContext guest, uint boxMonAddress, int species, int level, uint personality)
        : base(game, guest)
    {
        BoxMonAddress = boxMonAddress;
        Species = species;
        Level = level;
        Personality = personality;
    }

    /// <summary>
    /// Where the game built the <c>struct BoxPokemon</c> (its first argument). It is often the start of a <c>struct Pokemon</c>
    /// in a party, but can be a local on the game's stack that the caller copies somewhere afterwards, so read it here.
    /// </summary>
    public uint BoxMonAddress { get; }

    /// <summary>The species it was asked to create (<see cref="GameIds.Species"/>).</summary>
    public int Species { get; }

    /// <summary>The level it was asked to create, which sets its experience.</summary>
    public int Level { get; }

    /// <summary>The personality value it was given.</summary>
    public uint Personality { get; }
}

/// <summary>A flag that a game accessor changed. See <see cref="GameEvents.FlagChanged"/>.</summary>
public sealed class FlagChangedContext : GameEventContext
{
    internal FlagChangedContext(ExpansionGame game, GuestContext guest, string function, uint id, bool oldValue, bool newValue)
        : base(game, guest)
    {
        Function = function;
        Id = id;
        OldValue = oldValue;
        NewValue = newValue;
    }

    /// <summary>The accessor that changed it: <c>FlagSet</c>, <c>FlagClear</c> or <c>FlagToggle</c>.</summary>
    public string Function { get; }

    /// <summary>
    /// The flag, all 32 bits of it: an added trainer's defeat flag is <c>0x10000</c> or more on build 46
    /// (<see cref="FlagVarKind.SavedExtended"/>).
    /// </summary>
    public uint Id { get; }

    /// <summary>The flag's <c>FLAG_</c> name, or null if the build has none for it (an added trainer's defeat flag has none).</summary>
    public string? Name => Id <= int.MaxValue ? Game.Ids.Flags.NameOf((int)Id) : null;

    /// <summary>What it was before the call.</summary>
    public bool OldValue { get; }

    /// <summary>What it is now.</summary>
    public bool NewValue { get; }
}

/// <summary>A var that <c>VarSet</c> changed. See <see cref="GameEvents.VarChanged"/>.</summary>
public sealed class VarChangedContext : GameEventContext
{
    internal VarChangedContext(ExpansionGame game, GuestContext guest, uint id, uint oldValue, uint newValue)
        : base(game, guest)
    {
        Id = id;
        OldValue = oldValue;
        NewValue = newValue;
    }

    /// <summary>The var. Var ids are 16 bits in the game (<c>VarSet(u16, u32)</c> on build 46); the SDK keeps every id a <c>uint</c>.</summary>
    public uint Id { get; }

    /// <summary>The var's <c>VAR_</c> name, or null if the build has none for it.</summary>
    public string? Name => Id <= int.MaxValue ? Game.Ids.Vars.NameOf((int)Id) : null;

    /// <summary>What it was before the call (32 bits in a registry-capable build).</summary>
    public uint OldValue { get; }

    /// <summary>What it is now.</summary>
    public uint NewValue { get; }
}

/// <summary>The kind of battle, from <c>gBattleTypeFlags</c>. See <see cref="BattleInfo"/>.</summary>
public enum BattleKind
{
    /// <summary>A battle whose kind the running build's flags do not let the SDK tell apart.</summary>
    Unknown = 0,

    /// <summary>A wild battle (<c>BATTLE_TYPE_LINK</c> and <c>BATTLE_TYPE_TRAINER</c> both clear).</summary>
    Wild = 1,

    /// <summary>A trainer battle (<c>BATTLE_TYPE_TRAINER</c> set, <c>BATTLE_TYPE_LINK</c> clear).</summary>
    Trainer = 2,

    /// <summary>A link battle (<c>BATTLE_TYPE_LINK</c> set).</summary>
    Link = 3,
}

/// <summary>How a wild battle was started, from the <c>BattleSetup_Start*</c> entry point that queued it. See <see cref="BattleInfo"/>.</summary>
public enum WildBattleSource
{
    /// <summary>Not a wild battle (<see cref="BattleInfo.Kind"/> is not <see cref="BattleKind.Wild"/>).</summary>
    NotWild = 0,

    /// <summary>
    /// A wild encounter (grass, water, fishing, rock smash), set up through <c>BattleSetup_StartWildBattle</c> or
    /// <c>BattleSetup_StartDoubleWildBattle</c>.
    /// </summary>
    Encounter = 1,

    /// <summary>
    /// A scripted or static wild battle, set up through <c>BattleSetup_StartScriptedWildBattle</c>,
    /// <c>BattleSetup_StartScriptedDoubleWildBattle</c>, <c>BattleSetup_StartLegendaryBattle</c>,
    /// <c>BattleSetup_StartLatiBattle</c>, <c>StartGroudonKyogreBattle</c>, <c>StartRegiBattle</c> or <c>StartMarowakBattle</c>.
    /// </summary>
    Scripted = 2,

    /// <summary>A roaming Pokémon battle, set up through <c>BattleSetup_StartRoamerBattle</c>.</summary>
    Roamer = 3,

    /// <summary>
    /// A wild battle not started by any of the tracked <c>BattleSetup_Start*</c> entry points (for example Battle Pike,
    /// a catch tutorial, debug battle, or a mod's own battle setup), or on a build that lacks those functions.
    /// </summary>
    Unknown = 4,
}

/// <summary>Where and what kind of battle the game is in. See <see cref="GameEvents.CurrentBattle"/>.</summary>
public sealed record BattleInfo
{
    internal BattleInfo(
        int regionMapSectionId,
        BattleKind kind,
        WildBattleSource wildSource,
        uint typeFlags)
    {
        RegionMapSectionId = regionMapSectionId;
        Kind = kind;
        WildSource = wildSource;
        TypeFlags = typeFlags;
    }

    /// <summary>The region map section the battle happens in (<c>gMapHeader.regionMapSectionId</c>, a <c>MAPSEC_</c> id).</summary>
    public int RegionMapSectionId { get; }

    /// <summary>The kind of battle, from <c>gBattleTypeFlags</c>.</summary>
    public BattleKind Kind { get; }

    /// <summary>
    /// How a wild battle was started, from the <c>BattleSetup_Start*</c> function that queued it. Always
    /// <see cref="WildBattleSource.NotWild"/> when <see cref="Kind"/> is not <see cref="BattleKind.Wild"/>.
    /// </summary>
    public WildBattleSource WildSource { get; }

    /// <summary>
    /// The raw <c>gBattleTypeFlags</c> bitmask at the battle's commit point. Resolve the build's <c>BATTLE_TYPE_*</c> bits
    /// through <see cref="Layout.SdkLayout.Constant"/> to distinguish Frontier, Trainer Hill, Secret Base, Safari and other battle modes.
    /// </summary>
    public uint TypeFlags { get; }
}

/// <summary>A player-party Pokémon whose HP reached 0 during a battle. See <see cref="GameEvents.PokemonFainted"/>.</summary>
public sealed class PokemonFaintedContext : GameEventContext
{
    internal PokemonFaintedContext(ExpansionGame game, GuestContext guest, int slot, uint personality, uint originalTrainerId, int species, BattleInfo? battle)
        : base(game, guest)
    {
        Slot = slot;
        Personality = personality;
        OriginalTrainerId = originalTrainerId;
        Species = species;
        Battle = battle;
    }

    /// <summary>The party slot (0-5) that held the Pokémon when its HP reached 0.</summary>
    public int Slot { get; }

    /// <summary>The Pokémon's 32-bit personality value.</summary>
    public uint Personality { get; }

    /// <summary>The original trainer's full 32-bit id; the ID No. the game shows is the low 16 bits.</summary>
    public uint OriginalTrainerId { get; }

    /// <summary>The Pokémon's species id (<see cref="GameIds.Species"/>).</summary>
    public int Species { get; }

    /// <summary>
    /// The battle in which the Pokémon fainted (the same <see cref="BattleInfo"/> returned by
    /// <see cref="GameEvents.CurrentBattle"/>), or null if the battle started before <see cref="GameEvents.PokemonFainted"/>
    /// or battle tracking was installed.
    /// </summary>
    public BattleInfo? Battle { get; }
}
