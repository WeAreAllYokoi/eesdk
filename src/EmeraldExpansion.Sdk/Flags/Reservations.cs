
namespace EmeraldExpansion.Sdk;

/// <summary>
/// Which mod reserved which free flag or var. A reservation counts only while its mod is in <see cref="Mod.LoadedMods"/>:
/// the mod runtime takes a mod out of that list when it rolls the mod back (its load failed), so what a rolled-back mod
/// reserved is free again without anything having to forget it. One game runs per process, so the record is process-wide.
/// </summary>
internal static class Reservations
{
    private static readonly Lock Sync = new();
    private static readonly Dictionary<(string Noun, uint Id), Mod> Owners = [];

    public static void Reserve(Mod mod, string noun, uint id, string description)
    {
        lock (Sync)
        {
            if (!IsLoaded(mod))
            {
                throw new InvalidOperationException($"{mod.Manifest.Id} is not loaded, so it cannot reserve {noun} {description}. Reserve ids in your mod's Load.");
            }

            if (Owners.TryGetValue((noun, id), out var owner) && owner != mod && IsLoaded(owner))
            {
                throw new InvalidOperationException($"{mod.Manifest.Id} cannot reserve {noun} {description}: {owner.Manifest.Id} reserved it. Two mods cannot keep their data in one {noun}; disable one of them.");
            }

            Owners[(noun, id)] = mod;
        }
    }

    public static Mod? OwnerOf(string noun, uint id)
    {
        lock (Sync)
        {
            return Owners.TryGetValue((noun, id), out var owner) && IsLoaded(owner) ? owner : null;
        }
    }

    private static bool IsLoaded(Mod mod) => SdkHost.Mod.LoadedMods.Contains(mod);
}
