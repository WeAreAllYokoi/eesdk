using ADMG101.ModApi.Link;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Link battles started from the overworld: what a host may ask of them, and that trades and battles share one link session
/// per game. The battle itself, from the linkup to the return to the field, runs on ADMG-101's game server bench
/// against the real game.
/// </summary>
public sealed class GameLinkBattlesTests
{
    [Fact]
    public void OneBattleAtATimeFromSeatZeroOrOneAndABattleThatHasntLinkedCanBeCancelled()
    {
        FakeAccessors.Reset();
        GameLinkBattles? battles = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => battles = new GameLinkBattles(ModSession.Attach(mod)));

        var ends = new List<LinkBattleEnd>();
        Assert.Throws<ArgumentOutOfRangeException>(() => battles!.StartBattle(2, new(), () => { }, ends.Add));
        Assert.Throws<ArgumentOutOfRangeException>(() => battles!.StartBattle(-1, new(), () => { }, ends.Add));
        Assert.Throws<ArgumentNullException>(() => battles!.StartBattle(0, new(), null!, ends.Add));
        Assert.Throws<ArgumentNullException>(() => battles!.StartBattle(0, new(), () => { }, null!));
        Assert.Throws<ArgumentNullException>(() => battles!.StartBattle(0, null!, () => { }, ends.Add));
        Assert.Throws<ArgumentOutOfRangeException>(() => battles!.EndBattle((LinkBattleOutcome)99));
        Assert.False(battles!.EndBattle(LinkBattleOutcome.Lost));

        battles.StartBattle(1, new(), () => { }, ends.Add);
        Assert.Throws<InvalidOperationException>(() => battles.StartBattle(0, new(), () => { }, ends.Add));
        Assert.False(battles.EndBattle(LinkBattleOutcome.Won));
        Assert.Empty(ends);

        // Cancelled while it waits for the field: never linked, and a new battle can start, from seat 0 this time
        Assert.True(battles.CancelBattle());
        Assert.Equal([LinkBattleEnd.NotLinked], ends);
        Assert.False(battles.CancelBattle());
        battles.StartBattle(0, new(), () => { }, ends.Add);
        Assert.True(battles.CancelBattle());
        Assert.Equal([LinkBattleEnd.NotLinked, LinkBattleEnd.NotLinked], ends);
    }

    [Fact]
    public void AnOpeningTheGameCantShowIsRefusedBeforeTheBattleStartsAndANameIsWrittenAsBestItCan()
    {
        FakeAccessors.Reset();
        GameLinkBattles? battles = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => battles = new GameLinkBattles(ModSession.Attach(mod)));

        var ends = new List<LinkBattleEnd>();
        LinkBattleOpening Teams(string own, int color = 0) => new() { Teams = (new(own, color), new("TEAM AQUA", 1)) };
        Assert.Throws<ArgumentException>(() => battles!.StartBattle(0, new() { OpponentLook = new byte[17] }, () => { }, ends.Add));
        Assert.Throws<ArgumentException>(() => battles!.StartBattle(0, Teams("TEAM MAGMA", 6), () => { }, ends.Add));
        Assert.Throws<ArgumentException>(() => battles!.StartBattle(0, Teams("TEAM MAGMA", -1), () => { }, ends.Add));
        Assert.Throws<ArgumentNullException>(() => battles!.StartBattle(0, new() { Teams = (null!, new("TEAM AQUA", 1)) }, () => { }, ends.Add));
        Assert.False(battles!.CancelBattle()); // none of them started

        // Too long, script syntax and characters the game hasn't got are written as far as the game can
        foreach (string name in (string[])[new string('A', 40), "TEAM {PLAYER}", @"TEAM \n", "TEAM \u6771", "TEAM \U0001F525"])
        {
            battles.StartBattle(0, Teams(name), () => { }, ends.Add);
            Assert.True(battles.CancelBattle());
        }

        battles.StartBattle(1, new() { OpponentLook = new byte[18], Teams = (new("TEAM ROCKET", 5), new("TEAM AQUA", 1)) },
            () => { }, ends.Add);
        Assert.True(battles.CancelBattle());
        Assert.Equal(6, ends.Count);
    }

    [Fact]
    public void TradeAndBattleShareOneLinkSessionPerGame()
    {
        FakeAccessors.Reset();
        GameLinkTrades? trades = null;
        GameLinkBattles? battles = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = ModSession.Attach(mod);
            trades = new GameLinkTrades(game);
            battles = new GameLinkBattles(game);
        });

        var tradeEnds = new List<LinkTradeEnd>();
        var battleEnds = new List<LinkBattleEnd>();

        trades!.StartTrade(0, () => { }, tradeEnds.Add);
        Assert.Throws<InvalidOperationException>(() => battles!.StartBattle(0, new(), () => { }, battleEnds.Add));
        Assert.False(battles!.CancelBattle());
        Assert.True(trades.CancelTrade());
        Assert.Equal([LinkTradeEnd.NotLinked], tradeEnds);

        battles.StartBattle(1, new(), () => { }, battleEnds.Add);
        Assert.Throws<InvalidOperationException>(() => trades.StartTrade(1, () => { }, tradeEnds.Add));
        Assert.False(trades.CancelTrade());
        Assert.True(battles.CancelBattle());
        Assert.Equal([LinkBattleEnd.NotLinked], battleEnds);
    }
}
