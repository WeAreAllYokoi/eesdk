using System.Globalization;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.SdkExamples.Tour;

/// <summary>
/// A tour of the Emerald Expansion SDK: it attaches to the running build, logs the addresses the SDK resolved for a few
/// symbols, and then logs the game's moments as they happen (the save being read, continuing, a new game, entering a map,
/// Pokémon being created, saving), each with the player's party read from the live game and named from the build's own
/// species table. It changes nothing in the game.
/// <para>
/// Every line starts with what happened, followed by <c>key=value</c> pairs; values with spaces are in double quotes. The SDK
/// verification reads them from the mod log, so keep that shape if you change a line.
/// </para>
/// </summary>
public sealed class SdkTourMod : IMod
{
    // Data and code symbols whose addresses the tour logs, so a run can be checked against the build's ELF symbols.
    private static readonly string[] LoggedSymbols =
    [
        "gMain", "gSaveBlock1Ptr", "gSaveBlock2Ptr", "gObjectEvents", "gPlayerAvatar", "gMapHeader", "gSprites", "gParties",
        "gPartiesCount", "gSpeciesInfo", "gMovesInfo", "gTypesInfo", "CB2_Overworld",
    ];

    private ExpansionGame? _game;
    private ExpansionGame Game => _game ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");

    public void Load(Mod mod)
    {
        _game = ExpansionSdk.Attach(mod);
        _log = mod.Log;

        var addresses = LoggedSymbols.Select(name => Game.Symbols.TryGetAddress(name, out uint address)
            ? string.Create(CultureInfo.InvariantCulture, $"{name}=0x{address:X8}")
            : $"{name}=missing");
        Log.Info($"Attached build={Game.Identity.GameId} rom={Game.Identity.RomSha1} {string.Join(' ', addresses)}");

        Game.Events.SaveLoaded += _ => Log.Info($"SaveLoaded saveBlocks={(Game.SaveBlocks.AreSetUp ? "set-up" : "missing")} party=\"{PartySummary()}\"");
        Game.Events.ContinueGame += _ => Log.Info($"ContinueGame {Where()} party=\"{PartySummary()}\"");
        Game.Events.NewGame += _ => Log.Info($"NewGame {Where()} party=\"{PartySummary()}\"");
        Game.Events.MapEntered += e => Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"MapEntered group={e.Map.Group} num={e.Map.Num} map={e.MapName ?? "unnamed"} party=\"{PartySummary()}\""));
        Game.Events.MonCreated += e => Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"MonCreated species={e.Species} name=\"{SpeciesName(e.Species)}\" level={e.Level} address=0x{e.BoxMonAddress:X8}"));
        Game.Events.Saving += _ => Log.Info($"Saving {Where()} party=\"{PartySummary()}\"");
        // The mod runtime's own save events: which file the game's save is, as it starts and after each write
        mod.SaveLoaded += e => Log.Info($"SaveFileLoaded existed={e.Existed} path=\"{e.Path}\"");
        mod.SaveWritten += e => Log.Info($"SaveWritten existed={e.Existed} path=\"{e.Path}\"");
    }

    // The map from SaveBlock1, when the game has its save blocks
    private string Where()
    {
        if (Game.SaveBlocks.SaveBlock1 == 0)
        {
            return "map=none";
        }

        var location = Game.Location;
        return string.Create(CultureInfo.InvariantCulture, $"group={location.Map.Group} num={location.Map.Num} map={location.MapName ?? "unnamed"}");
    }

    private string PartySummary()
    {
        var mons = Game.Party
            .Where(mon => mon.HasSpecies)
            .Select(mon => mon.IsEgg ? "Egg" : string.Create(CultureInfo.InvariantCulture, $"{SpeciesName(mon.Species)} Lv{mon.Level}"))
            .ToList();
        return mons.Count == 0 ? "empty" : string.Join(", ", mons);
    }

    private string SpeciesName(int species) => species >= 0 && species < Game.Species.Count
        ? Game.Species[species].Name
        : species.ToString(CultureInfo.InvariantCulture);
}
