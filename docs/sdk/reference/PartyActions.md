# PartyActions.cs

Source: `src/EmeraldExpansion.Sdk/PartyActions.cs`. Namespace: `EmeraldExpansion.Sdk`.

The player's party from C#: opening the game's own party menu, using a bag item on a Pokémon, and the menu's held-item
and reorder actions done without the menu. Get it from [`ExpansionGame.PartyActions`](#expansiongamepartyactions).

### `ExpansionGame.PartyActions`

```csharp
public GamePartyActions PartyActions { get; }
```

The party menu and party actions. See [`GamePartyActions`](#gamepartyactions).

Read-only.

**Warnings.** Getting it checks [`GamePartyActions.Requirements`](#gamepartyactionsrequirements) and the field
boundary, until a check passes. It throws `InvalidOperationException` naming whatever the build lacks, and
`NotSupportedException` if the field boundary needs the build's API descriptor and there's none.

## `GamePartyActions`

```csharp
public sealed class GamePartyActions
```

The player's party for mods.

- [`Open`](#gamepartyactionsopen) and [`UseItem`](#gamepartyactionsuseitemuint) show the game's own field party menu,
  to choose a Pokémon or to use a bag item on one: candies used again and again, evolution and form items, and
  fusions.
- [`MoveHeldItem`](#gamepartyactionsmovehelditemguestcontext-int-int), [`Swap`](#gamepartyactionsswapguestcontext-int-int)
  and [`SetHeldItem`](#gamepartyactionssethelditemguestcontext-int-uint) do the menu's actions without it, with the
  menu's rules.

Everything starts at an idle field boundary. The methods that call the game throw `ArgumentNullException` if `context`
is null, and `InvalidOperationException` off the game thread or with a context that isn't the current one. An answer
the SDK doesn't know throws `InvalidDataException`.

**Example:**

```csharp
// Let the player use a Rare Candy from the bag, then log what changed
var request = game.PartyActions.UseItem((uint)game.Ids.Items["ITEM_RARE_CANDY"]);
// later, once request.State is Completed:
foreach (var change in request.Changes)
    mod.Log.Info($"Slot {change.Slot}: {change.FromSpecies} became {change.ToSpecies}");
```

### `GamePartyActions.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What party actions need from the build: `ADMG_OpenFieldPartyMenu`, `ADMG_GetFieldPartyMenuOpen`,
`ADMG_EndFieldPartyMenu`, `ADMG_PartyMoveHeldItem` and `ADMG_PartySwap`, `SetMonData`, `TryFormChange`, `ItemIsMail`,
`UpdateFollowingPokemon`, `SetMainCallback2` and `CB2_ReturnToField`, and the constants `MON_DATA_HELD_ITEM` and
`B_TRAINER_PLAYER`. They're checked when you get [`ExpansionGame.PartyActions`](#expansiongamepartyactions).

Read-only.

### `GamePartyActions.Open()`

```csharp
public PartyMenuRequest Open()
```

Opens the field party menu at the next idle field boundary, as the start menu opens it. It waits while a script, a
battle, a menu or locked controls hold the field. You can call this from any thread.

The menu's own end finishes the request. If the player picks a field move, such as Cut, the menu returns straight to
the field without its end callback; the SDK then finishes the request at the next idle field boundary.

**Returns:** the request, `Queued`. See [`PartyMenuRequest`](#partymenurequest).

**Warnings.** A request made while your mod's menu is open waits until the field is idle again. But if the player
leaves the menu through a field move, a request of yours that was already waiting runs before the SDK has finished the
first one. It's then marked `Faulted` inside the field boundary work, which is blamed on your mod.

### `GamePartyActions.UseItem(uint)`

```csharp
public PartyMenuRequest UseItem(uint item)
```

Uses a bag item on a Pokémon at the next idle field boundary, as the bag does. The item must be in the bag, and be one
the bag uses on a Pokémon: medicine, candies, evolution and form items, fusion items, but not a TM or HM. Rare Candy
and Exp. Candies are used again while the bag still holds one, and an evolution comes back to the menu, as from the
bag. The end comes back to the field, not to the bag.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `uint` | The item. |

**Returns:** the request, `Queued`.

**Warnings.** Throws `ArgumentOutOfRangeException` for item 0. The same as [`Open`](#gamepartyactionsopen) otherwise.

### `GamePartyActions.MoveHeldItem(GuestContext, int, int)`

```csharp
public PartyActionResult MoveHeldItem(GuestContext context, int from, int to)
```

The menu's Move item action, without the menu: the first Pokémon's held item goes to the second, and if the second
held one, they trade. Both then take their held-item forms, and the following Pokémon is updated if the lead changed.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `from` | `int` | The party slot whose item moves. |
| `to` | `int` | The party slot it goes to. |

**Returns:** `ItemMoved` or `ItemSwapped`; or `NotIdle`, `MenuOpen`, `Invalid`, `SameSlot`, `Egg`, `NoItem` or
`Mail`. See [`PartyActionResult`](#partyactionresult).

### `GamePartyActions.Swap(GuestContext, int, int)`

```csharp
public PartyActionResult Swap(GuestContext context, int slot1, int slot2)
```

The menu's Switch action, without the menu: two party Pokémon change places. When the lead changes, the following
Pokémon's step count resets and it's updated.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `slot1` | `int` | One party slot. |
| `slot2` | `int` | The other. |

**Returns:** `Done`; or `NotIdle`, `MenuOpen`, `Invalid` or `SameSlot`. Eggs can be swapped.

### `GamePartyActions.SetHeldItem(GuestContext, int, uint)`

```csharp
public PartyActionResult SetHeldItem(GuestContext context, int slot, uint item)
```

Gives a party Pokémon a held item, or takes it away with 0, and applies its held-item form, as the menu's Give and
Take do. The item isn't taken from the bag or put back in it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `slot` | `int` | The party slot. |
| `item` | `uint` | The item, or 0 for none. |

**Returns:** `Done`; `NotIdle`; `Invalid` for a slot outside the party; `Egg`; or `Mail` when the Pokémon holds mail
or `item` is mail. It doesn't check whether the party menu is open.

**Warnings.** Throws `InvalidDataException` if the descriptor lacks `FORM_CHANGE_ITEM_HOLD`.

## `PartyActionResult`

```csharp
public enum PartyActionResult
```

What a party action done without the menu did, the build's `enum ADMG_PartyResult`, plus the SDK's own `NotIdle`.

| Value | Number | Meaning |
|---|---|---|
| `Done` | 0 | It worked: the two Pokémon changed places, or the held item was set. |
| `ItemMoved` | 1 | The first Pokémon's item went to the second, which held nothing. |
| `ItemSwapped` | 2 | The two Pokémon traded held items. |
| `Invalid` | 3 | A slot is outside the current party. |
| `SameSlot` | 4 | Both slots are the same. |
| `Egg` | 5 | One of the Pokémon is an egg. Swapping places is the one action that doesn't check. |
| `NoItem` | 6 | The Pokémon whose item should move holds none. |
| `Mail` | 7 | One of the Pokémon holds mail, which has to stay with its letter, or `SetHeldItem` would give mail. |
| `MenuOpen` | 8 | The party menu is open. `SetHeldItem` is the one action that doesn't check. |
| `NotIdle` | 9 | The field isn't idle; the SDK called nothing. |

## `PartyMenuChange`

```csharp
public sealed record PartyMenuChange
```

A party slot whose species a menu changed, found by comparing the party before and after.

### `PartyMenuChange(int, uint, uint)`

```csharp
public PartyMenuChange(int Slot, uint FromSpecies, uint ToSpecies)
```

Describes a change. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Slot` | `int` | The party slot. |
| `FromSpecies` | `uint` | Its species before. |
| `ToSpecies` | `uint` | Its species after. |

### `PartyMenuChange.Slot`

```csharp
public int Slot { get; init; }
```

The party slot, from 0.

Set when the object is created (`init`), read-only after that.

### `PartyMenuChange.FromSpecies`

```csharp
public uint FromSpecies { get; init; }
```

The slot's species when the menu opened, or 0 if it was empty.

Set when the object is created (`init`), read-only after that.

### `PartyMenuChange.ToSpecies`

```csharp
public uint ToSpecies { get; init; }
```

The slot's species when the menu ended, or 0 if it's empty now.

Set when the object is created (`init`), read-only after that.

## `PartyMenuRefusal`

```csharp
public enum PartyMenuRefusal
```

Why the game wouldn't open a party menu, the build's `enum ADMG_PartyMenuOpen`.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | Not refused. |
| `NotOnField` | 1 | The player isn't on the overworld, or a battle is running. |
| `NoPokemon` | 2 | The party is empty. |
| `NotAPartyItem` | 3 | The item can't be used on a Pokémon from here: it has no field use, the party menu doesn't handle it, or it's a TM or HM, which needs the bag's own confirmation. |
| `NotInBag` | 4 | The bag doesn't have the item. |

## `PartyMenuRequest`

```csharp
public sealed class PartyMenuRequest
```

A request to show the field party menu, as [`GamePartyActions.Open`](#gamepartyactionsopen) and
[`UseItem`](#gamepartyactionsuseitemuint) return it. The menu's own end finishes it. Every property reads its current
state, from any thread.

### `PartyMenuRequest.Item`

```csharp
public uint Item { get; }
```

The item being used, or 0 for a menu opened to choose a Pokémon.

Read-only.

### `PartyMenuRequest.State`

```csharp
public PartyMenuRequestState State { get; }
```

Where the request is. See [`PartyMenuRequestState`](#partymenurequeststate-1).

Read-only.

### `PartyMenuRequest.Refusal`

```csharp
public PartyMenuRefusal Refusal { get; }
```

For a `Rejected` request, why; otherwise `None`. See [`PartyMenuRefusal`](#partymenurefusal).

Read-only.

### `PartyMenuRequest.Failure`

```csharp
public Exception? Failure { get; }
```

For a `Faulted` request, what was thrown; otherwise `null`.

Read-only.

### `PartyMenuRequest.Changes`

```csharp
public IReadOnlyList<PartyMenuChange> Changes { get; }
```

Once the request is `Completed`, the party slots whose species changed: an evolution, a form change, a fusion or
separation, or a reorder. The party is compared slot by slot, so a fusion partner leaving shows as its slot's species
changing. It's empty before then.

Read-only.

### `PartyMenuRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. A menu that's open closes only through the player.

**Returns:** `true` if it was `Queued` and is now `Cancelled`.

## `PartyMenuRequestState`

```csharp
public enum PartyMenuRequestState
```

Where a party menu request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary. |
| `Active` | 1 | The menu has opened, or the item's use has started, and it hasn't ended. |
| `Completed` | 2 | The menu ended: through the SDK's callback, or straight to the field after a field move chosen in it. |
| `Cancelled` | 3 | Withdrawn while waiting, or dropped by a game reset. |
| `Rejected` | 4 | The game wouldn't open it. See [`Refusal`](#partymenurequestrefusal). |
| `Faulted` | 5 | Opening or returning failed. See [`Failure`](#partymenurequestfailure). |
