# Forms.cs

Source: `src/EmeraldExpansion.Sdk/Forms.cs`. Namespace: `EmeraldExpansion.Sdk`.

Pokémon forms for mods: the game's own form-change decisions and the code that applies them, form-change tables for
species rows, moves that come with an item-use form, and fusions. Get it from
[`ExpansionGame.Forms`](#expansiongameforms).

### `ExpansionGame.Forms`

```csharp
public GameForms Forms { get; }
```

Forms and fusions. See [`GameForms`](#gameforms).

Read-only.

**Warnings.** Getting it checks [`GameForms.Requirements`](#gameformsrequirements), until a check passes, and throws
`InvalidOperationException` naming whatever the build lacks.

## `FormChangeMethod`

```csharp
public readonly record struct FormChangeMethod
```

A form-change trigger, the build's `enum FormChanges`, named as in the source without its `FORM_CHANGE_` prefix. Its
number comes from the build's descriptor; see [`GameForms.Value`](#gameformsvalueformchangemethod). The static
properties name the triggers; a trigger they don't list can be made by name.

What each trigger's `param1` to `param4` mean is given with it. They're the members of a
[`FormChangeRule`](#formchangerule).

### `FormChangeMethod(string)`

```csharp
public FormChangeMethod(string Name)
```

Names a trigger, such as `new FormChangeMethod("BATTLE_GIGANTAMAX")`.

| Parameter | Type | Meaning |
|---|---|---|
| `Name` | `string` | The trigger's name without `FORM_CHANGE_`. |

### `FormChangeMethod.Name`

```csharp
public string Name { get; init; }
```

The trigger's name without its prefix, such as `ITEM_HOLD`.

Set when the object is created (`init`), read-only after that.

### `FormChangeMethod.ItemHold`

```csharp
public static FormChangeMethod ItemHold { get; }
```

Giving the Pokémon a held item, or taking one away. `param1` is the item, where none means any item, and `param2` can
require an ability.

Read-only.

### `FormChangeMethod.ItemUse`

```csharp
public static FormChangeMethod ItemUse { get; }
```

Using an item on the Pokémon. `param1` is the item; `param2` can limit the change to `DAY` or `NIGHT`, and `param3`
lists status conditions that stop it.

Read-only.

### `FormChangeMethod.ItemUseMultichoice`

```csharp
public static FormChangeMethod ItemUseMultichoice { get; }
```

Using an item and then picking from a list, as the Rotom Catalog does. `param1` is the item, and `param2` the list
entry, counting from 0.

Read-only.

### `FormChangeMethod.Move`

```csharp
public static FormChangeMethod Move { get; }
```

Whether the Pokémon knows a move; this is how Keldeo's form follows Secret Sword. `param1` is the move. With `param2`
`WHEN_LEARNED`, the row applies while the move is known, and with `WHEN_FORGOTTEN`, while it isn't.

Read-only.

### `FormChangeMethod.Withdraw`

```csharp
public static FormChangeMethod Withdraw { get; }
```

Being taken out of the PC or the daycare. There are no parameters.

Read-only.

### `FormChangeMethod.Deposit`

```csharp
public static FormChangeMethod Deposit { get; }
```

Being put into the PC or the daycare. There are no parameters.

Read-only.

### `FormChangeMethod.Faint`

```csharp
public static FormChangeMethod Faint { get; }
```

Fainting, in battle or from poison in the field. There are no parameters.

Read-only.

### `FormChangeMethod.BeginBattle`

```csharp
public static FormChangeMethod BeginBattle { get; }
```

The start of a battle. It applies to every party member on both sides, whether or not they're ever sent out. `param1`
is an item the Pokémon must hold, where none means any, and `param2` and `param3` can name a move to swap out and the
move that replaces it.

Read-only.

### `FormChangeMethod.BeginWildEncounter`

```csharp
public static FormChangeMethod BeginWildEncounter { get; }
```

Being met in the wild, as Minior is. There are no parameters.

Read-only.

### `FormChangeMethod.EndBattle`

```csharp
public static FormChangeMethod EndBattle { get; }
```

The end of a battle. `param1` is an item the Pokémon must hold, where none means any, and `param2` and `param3` can
name a move to swap out and the move that replaces it.

Read-only.

### `FormChangeMethod.EndBattleEnvironment`

```csharp
public static FormChangeMethod EndBattleEnvironment { get; }
```

The end of a battle, by where it was fought, for a Pokémon that took part and didn't faint. `param1` is the battle
environment. These rows are tried before [`EndBattle`](#formchangemethodendbattle).

Read-only.

### `FormChangeMethod.BattleHpPercentTurnEnd`

```csharp
public static FormChangeMethod BattleHpPercentTurnEnd { get; }
```

HP compared with a percentage at the end of a turn. `param2` picks the comparison: above the percentage
(`HP_HIGHER_THAN`), or at or below it (`HP_LOWER_EQ_THAN`). `param1` is the ability, `param3` the percentage, and
`param4` an optional minimum level.

Read-only.

### `FormChangeMethod.BattleHpPercentSendOut`

```csharp
public static FormChangeMethod BattleHpPercentSendOut { get; }
```

The same HP comparison as [`BattleHpPercentTurnEnd`](#formchangemethodbattlehppercentturnend), made when the Pokémon
is sent out. The parameters are the same.

Read-only.

### `FormChangeMethod.BattleHpPercentDuringMove`

```csharp
public static FormChangeMethod BattleHpPercentDuringMove { get; }
```

The same HP comparison as `BattleHpPercentTurnEnd`, made while the Pokémon uses a move. `param1` to `param3` work the
same way, and `param4` is the move.

Read-only.

### `FormChangeMethod.BattleWeather`

```csharp
public static FormChangeMethod BattleWeather { get; }
```

The weather in battle. `param1` is the weather. `param2` can name an ability; if the Pokémon loses it, it goes back to
its no-weather form.

Read-only.

### `FormChangeMethod.BattleTurnEnd`

```csharp
public static FormChangeMethod BattleTurnEnd { get; }
```

The end of a turn, checked by itself. `param1` is the ability to check.

Read-only.

### `FormChangeMethod.TimeOfDay`

```csharp
public static FormChangeMethod TimeOfDay { get; }
```

The time of day in the field. `param1` is `DAY`, which covers every time except night, or `NIGHT`.

Read-only.

### `FormChangeMethod.DaysPassed`

```csharp
public static FormChangeMethod DaysPassed { get; }
```

A number of days passing. The change comes with the game's daily update, once the day count has moved on. `param1` is
the number of days, and the countdown starts once the Pokémon changes into a form other than this row's target.

Read-only.

### `FormChangeMethod.Status`

```csharp
public static FormChangeMethod Status { get; }
```

Having a status condition. `param1` is the status bits to match.

Read-only.

### `FormChangeMethod.OverworldWeather`

```csharp
public static FormChangeMethod OverworldWeather { get; }
```

The weather in the field. `param1` is the weather, and a row with `WEATHER_NONE` gives the default form. Each time the
field weather is set, the game switches every matching Pokémon in the party to the row's species and recalculates its
stats (`UpdateWeatherForms`). The same rows also choose the field sprites of following Pokémon
(`GetOverworldWeatherSpecies`).

Read-only.

### `FormChangeMethod.SourceName`

```csharp
public string SourceName { get; }
```

The trigger's full constant name, such as `FORM_CHANGE_ITEM_HOLD`.

Read-only.

### `FormChangeMethod.ToString()`

```csharp
public override string ToString()
```

**Returns:** [`SourceName`](#formchangemethodsourcename).

## `FormChangeResult`

```csharp
public enum FormChangeResult
```

What applying a form change did.

| Value | Number | Meaning |
|---|---|---|
| `Changed` | 0 | The Pokémon changed into a row's target. A party Pokémon's stats are recalculated. |
| `NoChange` | 1 | No row of that trigger applies now. A stored slot that's empty or an egg gives this too. |
| `Refused` | 2 | Not tried: the field isn't idle, the party slot is empty or holds an egg, or the box or position doesn't exist. |

## `FormChangeRule`

```csharp
public sealed record FormChangeRule
```

One row of a species' form-change table, the build's `struct FormChange`, as in Expansion's
`src/data/pokemon/form_change_tables.h`. Write them with
[`GameForms.WriteFormChanges`](#gameformswriteformchangesirowwriter-ienumerableformchangerule).

### `FormChangeRule(FormChangeMethod, ContentRef, ContentRef?, long, long, long, long)`

```csharp
public FormChangeRule(FormChangeMethod Method, ContentRef Target, ContentRef? Item = null, long Param1 = 0, long Param2 = 0, long Param3 = 0, long Param4 = 0)
```

Describes a row.

| Parameter | Type | Meaning |
|---|---|---|
| `Method` | `FormChangeMethod` | The trigger. |
| `Target` | `ContentRef` | The species it changes into. |
| `Item` | `ContentRef?` | `param1` as an item, or `null` to use `Param1`. |
| `Param1` | `long` | The trigger's first parameter. |
| `Param2` | `long` | Its second parameter. |
| `Param3` | `long` | Its third parameter. |
| `Param4` | `long` | Its fourth parameter. |

**Default:** `Item` is `null`, and the four parameters are 0.

### `FormChangeRule.Method`

```csharp
public FormChangeMethod Method { get; init; }
```

The trigger. See [`FormChangeMethod`](#formchangemethod).

Set when the object is created (`init`), read-only after that.

### `FormChangeRule.Target`

```csharp
public ContentRef Target { get; init; }
```

The species the row changes into: a base species or one a mod adds.

Set when the object is created (`init`), read-only after that.

### `FormChangeRule.Item`

```csharp
public ContentRef? Item { get; init; }
```

`param1` given as an item, so an item a mod adds works too: it's resolved when content is composed. When it's set,
[`Param1`](#formchangeruleparam1) is ignored.

Set when the object is created (`init`), read-only after that.

### `FormChangeRule.Param1`

```csharp
public long Param1 { get; init; }
```

The trigger's first parameter, used when [`Item`](#formchangeruleitem) is `null`.

Set when the object is created (`init`), read-only after that.

### `FormChangeRule.Param2`

```csharp
public long Param2 { get; init; }
```

The trigger's second parameter. For `BeginBattle` and `EndBattle` rows, it's the move replaced, as for Zacian's
Behemoth Blade.

Set when the object is created (`init`), read-only after that.

### `FormChangeRule.Param3`

```csharp
public long Param3 { get; init; }
```

The trigger's third parameter. For `BeginBattle` and `EndBattle` rows, it's the move that replaces `Param2`.

Set when the object is created (`init`), read-only after that.

### `FormChangeRule.Param4`

```csharp
public long Param4 { get; init; }
```

The trigger's fourth parameter.

Set when the object is created (`init`), read-only after that.

## `FusionDefinition`

```csharp
public sealed record FusionDefinition
```

Two Pokémon that fuse with an item, the build's `struct Fusion`, as DNA Splicers fuse Kyurem and Reshiram. Define one
with [`GameForms.DefineFusion`](#gameformsdefinefusionfusiondefinition).

### `FusionDefinition(ContentRef, ContentRef, ContentRef, ContentRef, ContentRef?, int?)`

```csharp
public FusionDefinition(ContentRef Item, ContentRef First, ContentRef Second, ContentRef Fused, ContentRef? FusionMove = null, int? PartnerSlot = null)
```

Describes a fusion.

| Parameter | Type | Meaning |
|---|---|---|
| `Item` | `ContentRef` | The item that fuses and separates them. |
| `First` | `ContentRef` | The species the player picks first. |
| `Second` | `ContentRef` | The species the player picks second. |
| `Fused` | `ContentRef` | The species they fuse into. |
| `FusionMove` | `ContentRef?` | A move taught on fusing, or `null`. |
| `PartnerSlot` | `int?` | The partner slot to use, or `null` for the next free one. |

**Default:** `FusionMove` and `PartnerSlot` are `null`.

### `FusionDefinition.Item`

```csharp
public ContentRef Item { get; init; }
```

The item that fuses the two, and separates them again.

Set when the object is created (`init`), read-only after that.

### `FusionDefinition.First`

```csharp
public ContentRef First { get; init; }
```

The species the player picks first. It becomes the fused Pokémon.

Set when the object is created (`init`), read-only after that.

### `FusionDefinition.Second`

```csharp
public ContentRef Second { get; init; }
```

The species the player picks second. While the two are fused, it waits in a partner slot of the PC storage,
`gPokemonStoragePtr->fusions`, which the save keeps.

Set when the object is created (`init`), read-only after that.

### `FusionDefinition.Fused`

```csharp
public ContentRef Fused { get; init; }
```

The species they fuse into.

Set when the object is created (`init`), read-only after that.

### `FusionDefinition.FusionMove`

```csharp
public ContentRef? FusionMove { get; init; }
```

A move taught on fusing and forgotten on separating, or `null`. Moves the separated forms can't use are forgotten
(`FORGET_EXTRA_MOVES`).

Set when the object is created (`init`), read-only after that.

### `FusionDefinition.PartnerSlot`

```csharp
public int? PartnerSlot { get; init; }
```

The partner slot the second Pokémon waits in, from `ADMG_FIRST_MOD_FUSION_STORAGE` to `MAX_FUSION_STORAGE` − 1 (4 to
15 in build 46). With `null`, the next slot no mod uses yet is taken, in the order fusions are defined.

Set when the object is created (`init`), read-only after that.

## `GameForms`

```csharp
public sealed class GameForms
```

Forms for mods.

- **Decisions:** [`Target`](#gameformstargetguestcontext-int-formchangemethod) and
  [`BattleTarget`](#gameformsbattletargetguestcontext-int-formchangemethod-uint) ask the game which form a Pokémon
  would change into.
- **Changes:** [`TryChangeParty`](#gameformstrychangepartyguestcontext-int-formchangemethod),
  [`TryChangeBoxed`](#gameformstrychangeboxedguestcontext-int-int-formchangemethod),
  [`ApplyTimeForms`](#gameformsapplytimeformsguestcontext) and
  [`ApplyDaysPassed`](#gameformsapplydayspassedguestcontext-int) run the game's own code, from an idle field only.
  Nothing here changes a form inside a battle; a battle's own triggers stay with the game.
- **Content:** [`WriteFormChanges`](#gameformswriteformchangesirowwriter-ienumerableformchangerule),
  [`ItemFormMoves`](#gameformsitemformmovescontentref-contentref-contentref-contentref) and
  [`DefineFusion`](#gameformsdefinefusionfusiondefinition), while mods load.

The methods that call the game throw `ArgumentNullException` if `context` is null, and `InvalidOperationException`
off the game thread or with a context that isn't the current one. A trigger the descriptor has no number for throws
`InvalidDataException`.

**Example:**

```csharp
// While the mod loads: a new species that changes into its storm form while it holds a Damp Rock
var storm = game.Content.Add(ExpansionContent.Species, "cloudlet-storm", row => row
    .CopyFrom("SPECIES_CASTFORM_RAINY")
    .SetPointer("formSpeciesIdTable", 0));
game.Content.Add(ExpansionContent.Species, "cloudlet", row => game.Forms.WriteFormChanges(row
    .CopyFrom("SPECIES_CASTFORM")
    .SetPointer("formSpeciesIdTable", 0),
    [new FormChangeRule(FormChangeMethod.ItemHold, ContentRef.Added(storm), Item: ContentRef.Base("ITEM_DAMP_ROCK"))]));
```

### `GameForms.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What forms need from the build: the game's form-change functions (`GetFormChangeTargetSpecies`,
`GetFormChangeTargetSpeciesBoxMon`, `TryFormChange`, `TryBoxMonFormChange`, `GetBattleFormChangeTargetSpecies`,
`FormChangeTimeUpdate`, `UpdateDaysPassedSinceFormChange`), `GetBoxedMonPtr`, `UpdateFollowingPokemon`, `DeleteMove`,
the hooks `ADMG_ItemFormChangeMoves` and `ADMG_GetFusionTable`, `gPokemonStoragePtr`, and the constants
`B_TRAINER_PLAYER`, `FUSION_TERMINATOR`, `MAX_FUSION_STORAGE` and `ADMG_FIRST_MOD_FUSION_STORAGE`.

Read-only.

### `GameForms.Value(FormChangeMethod)`

```csharp
public uint Value(FormChangeMethod method)
```

The trigger's number in this build.

| Parameter | Type | Meaning |
|---|---|---|
| `method` | `FormChangeMethod` | The trigger. |

**Returns:** the number of its `FORM_CHANGE_*` constant.

**Warnings.** Throws `InvalidDataException` if the descriptor has no such constant.

### `GameForms.Target(GuestContext, int, FormChangeMethod)`

```csharp
public uint Target(GuestContext context, int slot, FormChangeMethod method)
```

The species a party Pokémon would change into by a trigger now (`GetFormChangeTargetSpecies`). Nothing changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `slot` | `int` | The party slot. |
| `method` | `FormChangeMethod` | The trigger. |

**Returns:** the target species, or the Pokémon's own species when no row applies.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside the party's capacity, and what
[`ExpansionGame.Party`](ExpansionGame.World.md#expansiongameparty) throws.

### `GameForms.BattleTarget(GuestContext, int, FormChangeMethod, uint)`

```csharp
public uint BattleTarget(GuestContext context, int battler, FormChangeMethod method, uint ability)
```

The species a battler would change into by a trigger, from the battle's own state, such as the weather or the move in
use (`GetBattleFormChangeTargetSpecies`). Nothing changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `battler` | `int` | The battler. |
| `method` | `FormChangeMethod` | The trigger. |
| `ability` | `uint` | The ability to judge it with, as the battle passes the battler's current ability. |

**Returns:** the target species, as the game's function returns it.

### `GameForms.TryChangeParty(GuestContext, int, FormChangeMethod)`

```csharp
public FormChangeResult TryChangeParty(GuestContext context, int slot, FormChangeMethod method)
```

Applies a trigger to a party Pokémon as the game's `TryFormChange` does: with the moves of `BeginBattle` and
`EndBattle` rows, the day limit, and recalculated stats. When the lead Pokémon changes, the following Pokémon is
updated to show its new form.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `slot` | `int` | The party slot. |
| `method` | `FormChangeMethod` | The trigger. |

**Returns:** `Changed`, `NoChange`, or `Refused` if the field isn't idle, or the slot is empty or holds an egg. See
[`FormChangeResult`](#formchangeresult).

### `GameForms.TryChangeBoxed(GuestContext, int, int, FormChangeMethod)`

```csharp
public FormChangeResult TryChangeBoxed(GuestContext context, int box, int position, FormChangeMethod method)
```

Applies a trigger to a stored Pokémon, as the game's `TryBoxMonFormChange` does. Only the species changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `box` | `int` | The PC box, from 0. |
| `position` | `int` | The position in the box, from 0. |
| `method` | `FormChangeMethod` | The trigger. |

**Returns:** `Changed`; `NoChange`, including for an empty position or an egg; or `Refused` if the field isn't idle,
or the box or position doesn't exist.

**Warnings.** The game takes `box` and `position` as bytes: a value below 0 or above 255 throws `ArgumentException`
from the call, rather than being cut down.

### `GameForms.ApplyTimeForms(GuestContext)`

```csharp
public void ApplyTimeForms(GuestContext context)
```

Applies the party's time-of-day forms now (`FormChangeTimeUpdate`), for a mod that moved the clock.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |

**Warnings.** Throws `InvalidOperationException` if the field isn't idle.

### `GameForms.ApplyDaysPassed(GuestContext, int)`

```csharp
public void ApplyDaysPassed(GuestContext context, int days)
```

Counts days passing for forms with a day limit, such as Hoopa Unbound and Furfrou's trims
(`UpdateDaysPassedSinceFormChange`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `days` | `int` | How many days passed, 0 or more. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a negative `days`, and `InvalidOperationException` if the field
isn't idle.

### `GameForms.WriteFormChanges(IRowWriter, IEnumerable<FormChangeRule>)`

```csharp
public IRowWriter WriteFormChanges(IRowWriter species, IEnumerable<FormChangeRule> rules)
```

Writes a species row's form-change table, `SpeciesInfo.formChangeTable`, from rules, with its terminator. Use it in the
row function of the species' `Add` or `Patch`, while mods load.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `IRowWriter` | The species row being written. |
| `rules` | `IEnumerable<FormChangeRule>` | The table's rows, in order. |

**Returns:** `species`, for chaining.

**Warnings.** Throws `ArgumentNullException` if `species` or `rules` is null, and `InvalidDataException` for a trigger
the descriptor has no number for. A target or item that doesn't resolve fails composition.

### `GameForms.ItemFormMoves(ContentRef, ContentRef, ContentRef?, ContentRef[])`

```csharp
public void ItemFormMoves(ContentRef item, ContentRef target, ContentRef? learn, params ContentRef[] forget)
```

Moves that come with an item-use form. When `item` has changed a Pokémon into `target` from the party menu, the
Pokémon forgets the moves in `forget` and learns `learn`, through the party menu's own move teaching.

This wraps the game's `ADMG_ItemFormChangeMoves`, which upstream writes for the Rotom Catalog only. Rules are tried in
the order they're added, and an item and target no rule names go to the game, so the Rotom Catalog still works.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | The item used. |
| `target` | `ContentRef` | The form it changed into. |
| `learn` | `ContentRef?` | The move to learn, or `null` for none. |
| `forget` | `ContentRef[]` | The moves to forget first. |

**When it fires:** while the party menu finishes an item-use form change.

**Warnings.** Throws `ArgumentNullException` if `forget` is null. A reference to an added item, species or move that
the content registry hasn't composed throws `InvalidOperationException` inside the wrap, which stops the game and
names your mod.

### `GameForms.DefineFusion(FusionDefinition)`

```csharp
public int DefineFusion(FusionDefinition definition)
```

Defines a fusion of species, added or base. The game's own fusion item use, `ItemUseCB_Fusion`, then fuses and
separates them, keeping the partner in its PC storage slot, which the save keeps.

The SDK wraps the game's `ADMG_GetFusionTable`. At the first lookup after content is composed, it builds a table for
each species any mod's definitions name: the species' own base rows first, then every mod's rows, in the
[load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order), the mod highest in it first. Where two mods' rows match the same fusion,
the higher mod's comes first and wins. Partner slots are shared by every mod.

| Parameter | Type | Meaning |
|---|---|---|
| `definition` | `FusionDefinition` | The fusion. |

**Returns:** the partner slot, an index of `gPokemonStoragePtr->fusions`.

**Warnings.** Throws `ArgumentNullException` if `definition` is null, and `InvalidOperationException` once content has
been composed, or if a fusion of your mod or another mod already uses the slot (the message names that mod). Throws
`ArgumentOutOfRangeException` if the slot is outside 4 to 15, or no slot is free.

### `GameForms.FusionPartner(int)`

```csharp
public PokemonRecord? FusionPartner(int slot)
```

The Pokémon waiting in a fusion partner slot.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, from 0 to `MAX_FUSION_STORAGE` − 1. |

**Returns:** the Pokémon, or `null` when the slot is empty or its memory can't be read.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside the range, and `NotSupportedException` if the SDK
has no Pokémon codec for this build.
