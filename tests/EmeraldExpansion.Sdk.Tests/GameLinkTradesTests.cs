using ADMG101.ModApi.Link;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Link trades started from the overworld: what a host may ask of them. The trade itself, from the linkup to the return to
/// the field, runs on the game server's bench against the real game.
/// </summary>
public sealed class GameLinkTradesTests
{
    [Fact]
    public void OneTradeAtATimeFromSeatZeroOrOneAndATradeThatHasntLinkedCanBeCancelled()
    {
        FakeAccessors.Reset();
        GameLinkTrades? trades = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => trades = new GameLinkTrades(ModSession.Attach(mod)));

        var ends = new List<LinkTradeEnd>();
        Assert.Throws<ArgumentOutOfRangeException>(() => trades!.StartTrade(2, () => { }, ends.Add));
        Assert.Throws<ArgumentOutOfRangeException>(() => trades!.StartTrade(-1, () => { }, ends.Add));
        Assert.Throws<ArgumentNullException>(() => trades!.StartTrade(0, () => { }, null!));

        trades!.StartTrade(1, () => { }, ends.Add);
        Assert.Throws<InvalidOperationException>(() => trades.StartTrade(0, () => { }, ends.Add));
        Assert.Empty(ends);

        // Cancelled while it waits for the field: never linked, and a new trade can start, from seat 0 this time
        Assert.True(trades.CancelTrade());
        Assert.Equal([LinkTradeEnd.NotLinked], ends);
        Assert.False(trades.CancelTrade());
        trades.StartTrade(0, () => { }, ends.Add);
        Assert.True(trades.CancelTrade());
        Assert.Equal([LinkTradeEnd.NotLinked, LinkTradeEnd.NotLinked], ends);
    }
}
