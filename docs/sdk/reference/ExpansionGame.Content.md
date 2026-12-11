# ExpansionGame.Content.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Content.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod declares the content it adds or changes, and how it finds that content's IDs once the game has started.
[Mod lifecycle](https://github.com/WeAreAllYokoi/eesdk/wiki/Mod-lifecycle) explains when content is composed.

### `ExpansionGame.Content`

```csharp
public IModContent Content { get; }
```

The content your mod adds, replaces or patches: species, moves, items, abilities, types, natures, trainer classes and
pictures, trainers, National Pokédex numbers and the other kinds that
[`ExpansionContent`](Content/ExpansionContent.md#expansioncontent) names. Declare it while your mod loads. See
[`ModContent`](platform/IModContent.md), and [`ContentRef`](platform/ContentRef.md) for how to name content.

The platform composes every mod's content just before the game starts. The order depends only on what the mods
declare and on their IDs: a mod's content is composed after the mods it depends on; otherwise mods go in ID order. That
order only gives added content stable IDs: added content gets the IDs your save recorded for it, so a save keeps
working as mods load in a different order.

If two mods write the same member, the mod higher in the player's [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) keeps its
value, and the conflict is logged.

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no content registries, or once the game's content has
been composed.

**Example:**

```csharp
var content = game.Content;
var dex = content.Add(ExpansionContent.NationalDex, "glimmerfox");
content.Add(ExpansionContent.Species, "glimmerfox", row => row
    .SetText("speciesName", "GLIMMERFOX")
    .Set("baseHP", 70)
    .Set("types", "TYPE_FAIRY", index: 0)
    .Set("natDexNum", ContentRef.Added(dex)));
```

### `ExpansionGame.ContentReport`

```csharp
public CompositionReport? ContentReport { get; }
```

What the platform composed as the game started: the ID each mod's added content was given, the count of each kind, and
the clashes and content it quarantined. See [`CompositionReport`](platform/CompositionReport.md).

Read-only. `null` before the game starts, and on a build without content registries.

**Example:**

```csharp
mod.FrameFinished += () =>
{
    if (game.ContentReport is { } report)
        mod.Log.Info($"{report.Conflicts.Count} clashes");
};
```

### `ExpansionGame.ContentId(string, ContentRef)`

```csharp
public uint ContentId(string kind, ContentRef reference)
```

The ID that content has in the running game, once the platform has composed the content as the game started. That's a
base entry's own number, such as `TRAINER_ROXANNE_1`'s, or the ID an added trainer or move was given.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The kind of content, one of the [`ExpansionContent`](Content/ExpansionContent.md#expansioncontent) names. |
| `reference` | `ContentRef` | A base entry's name, an added entry's key, or a number. |

**Returns:** the ID. A number is returned as it is.

**Warnings.** Throws `NotSupportedException` if the build has no content registries, or the content hasn't been
composed yet. Throws `KeyNotFoundException` if there's no such content.

**Example:**

```csharp
uint roxanne = game.ContentId(ExpansionContent.Trainers, "TRAINER_ROXANNE_1");
```
