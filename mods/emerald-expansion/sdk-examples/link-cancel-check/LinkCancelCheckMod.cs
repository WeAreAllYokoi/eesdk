using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.SdkExamples.LinkCancelCheck;

/// <summary>
/// Verification of <see cref="ExpansionLink.RequestEnd"/>: when the player of seat 0 (the leader) enters the Trade Center during a
/// link session, it asks the host once to end the session and logs the answer. The host unplugs the link port at the end of
/// that frame; this game and the partner's then show the game's own link error (the link journal logs it). On the other seats
/// it only logs that it left the session alone, so the partner's game has to notice the loss by itself.
/// </summary>
public sealed class LinkCancelCheckMod : IMod
{
    private bool _requested;

    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        game.Events.MapEntered += e =>
        {
            if (_requested || e.MapName != "MAP_TRADE_CENTER")
            {
                return;
            }

            _requested = true;
            if (game.Link.Session.Seat != 0)
            {
                mod.Log.Info($"LinkEndLeftToTheLeader seat={game.Link.Session.Seat} session={game.Link.Session.State}");
                return;
            }

            bool accepted = game.Link.RequestEnd("link-cancel-check entered the Trade Center");
            mod.Log.Info($"LinkEndRequested accepted={accepted} session={game.Link.Session.State}");
        };
    }
}
