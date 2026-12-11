namespace EmeraldExpansion.Sdk.Maps;

/// <summary>
/// The parts of the game's maps two mods change, for the host's report of mods' clashes: one entry per map part and pair of
/// mods, whichever of the two kept it.
/// </summary>
internal sealed class MapConflictSource : IConflictSource
{
    /// <inheritdoc/>
    public IReadOnlyList<ModConflict> Conflicts() =>
        GameMaps.LastComposition is not { } maps ? []
            : [.. maps.Conflicts.GroupBy(conflict => (conflict.Map, conflict.Part, Pair(conflict.Kept, conflict.Refused)))
                .Select(part => new ModConflict("map", $"{part.Key.Map} {part.Key.Part}", [part.Key.Item3.Lower, part.Key.Item3.Upper]))];

    // A pair of mods in one order, so the same two mods group together whichever kept the part
    private static (string Lower, string Upper) Pair(string first, string second) =>
        string.CompareOrdinal(first, second) <= 0 ? (first, second) : (second, first);
}
