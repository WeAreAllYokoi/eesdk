using System.Globalization;
using EmeraldExpansion.Sdk;
using ADMG101.ModApi;

namespace MyMod;

/// <summary>
/// A starting point: it attaches to the running Emerald Expansion build and logs every map you enter, with your lead
/// Pokémon. Everything it uses is in mod.json's "requires", so the game refuses the mod with the exact missing item on a
/// build that lacks one, instead of failing inside it.
/// </summary>
public sealed class MapLoggerMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        game.Events.MapEntered += e =>
        {
            var lead = game.Party.FirstOrDefault(mon => mon.HasSpecies && !mon.IsEgg);
            string who = lead is null ? "nobody" : string.Create(CultureInfo.InvariantCulture, $"{game.Species[lead.Species].Name} Lv{lead.Level}");
            mod.Log.Info($"Entered {e.MapName ?? e.Map.ToString()} with {who}.");
        };
    }
}
