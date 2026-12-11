using System.Globalization;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.SdkExamples.RegistryCheck;

/// <summary>
/// Adds one piece of content of most kinds through the content registry, each referring to the others by key, and logs
/// the ID each was given once the game's content is composed: <c>Composed key=id ...</c>.
/// </summary>
public sealed class RegistryCheckMod : IMod
{
    private ExpansionGame? _game;
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private readonly List<(string Kind, ContentKey Key)> _added = [];

    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        _log = mod.Log;
        _game = game;
        var content = game.Content;

        var aether = Add(content, ExpansionContent.Types, "aether", row => row.CopyFrom("TYPE_NORMAL").SetText("name", "AETHER"));
        content.SetPair(ExpansionContent.Types, ContentRef.Added(aether), "TYPE_NORMAL", 2 * ExpansionContent.NormalEffectiveness);
        var spark = Add(content, ExpansionContent.Moves, "spark-burst", row => row
            .CopyFrom("MOVE_TACKLE").Set("power", 60).Set("type", ContentRef.Added(aether)).SetText("name", "SPARK BURST"));
        Add(content, ExpansionContent.Items, "glimmer-shard", row => row.CopyFrom("ITEM_POTION").SetText("name", "GLIMMER SHARD"));
        var dex = Add(content, ExpansionContent.NationalDex, "glimmerfox", null);
        Add(content, ExpansionContent.Species, "glimmerfox", row => row
            .CopyFrom("SPECIES_EEVEE")
            // Eevee's form and evolution tables name Eevee and its forms (a battle's end would turn GLIMMERFOX into
            // Eevee); a new species has none of its own
            .SetPointer("formSpeciesIdTable", 0)
            .SetPointer("formChangeTable", 0)
            .SetPointer("evolutions", 0)
            .SetText("speciesName", "GLIMMERFOX")
            .Set("types", ContentRef.Added(aether), index: 1)
            .Set("natDexNum", ContentRef.Added(dex))
            .SetList("levelUpLearnset",
            [
                move => move.Set("move", ContentRef.Added(spark)).Set("level", 1),
                move => move.Set("move", "MOVE_TACKLE").Set("level", 1),
            ]));
        Add(content, ExpansionContent.Trainers, "fox", row => row.CopyFrom(ContentRef.Of(1)).SetText("trainerName", "FOX"));
        mod.FrameFinished += LogIds;
    }

    private ContentKey Add(IModContent content, string kind, string name, Action<IRowWriter>? write)
    {
        var key = content.Add(kind, name, write);
        _added.Add((kind, key));
        return key;
    }

    // Once, on the first frame: the registry composed every mod's content before the game started
    private void LogIds()
    {
        if (_game?.ContentReport is not { } report || _added.Count == 0)
        {
            return;
        }

        var ids = _added.Select(a => string.Create(CultureInfo.InvariantCulture, $"{a.Kind}.{a.Key.Name}={report.Added[a.Kind][a.Key]}"));
        Log.Info($"Composed {string.Join(" ", ids)} conflicts={report.Conflicts.Count} quarantined={report.Quarantined.Values.Sum(q => q.Count)}");
        _added.Clear();
    }
}
