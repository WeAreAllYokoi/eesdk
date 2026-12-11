namespace EmeraldExpansion.Sdk;

/// <summary>
/// Asks before a player forfeits a link battle (<see cref="GameLinkBattles"/>). The game asks in ordinary trainer battles
/// but not in link ones, and the build has that test (<c>CanPlayerForfeitNormalTrainerBattle</c>) inlined in
/// <c>HandleTurnActionSelectionState</c>, so it can't be hooked. While a player's last reply reads as Run, the
/// battle counts as a Trainer Hill one for the length of each call, which asks the Battle Frontier's question
/// (src/battle_main.c:4142-4158).
/// </summary>
internal sealed class GameLinkForfeitQuestion
{
    // include/battle.h:46, 323-330; include/constants/battle.h:75, 127
    private const byte BActionRun = 3;
    private const uint BattleTypeTrainerHill = 1u << 26;
    private const uint BufferBOffset = 0x810, BufferStride = 0x200;
    private const int MaxBattlersCount = 4;

    private readonly uint _resources, _typeFlags, _battlersCount;

    public GameLinkForfeitQuestion(ExpansionGame game)
    {
        _resources = game.Symbols.Address("gBattleResources");
        _typeFlags = game.Symbols.Address("gBattleTypeFlags");
        _battlersCount = game.Symbols.Address("gBattlersCount");
    }

    /// <summary>Runs <c>HandleTurnActionSelectionState</c> (<paramref name="next"/>), with the question if a player chose Run.</summary>
    public void Ask(Action next)
    {
        int count = Math.Min((int)Guest.Memory.Peek<byte>(_battlersCount), MaxBattlersCount);
        if (!AnyoneRuns(count))
        {
            next();
            return;
        }

        uint flags = Guest.Memory.Peek<uint>(_typeFlags);
        Guest.Memory.Write32(_typeFlags, flags | BattleTypeTrainerHill);
        try
        {
            next();
        }
        finally
        {
            Guest.Memory.Write32(_typeFlags, flags);
        }
    }

    private bool AnyoneRuns(int count)
    {
        uint resources = Guest.Memory.Peek<uint>(_resources);
        return resources != 0 && Enumerable.Range(0, count)
            .Any(battler => Guest.Memory.Peek<byte>(resources + BufferBOffset + (uint)battler * BufferStride + 1) == BActionRun);
    }
}
