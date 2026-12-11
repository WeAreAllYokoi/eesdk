namespace EmeraldExpansion.Sdk.Content;

/// <summary>
/// TM and tutor learnsets computed in C# instead of by upstream's build-time learnset helper: from which moves each species is
/// compatible with and which moves the mod teaches, the list each species' <c>teachableLearnset</c> gets. Write it with
/// <c>row.SetScalarList("teachableLearnset", moves.Select(name =&gt; (long)game.Ids.Moves[name]))</c>, which appends the end marker.
/// </summary>
public static class Learnsets
{
    /// <summary>
    /// The teachable moves of each species: the moves of <paramref name="selectedTeachables"/> (the mod's TMs and tutors, in that
    /// order, each once) the species is compatible with in <paramref name="compatibility"/>. A species compatible with none gets an
    /// empty list. Names are compared as given (<c>MOVE_</c> names).
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Generate(
        IReadOnlyDictionary<string, IEnumerable<string>> compatibility, IEnumerable<string> selectedTeachables)
    {
        ArgumentNullException.ThrowIfNull(compatibility);
        ArgumentNullException.ThrowIfNull(selectedTeachables);
        var selected = selectedTeachables.Distinct(StringComparer.Ordinal).ToList();
        return compatibility.ToDictionary(
            species => species.Key,
            species =>
            {
                var compatible = species.Value.ToHashSet(StringComparer.Ordinal);
                return (IReadOnlyList<string>)[.. selected.Where(compatible.Contains)];
            },
            StringComparer.Ordinal);
    }
}

/// <summary>
/// Checks imported compatibility data (species and the moves they learn, by name) against the build's names before any content is
/// declared, so a typo is reported with the row it is on instead of failing composition.
/// </summary>
public static class CompatibilityImport
{
    /// <summary>
    /// The problems with <paramref name="rows"/>: each species name that is not a <c>SPECIES_</c> name of the build and each move
    /// name that is not a <c>MOVE_</c> name, one message per problem. An empty list means every name resolves.
    /// </summary>
    public static IReadOnlyList<string> Validate(IEnumerable<KeyValuePair<string, IEnumerable<string>>> rows, GameIds ids)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(ids);
        var problems = new List<string>();
        foreach (var (species, moves) in rows)
        {
            if (!ids.Species.Contains(species))
            {
                problems.Add($"{species}: the build has no species of that name.");
            }

            foreach (string move in moves.Where(m => !ids.Moves.Contains(m)).Distinct(StringComparer.Ordinal))
            {
                problems.Add($"{species}: the build has no move {move}.");
            }
        }

        return problems;
    }
}
