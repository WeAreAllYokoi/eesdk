# Learnsets.cs

Source: `src/EmeraldExpansion.Sdk/Content/Learnsets.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

TM and tutor learnsets worked out in C#, and a check for imported learnset data.

## `CompatibilityImport`

```csharp
public static class CompatibilityImport
```

Checks imported compatibility data before any content is declared. The data is species and the moves they can learn,
by name. A typo is then reported with the row it's on, rather than failing later when content is composed.

### `CompatibilityImport.Validate(IEnumerable<KeyValuePair<string, IEnumerable<string>>>, GameIds)`

```csharp
public static IReadOnlyList<string> Validate(IEnumerable<KeyValuePair<string, IEnumerable<string>>> rows, GameIds ids)
```

Finds every name in the data that the build doesn't have.

| Parameter | Type | Meaning |
|---|---|---|
| `rows` | `IEnumerable<KeyValuePair<string, IEnumerable<string>>>` | Each species' `SPECIES_` name, with the `MOVE_` names it's compatible with. |
| `ids` | `GameIds` | The build's names, usually `game.Ids`. |

**Returns:** one message for each species name the build doesn't have, and one for each distinct move name it doesn't
have in a row. An empty list means every name resolves.

**Warnings.** Throws `ArgumentNullException` if `rows` or `ids` is null.

## `Learnsets`

```csharp
public static class Learnsets
```

Works out TM and tutor learnsets in C#, in place of upstream's build-time learnset helper.

From which moves each species can learn and which moves the mod actually teaches, it gives the list for each
species' `teachableLearnset`. Write that list into the species row with
`row.SetScalarList("teachableLearnset", moves.Select(name => (long)game.Ids.Moves[name]))`, which adds the end marker.

### `Learnsets.Generate(IReadOnlyDictionary<string, IEnumerable<string>>, IEnumerable<string>)`

```csharp
public static IReadOnlyDictionary<string, IReadOnlyList<string>> Generate(IReadOnlyDictionary<string, IEnumerable<string>> compatibility, IEnumerable<string> selectedTeachables)
```

Gives each species the moves it can learn from among the ones the mod teaches.

| Parameter | Type | Meaning |
|---|---|---|
| `compatibility` | `IReadOnlyDictionary<string, IEnumerable<string>>` | Each species and the moves it's compatible with. |
| `selectedTeachables` | `IEnumerable<string>` | The mod's TM and tutor moves, in the order they should appear. |

**Returns:** for each species in `compatibility`, the moves of `selectedTeachables` it's compatible with, in
`selectedTeachables`' order. A move listed twice in `selectedTeachables` appears once. A species compatible with none
gets an empty list. Names are compared exactly as given, so use the same `MOVE_` spelling in both.

**Warnings.** Throws `ArgumentNullException` if either argument is null.

**Example:**

```csharp
var teachable = Learnsets.Generate(compatibility, ["MOVE_FLAMETHROWER", "MOVE_SURF", "MOVE_FLY"]);
foreach (var (species, moves) in teachable)
{
    game.Content.Patch(ExpansionContent.Species, ContentRef.Base(species), row => row
        .SetScalarList("teachableLearnset", moves.Select(name => (long)game.Ids.Moves[name])));
}
```
