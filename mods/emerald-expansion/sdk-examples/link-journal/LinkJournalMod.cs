using System.Globalization;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.SdkExamples.LinkJournal;

/// <summary>
/// Keeps a journal of your link play in the mod log: every change of the host's link session, each link trade the game
/// completes, each Cable Club or Direct Corner battle's outcome, and the game's link errors. It changes nothing in the game.
/// <para>
/// Every line starts with what happened, followed by <c>key=value</c> pairs; values with spaces are in double quotes. The link
/// verification reads them from the host log, so keep that shape if you change a line.
/// </para>
/// </summary>
public sealed class LinkJournalMod : IMod
{
    private ExpansionGame? _game;
    private ExpansionGame Game => _game ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");

    public void Load(Mod mod)
    {
        _game = ExpansionSdk.Attach(mod);
        _log = mod.Log;
        Game.Link.SessionChanged += session => Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"LinkSession state={session.State} medium={session.Medium ?? "none"} seat={session.Seat?.ToString(CultureInfo.InvariantCulture) ?? "none"} players={session.Players?.ToString(CultureInfo.InvariantCulture) ?? "none"} detail=\"{session.Detail}\""));
        Game.Link.TradeCompleted += e => Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"LinkTradeCompleted slot={e.PlayerSlot} partnerSlot={e.PartnerSlot} sent=\"{Describe(e.Sent)}\" received=\"{Describe(e.Received)}\" swapped={e.Swapped} matchesSelection={e.MatchesSelection} partnerParty=\"{PartnerParty()}\""));
        Game.Link.BattleEnded += e => Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"LinkBattleEnded outcome={e.Outcome} mode={e.Mode} wireless={e.IsWireless}"));
        Game.Link.LinkError += _ => Log.Info($"LinkError session={Game.Link.Session.State}");
        Log.Info($"Attached build={Game.Identity.GameId} session={Game.Link.Session.State}");
    }

    // The partner's party as the trade received it (gParties[B_TRAINER_OPPONENT_A]): species, and whether each record is whole
    private string PartnerParty() => string.Join(", ", Enumerable.Range(0, Game.EnemyParty.Capacity).Select(Game.EnemyParty.Read)
        .TakeWhile(mon => mon.HasSpecies || mon.IsBadEgg)
        .Select(mon => string.Create(CultureInfo.InvariantCulture, $"{mon.Species}{(mon.ChecksumValid && !mon.IsBadEgg ? "" : " damaged")}")));

    private static string Describe(PartyMon mon) =>
        string.Create(CultureInfo.InvariantCulture, $"species {mon.Species} personality 0x{mon.Personality:X8} otId 0x{mon.OtId:X8}");
}
