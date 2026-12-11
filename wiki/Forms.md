Many species have forms: Castform's weather forms, Rotom's appliances, Deoxys's formes, Kyurem fused with Reshiram. A
Pokémon changes form when something triggers it: an item held or used, a move, the weather, the time, a battle starting
or ending. A mod can give species forms of their own, ask the game which form a Pokémon would take, and change forms
from the field, through [`game.Forms`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameforms).

## Give a species forms

A species' forms are a table in its row: for each trigger, the form it changes into.
[`WriteFormChanges`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformswriteformchangesirowwriter-ienumerableformchangerule) writes that
table from rules, while your mod loads:

```csharp
var storm = game.Content.Add(ExpansionContent.Species, "cloudlet-storm", row => row
    .CopyFrom("SPECIES_CASTFORM_RAINY")
    .SetPointer("formSpeciesIdTable", 0));

game.Content.Add(ExpansionContent.Species, "cloudlet", row => game.Forms.WriteFormChanges(row
    .CopyFrom("SPECIES_CASTFORM")
    .SetPointer("formSpeciesIdTable", 0),
    [new FormChangeRule(FormChangeMethod.ItemHold, ContentRef.Added(storm), Item: ContentRef.Base("ITEM_DAMP_ROCK"))]));
```

Each [`FormChangeRule`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#formchangerule) is a trigger, the form, and the trigger's item or
parameters. The triggers are the game's own `FORM_CHANGE_` methods
([`FormChangeMethod`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#formchangemethod)); the game then runs them as it runs its own forms. See
[content](Content) for adding the species themselves.

For an item that changes a form from the party menu, as the Rotom Catalog does,
[`ItemFormMoves`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformsitemformmovescontentref-contentref-contentref-contentref) says which
moves the Pokémon forgets and learns with the new form.

## Ask which form a Pokémon would take

[`Target`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformstargetguestcontext-int-formchangemethod) asks the game which form a party
Pokémon would change into for a trigger, and changes nothing.
[`BattleTarget`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformsbattletargetguestcontext-int-formchangemethod-uint) asks the same for a
battler.

## Change a form from the field

From field-boundary work, run the game's own form-change code:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var result = game.Forms.TryChangeParty(ctx, 0, FormChangeMethod.ItemHold);
    mod.Log.Info($"Lead: {result}");
});
```

- [`TryChangeParty`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformstrychangepartyguestcontext-int-formchangemethod) and
  [`TryChangeBoxed`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformstrychangeboxedguestcontext-int-int-formchangemethod) apply a trigger
  to one Pokémon, with the moves, day limits and stats the game's own change gives.
- [`ApplyTimeForms`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformsapplytimeformsguestcontext) and
  [`ApplyDaysPassed`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformsapplydayspassedguestcontext-int) run the time-of-day and
  days-passed changes for the party.

Forms that change inside a battle stay with the battle's own triggers; nothing here changes them.

## Fusions

[`DefineFusion`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#gameformsdefinefusionfusiondefinition) defines two species and the item that
fuses them, as the game fuses Kyurem. The game's own fusion item then fuses and separates them, and keeps the partner
in a storage slot of the save.

Each fusion's partner is kept in one of the save's fusion slots, 4 to 15, shared by every mod. Left to choose, the SDK
takes the first slot no mod uses yet. A slot you ask for that another mod's fusion already has is refused, and the
error names that mod. When two mods fuse the same species, its table holds both mods' fusions.

A slot the SDK picks depends on which fusions were defined before yours, so it can change when fusion mods are added,
removed or reordered, and your fusion would then find another fusion's partner in the save. To keep your slot, give
[`PartnerSlot`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Forms.md#fusiondefinitionpartnerslot).
