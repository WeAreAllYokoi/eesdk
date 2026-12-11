
namespace EmeraldExpansion.Sdk;

/// <summary>What a story companion lets the player do while it follows (FOLLOWER_NPC_FLAG_*, include/constants/follower_npc.h).</summary>
[Flags]
public enum CompanionAbilities : uint
{
    /// <summary>No abilities: the player can't bike, leave the route, Surf, use Waterfall or Dive.</summary>
    None = 0,
    /// <summary>The player may ride the Bike (<c>FOLLOWER_NPC_FLAG_CAN_BIKE</c>).</summary>
    Bike = 0x2,
    /// <summary>The player may leave by Fly, Teleport, Escape Rope and the like (<c>FOLLOWER_NPC_FLAG_CAN_LEAVE_ROUTE</c>).</summary>
    LeaveRoute = 0x4,
    /// <summary>The player may Surf (<c>FOLLOWER_NPC_FLAG_CAN_SURF</c>).</summary>
    Surf = 0x8,
    /// <summary>The player may use Waterfall (<c>FOLLOWER_NPC_FLAG_CAN_WATERFALL</c>).</summary>
    Waterfall = 0x10,
    /// <summary>The player may Dive (<c>FOLLOWER_NPC_FLAG_CAN_DIVE</c>).</summary>
    Dive = 0x20,
    /// <summary>The companion is removed if the player whites out (<c>FOLLOWER_NPC_FLAG_CLEAR_ON_WHITE_OUT</c>).</summary>
    ClearOnWhiteOut = 0x80,
    /// <summary><see cref="Bike"/> and <see cref="LeaveRoute"/> (<c>FOLLOWER_NPC_FLAG_ALL_LAND</c>).</summary>
    AllLand = Bike | LeaveRoute,
    /// <summary><see cref="Surf"/>, <see cref="Waterfall"/> and <see cref="Dive"/> (<c>FOLLOWER_NPC_FLAG_ALL_WATER</c>).</summary>
    AllWater = Surf | Waterfall | Dive,
    /// <summary>Every flag above, <see cref="ClearOnWhiteOut"/> included (<c>FOLLOWER_NPC_FLAG_ALL</c>).</summary>
    All = AllLand | AllWater | ClearOnWhiteOut,
}

/// <summary>
/// The companion now: its object, graphics, abilities, battle partner (0 for none; PARTNER_STEVEN is 1), the event flag it was
/// turned from (0 for a created one), whether it is hidden, and the script talking to it runs (0 for none).
/// </summary>
public sealed record CompanionState(uint ObjectEventId, uint GraphicsId, CompanionAbilities Abilities, uint BattlePartner, uint EventFlag, bool Hidden, uint Dialogue);

/// <summary>
/// The story companion (Expansion's NPC follower, FNPC_ENABLE_NPC_FOLLOWERS, selected with
/// <c>game.Config.ConfigureNamed("FNPC_ENABLE_NPC_FOLLOWERS", "TRUE")</c>): its state, kept in a record saved with the game. Scripts
/// assign, hide, face, move, re-partner and dismiss it with the ScriptBuilder's follower commands (<c>SetFollowerNpc</c>,
/// <c>CreateFollowerNpc</c>, <c>HideFollowerNpc</c>, <c>FaceFollowerNpc</c>, <c>ChangeFollowerBattler</c>, <c>DestroyFollowerNpc</c>,
/// and movements of OBJ_EVENT_ID_NPC_FOLLOWER); the game moves it with the player through steps, doors, Surf and warps itself.
/// </summary>
public sealed class GameCompanion
{
    /// <summary>
    /// The native functions, fields and constants the companion API uses. They are checked the first time
    /// <see cref="ExpansionGame.Companion"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_NPCFollowerStateAvailable()->u32", "PlayerHasFollowerNPC()->u32", "GetFollowerNPCData(u32)->u32", "GetFollowerNPCScriptPointer()->ptr",
            "ClearFollowerNPCData()->void", "DestroyFollowerNPC()->void"],
        fields: ["ObjectEvent.invisible"],
        constants: ["FNPC_DATA_OBJ_ID", "FNPC_DATA_GFX_ID", "FNPC_DATA_FOLLOWER_FLAGS", "FNPC_DATA_BATTLE_PARTNER", "FNPC_DATA_EVENT_FLAG", "OBJECT_EVENTS_COUNT",
            "PARTNER_COUNT"]);

    private readonly ExpansionGame _game;

    internal GameCompanion(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "story companion");
    }

    /// <summary>Whether a companion can exist now (the feature is selected and its saved record is attached).</summary>
    public bool IsAvailable(GuestContext context) => _game.Functions.Call(context, "ADMG_NPCFollowerStateAvailable").Value != 0;

    /// <summary>The companion following the player now, or null.</summary>
    public CompanionState? Current(GuestContext context)
    {
        if (!IsAvailable(context) || _game.Functions.Call(context, "PlayerHasFollowerNPC").Value == 0) return null;
        uint Data(string type) => _game.Functions.Call(context, "GetFollowerNPCData", Named("FNPC_DATA_" + type)).Value;
        uint id = Data("OBJ_ID");
        bool hidden = id < Named("OBJECT_EVENTS_COUNT")
            && _game.Layout.Access("ObjectEvent", "invisible").ReadUInt(_game.Symbols.Address("gObjectEvents") + id * (uint)_game.Layout.Struct("ObjectEvent").Size) != 0;
        return new(id, Data("GFX_ID"), (CompanionAbilities)Data("FOLLOWER_FLAGS") & CompanionAbilities.All, Data("BATTLE_PARTNER"), Data("EVENT_FLAG"), hidden,
            _game.Functions.Call(context, "GetFollowerNPCScriptPointer").Value);
    }

    /// <summary>Whether a partner ID is one the game's battles accept (1 to PARTNER_COUNT - 1; 0 means none).</summary>
    public bool IsBattlePartner(uint partner) => partner >= 1 && partner < Named("PARTNER_COUNT");

    /// <summary>Removes the companion's object and clears its record, as <c>destroyfollowernpc</c> does (game thread, idle field).</summary>
    public void Dismiss(GuestContext context)
    {
        if (Current(context) is not null) _game.Functions.Call(context, "DestroyFollowerNPC");
        else _game.Functions.Call(context, "ClearFollowerNPCData");
    }

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no companion identity {name}.");
}

public sealed partial class ExpansionGame
{
    private GameCompanion? _companion;
    /// <summary>The story companion (<see cref="GameCompanion"/>).</summary>
    public GameCompanion Companion => CreateOnce(ref _companion, () => new GameCompanion(this));
}
