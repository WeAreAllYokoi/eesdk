using AGBModern;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The moments worth saving at once: a battle's end with its outcome, and a badge flag set; a map entry, another flag and a
/// link battle's end raise none. The battle event is hooked only once someone listens.
/// </summary>
public sealed class GameSaveMomentsTests
{
    private const ushort Badge1 = 0x0867;            // FLAG_BADGE01_GET
    private const ushort Badge8 = 0x086E;            // FLAG_BADGE08_GET
    private const ushort AfterBadges = 0x086F;       // the flag after the last badge
    private const ushort FreeFlag = 0x0020;          // FLAG_UNUSED_0x020
    private const ushort SpecialFlag = 0x4000;       // not in the save: the SDK can only read it by calling FlagGet

    [Fact]
    public void ABattlesEndAndABadgeAreMomentsAndTheBattleEventIsHookedOnceSomeoneListens()
    {
        FakeAccessors.Reset();
        ExpansionGame? game = null;
        GameSaveMoments? moments = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            game = ModSession.Attach(mod);
            moments = new GameSaveMoments(game);
        });

        Assert.Empty(game!.Events.Installed);
        var log = new List<string>();
        moments!.Moment += m => log.Add($"{m.Kind} {m.Detail}");
        Assert.Equal(["BattleEnded"], game.Events.Installed);

        // A catch: the battle leaves its outcome, B_OUTCOME_CAUGHT, in gSpecialVar_Result
        uint result = game.Symbols.Address("gSpecialVar_Result");
        EndBattle(result, 7);
        EndBattle(result, 1);
        EndBattle(result, 200);
        Assert.Equal(["BattleEnded caught", "BattleEnded won", "BattleEnded outcome 200"], log);

        // A link battle's end is the link controllers' own: no moment
        log.Clear();
        FakeAccessors.LinkedPlayersConnected = true;
        EndBattle(result, 1);
        FakeAccessors.LinkedPlayersConnected = false;
        Memory.Poke<byte>(FakeAccessors.InBattleByte) = 0;
        Assert.Empty(log);

        // Each badge once, when it is set; other flags, a badge set again or cleared, raise none
        FakeAccessors.Run("FlagSet", Badge1);
        FakeAccessors.Run("FlagSet", Badge1);
        FakeAccessors.Run("FlagClear", Badge1);
        FakeAccessors.Run("FlagSet", FreeFlag);
        FakeAccessors.Run("FlagSet", AfterBadges);
        FakeAccessors.Run("FlagSet", Badge8);
        Assert.Equal(["BadgeEarned FLAG_BADGE01_GET", "BadgeEarned FLAG_BADGE08_GET"], log);

        // Nor does entering a map: its event isn't hooked
        Assert.DoesNotContain("MapEntered", game.Events.Installed);
    }

    [Fact]
    public void ListeningForMomentsRunsNoGameFunctionOfItsOwn()
    {
        FakeAccessors.Reset();
        GameSaveMoments? moments = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => moments = new GameSaveMoments(ModSession.Attach(mod)));
        var log = new List<string>();
        moments!.Moment += m => log.Add($"{m.Kind} {m.Detail}");
        FakeAccessors.TakeCalls();

        foreach (string function in (string[])["FlagSet", "FlagClear", "FlagToggle"])
        {
            foreach (uint flag in (uint[])[SpecialFlag, FreeFlag, Badge1])
            {
                FakeAccessors.Run(function, flag);
                Assert.Equal([$"{function} {flag:X}"], FakeAccessors.TakeCalls());
            }
        }

        Assert.Equal(["BadgeEarned FLAG_BADGE01_GET", "BadgeEarned FLAG_BADGE01_GET"], log);
    }

    // A battle in the field ends: gMain.inBattle set, the outcome left where the game leaves it, then the return to the field
    private static void EndBattle(uint result, ushort outcome)
    {
        Memory.Poke<byte>(FakeAccessors.InBattleByte) |= 0x02;
        Memory.Poke<ushort>(result) = outcome;
        FakeAccessors.Run("ReturnFromBattleToOverworld");
    }
}
