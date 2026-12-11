using System.Globalization;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.SdkExamples.BattleJournal;

/// <summary>
/// Keeps a journal of your battles in the mod log: when a battle starts, the opponent's Pokémon with their levels and types,
/// and how effective your lead's first move is against the first of them, from the build's own move, species and type
/// tables; when a non-link field battle ends, its outcome. It changes nothing in the game.
/// <para>
/// Every line starts with what happened, followed by <c>key=value</c> pairs; values with spaces are in double quotes. The SDK
/// verification reads them from the mod log, so keep that shape if you change a line.
/// </para>
/// </summary>
public sealed class BattleJournalMod : IMod
{
    private ExpansionGame? _game;
    private ExpansionGame Game => _game ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private uint _specialVarResult;
    private int _battles;

    public void Load(Mod mod)
    {
        _game = ExpansionSdk.Attach(mod);
        _log = mod.Log;
        Game.Symbols.TryGetAddress("gSpecialVar_Result", out _specialVarResult);
        Game.Events.BattleStarted += OnBattleStarted;
        Game.Events.BattleEnded += OnBattleEnded;
        Log.Info($"Attached build={Game.Identity.GameId}");
    }

    private void OnBattleStarted(GameEventContext e)
    {
        _battles++;
        var enemies = Game.EnemyParty.Where(mon => mon.HasSpecies).ToList();
        Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"BattleStarted battle={_battles} enemyCount={enemies.Count} enemySpecies={string.Join(',', enemies.Select(mon => mon.Species))} enemies=\"{string.Join(", ", enemies.Select(Describe))}\""));

        // The lead is the first Pokémon that can fight: not an egg, not fainted
        var lead = Game.Party.FirstOrDefault(mon => mon.HasSpecies && !mon.IsEgg && mon.Hp > 0);
        if (lead is null || enemies.Count == 0)
        {
            return;
        }

        int moveId = lead.Moves[0];
        if (moveId == 0)
        {
            Log.Info($"LeadMove battle={_battles} lead=\"{Describe(lead)}\" move=none");
            return;
        }

        var move = Game.Moves[moveId];
        var target = Game.Species[enemies[0].Species];
        double effectiveness = Game.TypeEffectiveness(move.Type, target.Type1);
        if (target.Type2 != target.Type1)
        {
            effectiveness *= Game.TypeEffectiveness(move.Type, target.Type2);
        }

        Log.Info(string.Create(CultureInfo.InvariantCulture,
            $"LeadMove battle={_battles} lead=\"{Describe(lead)}\" move=\"{move.Name ?? move.ConstantName}\" moveType=\"{Game.Types[move.Type].Name}\" target=\"{Describe(enemies[0])}\" effectiveness={effectiveness}"));
    }

    private void OnBattleEnded(GameEventContext e)
    {
        // gSpecialVar_Result holds the battle's outcome (B_OUTCOME_) when the battle returns to the field
        string outcome = _specialVarResult == 0 ? "unknown" : e.Guest.Read16(_specialVarResult).ToString(CultureInfo.InvariantCulture);
        Log.Info($"BattleEnded battle={_battles} outcome={outcome}");
    }

    private string Describe(PartyMon mon)
    {
        if (mon.IsEgg)
        {
            return "Egg";
        }

        var species = Game.Species[mon.Species];
        return string.Create(CultureInfo.InvariantCulture, $"{species.Name} Lv{mon.Level} ({TypeNames(species)})");
    }

    private string TypeNames(SpeciesInfo species) => species.Type2 == species.Type1
        ? Game.Types[species.Type1].Name
        : $"{Game.Types[species.Type1].Name}/{Game.Types[species.Type2].Name}";
}
