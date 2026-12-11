The party menu is where the player looks at their six Pokémon, uses items on them, swaps their order and moves held
items between them. A mod can open the game's own party menu, have the player use a bag item on a Pokémon, and do the
menu's actions without opening it, through [`game.PartyActions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PartyActions.md#gamepartyactions).

## Open the menu

[`Open`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PartyActions.md#gamepartyactionsopen) opens the field party menu, as the start menu does, at the
next idle moment:

```csharp
var request = game.PartyActions.Open();
```

The request finishes when the player leaves the menu. You can call it from any thread.

## Use an item on a Pokémon

[`UseItem`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PartyActions.md#gamepartyactionsuseitemuint) opens the menu to use a bag item on a Pokémon, as
the bag does:

```csharp
var request = game.PartyActions.UseItem((uint)game.Ids.Items["ITEM_RARE_CANDY"]);
// Once request.State is Completed:
foreach (var change in request.Changes)
    mod.Log.Info($"Slot {change.Slot}: {change.FromSpecies} became {change.ToSpecies}");
```

The item must be in the bag, and be one the bag uses on a Pokémon: medicine, candies, evolution and form items, fusion
items, but not a TM. Candies are used again while the bag has more, and an evolution returns to the menu, as from the
bag. The request lists what changed. When the player is done, the game goes back to the field, not to the bag.

## Do the menu's actions without it

From field-boundary work, without opening anything:

- [`MoveHeldItem`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PartyActions.md#gamepartyactionsmovehelditemguestcontext-int-int) moves a held item from
  one Pokémon to another.
- [`Swap`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PartyActions.md#gamepartyactionsswapguestcontext-int-int) swaps two party slots.
- [`SetHeldItem`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/PartyActions.md#gamepartyactionssethelditemguestcontext-int-uint) gives a Pokémon a held
  item, or takes it with 0, and applies its held-item form. The bag isn't touched.

Each follows the menu's own rules, and says why when it refuses: the field isn't idle, a slot is empty, the Pokémon is
an egg, or the item is mail.

## One request at a time

Don't queue a second party menu request while one is waiting. If the player leaves the first menu with a field move,
such as Cut, the second runs before the first has finished, and fails. Wait for each request to end first.

To read and edit the party's Pokémon directly, see [world state](World-state#the-party). For the summary screen, see
[summary screen](Summary-screen).
