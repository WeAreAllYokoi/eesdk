# ItemRows.cs

Source: `src/EmeraldExpansion.Sdk/Content/ItemRows.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

Helpers for writing item rows, `struct ItemInfo`, in [`ExpansionContent.Items`](ExpansionContent.md#expansioncontentitems).

## `ItemRows`

```csharp
public static class ItemRows
```

Extension methods on `IRowWriter` for item rows.

### `ItemRows.UseFromBagLike(IRowWriter, ItemInfo)`

```csharp
public static IRowWriter UseFromBagLike(this IRowWriter row, ItemInfo template)
```

Makes the item usable from the bag the same way as another item, by copying that item's `type` and `fieldUseFunc`.

With an evolution stone as the template, such as `ITEM_FIRE_STONE`, the item runs the game's
`ItemUseOutOfBattle_EvolutionStone`. The game's own code then works out which Pokémon it evolves, and uses it up. The
species still needs an evolution row that names the item.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The item row being written. |
| `template` | `ItemInfo` | The item to copy the bag behaviour from. |

**Returns:** `row`, for chaining.

**Example:**

```csharp
var fireStone = game.Items["ITEM_FIRE_STONE"];
game.Content.Add(ExpansionContent.Items, "ember-stone", row => row
    .CopyFrom("ITEM_FIRE_STONE")
    .SetText("name", "EMBER STONE")
    .UseFromBagLike(fireStone));
```
