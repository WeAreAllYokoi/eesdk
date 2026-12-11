using LibRecomp.Mods;
using ADMG101.ModApi.Link;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// game.Link: the host's session reaches every mod through the SDK's built-in mod, a mod's end request reaches the host with the
/// mod's name, and the workflow events check their capability before anything is hooked. The workflows themselves (a trade, a
/// battle, a link error) need a running game.
/// </summary>
public sealed class LinkTests
{
    [Fact]
    public void TheHostsSessionReachesEveryModAndAnEndRequestNamesTheMod()
    {
        var seen = new List<LinkSessionInfo>();
        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            game = ModSession.Attach(mod);
            game.Link.SessionChanged += seen.Add;   // while loading, before the host has a session
        });
        Assert.Empty(session.Errors);

        var host = new FakeSession(new LinkSessionInfo(LinkSessionState.Linked, "wireless", Seat: 1, Players: 2));
        ExpansionSdk.ProvideLinkSession(ModApiMod.For(SdkMod()), host);
        Assert.Equal(LinkSessionState.Linked, game!.Link.Session.State);
        Assert.Equal(("wireless", 1, 2), (game.Link.Session.Medium, game.Link.Session.Seat, game.Link.Session.Players));
        Assert.Contains(host, ModManager.GetServices<ILinkSessionSource>());

        Assert.True(game.Link.RequestEnd("the trade is done"));
        Assert.Equal($"{game.Mod.Manifest.Id}: the trade is done", host.EndReason);
        Assert.Throws<ArgumentException>(() => game.Link.RequestEnd(" "));

        host.Set(new LinkSessionInfo(LinkSessionState.PeerLost, "wireless", 1, 2, Detail: "parent unplugged"));
        Assert.Equal([LinkSessionState.Linked, LinkSessionState.PeerLost], seen.Select(s => s.State));
        Assert.Equal("parent unplugged", game.Link.Session.Detail);
        // A lost session has nothing left to end
        Assert.False(game.Link.RequestEnd("again"));
    }

    [Fact]
    public void AnUnsubscribedHandlerHearsNothingMore()
    {
        var seen = new List<LinkSessionState>();
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });
        var game = ModSession.Attach(session[0]);
        var host = new FakeSession(new LinkSessionInfo(LinkSessionState.Connecting));
        ExpansionSdk.ProvideLinkSession(ModApiMod.For(SdkMod()), host);
        Action<LinkSessionInfo> handler = s => seen.Add(s.State);
        game.Link.SessionChanged += handler;
        host.Set(new LinkSessionInfo(LinkSessionState.Linked));
        game.Link.SessionChanged -= handler;
        host.Set(new LinkSessionInfo(LinkSessionState.Ended));
        Assert.Equal([LinkSessionState.Linked], seen);
    }

    [Fact]
    public void OnlyTheSdksBuiltInModProvidesTheSession()
    {
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });
        var error = Assert.Throws<ArgumentException>(() => ExpansionSdk.ProvideLinkSession(ModApiMod.For(session[0]), new FakeSession(LinkSessionInfo.None)));
        Assert.Contains(ExpansionSdk.ModId, error.Message);
    }

    [Fact]
    public void TheWorkflowEventsNeedTheLinkCapabilityAndHookTheGameOnlyWhenSubscribed()
    {
        var link = Capabilities.All.Single(capability => capability.Id == Capabilities.Link);
        foreach (string function in (string[])["TradeMons", "CB2_UpdateLinkTrade", "CB2_ReturnFromCableClubBattle", "CB2_LinkError"])
            Assert.Contains(function, link.Requirements.Functions.Select(f => f.Split('(', 2)[0]));

        ExpansionGame? reader = null, listener = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod =>
            {
                reader = ModSession.Attach(mod);
                _ = reader.Link.Session;   // reading the session hooks nothing
            },
            mod =>
            {
                listener = ModSession.Attach(mod);
                listener.Link.TradeCompleted += _ => { };
                listener.Link.BattleEnded += _ => { };
                listener.Link.LinkError += _ => { };
            });

        Assert.Empty(session.Errors);
        Assert.Empty(reader!.Link.Installed);
        Assert.Equal(["BattleEnded", "LinkError", "TradeCompleted"], listener!.Link.Installed.Order(StringComparer.Ordinal));
    }

    [Theory]
    // include/constants/cable_club.h: USING_SINGLE_BATTLE 1, USING_DOUBLE_BATTLE 2, USING_TRADE_CENTER 3,
    // USING_RECORD_CORNER 4, USING_MULTI_BATTLE 5, USING_BATTLE_TOWER 9
    [InlineData(1, LinkBattleMode.Single)]
    [InlineData(2, LinkBattleMode.Double)]
    [InlineData(5, LinkBattleMode.Multi)]
    [InlineData(3, LinkBattleMode.Other)]
    [InlineData(4, LinkBattleMode.Other)]
    [InlineData(9, LinkBattleMode.Other)]
    [InlineData(0, LinkBattleMode.Other)]
    public void TheBattleModeIsTheCableClubServiceTheGameRecorded(int service, LinkBattleMode mode) =>
        Assert.Equal(mode, ExpansionLink.BattleModeOf(service));

    private static Mod SdkMod() => ModManager.Loaded.Single(mod => mod.Manifest.Id == ExpansionSdk.ModId);

    private sealed class FakeSession(LinkSessionInfo current) : ILinkSessionSource
    {
        public LinkSessionInfo Current { get; private set; } = current;

        public string? EndReason { get; private set; }

        public event Action<LinkSessionInfo>? Changed;

        public void Set(LinkSessionInfo next)
        {
            Current = next;
            Changed?.Invoke(next);
        }

        public bool RequestEnd(string reason)
        {
            EndReason = reason;
            return Current.IsActive;
        }
    }
}
