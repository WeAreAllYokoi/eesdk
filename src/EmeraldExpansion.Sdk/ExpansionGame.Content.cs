using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    /// <summary>
    /// The content your mod adds, replaces or patches (species, moves, items, abilities, types, natures, trainer classes and
    /// pictures, trainers, National Pokédex numbers; <see cref="ExpansionContent"/> names the kinds). Declare it while your mod
    /// loads; the platform composes every mod's content just before the game starts, in an order that depends only on mods'
    /// dependencies and ids, and gives added content the IDs your save recorded for it. Where two mods write the same member,
    /// the mod higher in the player's list wins, and the clash is reported.
    /// </summary>
    /// <example>
    /// <code>
    /// var content = game.Content;
    /// var dex = content.Add(ExpansionContent.NationalDex, "glimmerfox");
    /// content.Add(ExpansionContent.Species, "glimmerfox", row => row
    ///     .SetText("speciesName", "GLIMMERFOX")
    ///     .Set("baseHP", 70)
    ///     .Set("types", "TYPE_FAIRY", index: 0)
    ///     .Set("natDexNum", ContentRef.Added(dex)));
    /// </code>
    /// </example>
    /// <exception cref="NotSupportedException">The build has no content registries, or the game has started.</exception>
    public IModContent Content
    {
        get
        {
            var registry = SdkHost.Registry
                ?? throw new NotSupportedException($"{Surface.Description} has no content registries; content can be added only to a registry-capable build.");
            if (registry.Report is not null)
            {
                throw new NotSupportedException("The game's content is composed; declare content while your mod loads.");
            }

            // A dependency is "mod-id" or "mod-id:version range"; the registry composes content after the mods it depends on
            return registry.For(Mod.Manifest.Id, Mod.Manifest.Dependencies.Select(d => d.Split(':')[0]));
        }
    }

    /// <summary>
    /// What the platform composed as the game started: the ID each mod's added content was given, the count of each kind,
    /// and the clashes and quarantined content it reported. Null before then, or on a build without content registries.
    /// </summary>
    public CompositionReport? ContentReport => SdkHost.Registry?.Report;

    /// <summary>
    /// The ID content has in the running game (<c>TRAINER_ROXANNE_1</c>'s number, or the ID an added trainer or move was given),
    /// once the platform composed the content as the game started.
    /// </summary>
    /// <exception cref="NotSupportedException">The build has no content registries, or the content is not composed yet.</exception>
    /// <exception cref="KeyNotFoundException">No such content.</exception>
    public uint ContentId(string kind, ContentRef reference)
    {
        var registry = SdkHost.Registry
            ?? throw new NotSupportedException($"{Surface.Description} has no content registries.");
        return registry.Report is null ? throw new NotSupportedException("The game's content is not composed yet; ask once the game has started.")
            : registry.Resolve(kind, reference);
    }
}
