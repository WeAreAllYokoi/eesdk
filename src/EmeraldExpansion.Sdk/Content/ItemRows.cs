using EmeraldExpansion.Sdk.Data;

namespace EmeraldExpansion.Sdk.Content;

/// <summary>Item rows (<c>struct ItemInfo</c>) written for <see cref="ExpansionContent.Items"/>.</summary>
public static class ItemRows
{
    /// <summary>
    /// Makes the item usable from the bag the way <paramref name="template"/> is: its <c>type</c> and <c>fieldUseFunc</c> are the
    /// template's. With an evolution stone as the template (<c>ITEM_FIRE_STONE</c>) the item runs
    /// <c>ItemUseOutOfBattle_EvolutionStone</c>, and the game's own code checks which Pokémon it evolves and uses it up; the species
    /// still needs an evolution that names the item.
    /// </summary>
    public static IRowWriter UseFromBagLike(this IRowWriter row, ItemInfo template) =>
        row.Set("type", template.Type).SetPointer("fieldUseFunc", template.View.FieldUseFunc);
}
