# GameStateView

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

Named, checked access to one game's state: the trainer, money, location, flags, vars, bag, party and PC boxes. An
Emerald Expansion mod gets a read-only one from [`ExpansionGame.State`](../ExpansionGame.World.md#expansiongamestate).

## `GameStateView`

```csharp
public sealed class GameStateView
```

Named, checked access to one game's state. The same code edits a decoded save, offline, and the running game's memory,
live, so both follow one layout and one set of rules. Every write is checked for range and name against the build's
layout.

Through `game.State` the view is read-only: any write throws `NotSupportedException`. Argument checks come first and
throw their own exceptions, and a call that ends up writing nothing, such as setting an item the pocket doesn't hold to
0, doesn't throw. A save tool that opens a save file can write through it.

Each read of `game.State` makes a new view, because the game moves its save blocks. Use one only for reads close
together, on the game thread.

Boxes, slots, party slots and the like are numbered from 0 here, though messages count them from 1.

**Example:**

```csharp
var state = game.State;
mod.Log.Info($"{state.PlayerName} has {state.Money} money and {state.ItemCount(game.Ids.Items["ITEM_POTION"])} Potions.");
```

### `GameStateView(StateLayout, IStateMemory, IStateMemory, PartyRegion, IStateMemory?)`

```csharp
public GameStateView(StateLayout layout, IStateMemory saveBlock1, IStateMemory saveBlock2, PartyRegion party, IStateMemory? storage = null)
```

A view over a game's state. The SDK and the save tools make these.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `StateLayout` | The build's state layout. See [`StateLayout`](StateLayout.md). |
| `saveBlock1` | `IStateMemory` | SaveBlock1. See [`IStateMemory`](IStateMemory.md). |
| `saveBlock2` | `IStateMemory` | SaveBlock2. |
| `party` | `PartyRegion` | Where the party is. See [`PartyRegion`](PartyRegion.md). |
| `storage` | `IStateMemory?` | The PC storage, or `null` for none. |

**Default:** `storage` is `null`.

### `GameStateView.SetContinueWarp(int, int, int, int)`

```csharp
public void SetContinueWarp(int mapId, int warpId, int x, int y)
```

For a save file: where the game puts the player when the save is continued, through the game's own continue-game warp.
It also sets the `CONTINUE_GAME_WARP` bit of SaveBlock2's `specialSaveWarpFlags`. The map's own layout loads as usual,
so nothing is patched into map data. Through `game.State` it throws, as every write does.

| Parameter | Type | Meaning |
|---|---|---|
| `mapId` | `int` | The map: one of the build's maps, not one a mod added. |
| `warpId` | `int` | The map's warp, or -1 to place the player at `x` and `y`. |
| `x` | `int` | The x position, -1 to 32767. |
| `y` | `int` | The y position, -1 to 32767. |

**Warnings.** Throws `ArgumentException` for a map that isn't one of the build's own, so a map a mod added can't be the
target, and `ArgumentOutOfRangeException` for a warp
outside -1 to 127 or a position outside its range.

### `GameStateView.GetFlag(int)`

```csharp
public bool GetFlag(int id)
```

Whether a saved flag is set.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The flag. |

**Returns:** `true` if it's set.

**Warnings.** Throws `ArgumentOutOfRangeException` for a flag that isn't saved: a flag below 1, past the saved flags,
or a special flag, which lives only in memory.

### `GameStateView.GetFlag(string)`

```csharp
public bool GetFlag(string name)
```

Whether a saved flag is set, by name or number.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The flag's name, such as `FLAG_BADGE01_GET`, or its number. |

**Returns:** `true` if it's set.

**Warnings.** Throws `ArgumentException` for a name the build doesn't have. Otherwise the same as
[`GetFlag(int)`](#gamestateviewgetflagint).

### `GameStateView.SetFlag(int, bool)`

```csharp
public void SetFlag(int id, bool value)
```

Sets or clears a saved flag.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The flag. |
| `value` | `bool` | `true` to set it. |

**Warnings.** The same as [`GetFlag(int)`](#gamestateviewgetflagint).

### `GameStateView.SetFlag(string, bool)`

```csharp
public void SetFlag(string name, bool value)
```

Sets or clears a saved flag, by name or number.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The flag's name or number. |
| `value` | `bool` | `true` to set it. |

**Warnings.** The same as [`GetFlag(string)`](#gamestateviewgetflagstring).

### `GameStateView.GetVar(int)`

```csharp
public uint GetVar(int id)
```

A saved var's value: 32 bits in a native-save build, 16 bits otherwise.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The var. |

**Returns:** the value.

**Warnings.** Throws `ArgumentOutOfRangeException` for a var that isn't saved.

### `GameStateView.GetVar(string)`

```csharp
public uint GetVar(string name)
```

A saved var's value, by name or number.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The var's name or number. |

**Returns:** the value.

**Warnings.** Throws `ArgumentException` for a name the build doesn't have. Otherwise the same as
[`GetVar(int)`](#gamestateviewgetvarint).

### `GameStateView.SetVar(int, uint)`

```csharp
public void SetVar(int id, uint value)
```

Sets a saved var: 32 bits in a native-save build, 16 bits otherwise.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The var. |
| `value` | `uint` | The value. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a var that isn't saved, or a value over 65535 in a 16-bit build.

### `GameStateView.SetVar(string, uint)`

```csharp
public void SetVar(string name, uint value)
```

Sets a saved var, by name or number.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The var's name or number. |
| `value` | `uint` | The value. |

**Warnings.** Throws `ArgumentException` for a name the build doesn't have. Otherwise the same as
[`SetVar(int, uint)`](#gamestateviewsetvarint-uint).

### `GameStateView.Pocket(BagPocket)`

```csharp
public IReadOnlyList<BagEntry> Pocket(BagPocket pocket)
```

The slots of a bag pocket that hold an item. Quantities are decoded from the save's encryption.

| Parameter | Type | Meaning |
|---|---|---|
| `pocket` | `BagPocket` | The pocket. See [`BagPocket`](BagPocket.md). |

**Returns:** the slots, in order. See [`BagEntry`](BagEntry.md).

### `GameStateView.Capacity(BagPocket)`

```csharp
public int Capacity(BagPocket pocket)
```

The most one bag slot of a pocket holds: `MAX_BAG_ITEM_CAPACITY`, or `MAX_BERRY_CAPACITY` in the berry pocket. A layout
without those values, such as the Expansion builds', whose bag holds 999 of anything, gives 999.

| Parameter | Type | Meaning |
|---|---|---|
| `pocket` | `BagPocket` | The pocket. |

**Returns:** the capacity.

### `GameStateView.ItemCount(int)`

```csharp
public int ItemCount(int item)
```

How many of an item the bag holds, across every pocket and slot.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | The item. |

**Returns:** the count.

### `GameStateView.SetItemQuantity(BagPocket, int, int)`

```csharp
public void SetItemQuantity(BagPocket pocket, int item, int quantity)
```

Sets an item's quantity in a pocket, using its slot or the first empty one; 0 removes it. The pocket must be the right
one for the item. [`PocketOf`](#gamestateviewpocketofgamedata-int) gives it, and
[`GuessPocket`](#gamestateviewguesspocketint) covers balls, TMs, HMs and berries without the ROM.

| Parameter | Type | Meaning |
|---|---|---|
| `pocket` | `BagPocket` | The pocket. |
| `item` | `int` | The item. |
| `quantity` | `int` | The quantity, from 0 to the pocket's [`Capacity`](#gamestateviewcapacitybagpocket). |

**Warnings.** Throws `ArgumentException` for item 0 or one the build doesn't have, `ArgumentOutOfRangeException` for a
quantity outside its range, and `InvalidOperationException` if the pocket has no free slot.

### `GameStateView.PocketOf(GameData, int)`

```csharp
public BagPocket PocketOf(GameData data, int item)
```

The pocket the game puts an item in, from the ROM.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `GameData` | The ROM data. See [`GameData`](GameData.md). |
| `item` | `int` | The item. |

**Returns:** the pocket.

**Warnings.** Throws `ArgumentException` for an item that can't be carried in the bag, or one the build doesn't have.

### `GameStateView.SetItemQuantity(GameData, int, int)`

```csharp
public void SetItemQuantity(GameData data, int item, int quantity)
```

Sets an item's quantity in the pocket the game puts it in.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `GameData` | The ROM data. |
| `item` | `int` | The item. |
| `quantity` | `int` | The quantity. |

**Warnings.** The same as [`PocketOf`](#gamestateviewpocketofgamedata-int) and
[`SetItemQuantity(BagPocket, int, int)`](#gamestateviewsetitemquantitybagpocket-int-int).

### `GameStateView.AddItem(GameData, int, int)`

```csharp
public void AddItem(GameData data, int item, int count)
```

Adds to an item's quantity in its own pocket, by `AddBagItem`'s rule for one slot: at most the pocket's capacity.

| Parameter | Type | Meaning |
|---|---|---|
| `data` | `GameData` | The ROM data. |
| `item` | `int` | The item. |
| `count` | `int` | How many to add, at least 1. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a count under 1, and `InvalidOperationException` if the total
would pass the capacity. Otherwise the same as [`SetItemQuantity(GameData, int, int)`](#gamestateviewsetitemquantitygamedata-int-int).

### `GameStateView.GuessPocket(int)`

```csharp
public BagPocket? GuessPocket(int item)
```

A pocket guessed from an item's name, without the ROM: `ITEM_TM` and `ITEM_HM` names are TMs and HMs, `_BERRY` names
berries, and `_BALL` names Poké Balls.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | The item. |

**Returns:** the pocket, or `null` when the name doesn't say.

### `GameStateView.PartyPokemon(int)`

```csharp
public PokemonRecord PartyPokemon(int index)
```

A party Pokémon, decoded.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The party slot. |

**Returns:** the record. See [`PokemonRecord`](PokemonRecord.md).

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside the party. The party's slots stop at six,
whatever [`PartyCount`](#gamestateviewpartycount) says.

### `GameStateView.EditPartyPokemon(int, Action<PokemonRecord>)`

```csharp
public void EditPartyPokemon(int index, Action<PokemonRecord> edit)
```

Decodes a party Pokémon, changes it, and writes it back with a fresh checksum.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The party slot. |
| `edit` | `Action<PokemonRecord>` | Changes the record. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside the party, and `InvalidOperationException` for a
record whose checksum fails, a Bad Egg, which isn't edited.

### `GameStateView.RemovePartyPokemon(int)`

```csharp
public void RemovePartyPokemon(int index)
```

Removes a party Pokémon and closes the gap, as the game keeps the party together.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The party slot. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside the party, and `InvalidOperationException` for
the last Pokémon.

### `GameStateView.SwapPartyPokemon(int, int)`

```csharp
public void SwapPartyPokemon(int a, int b)
```

Swaps two party Pokémon.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `int` | One party slot. |
| `b` | `int` | The other. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot outside the party.

### `GameStateView.AddPartyPokemon(PokemonRecord)`

```csharp
public void AddPartyPokemon(PokemonRecord mon)
```

Adds a Pokémon at the end of the party.

| Parameter | Type | Meaning |
|---|---|---|
| `mon` | `PokemonRecord` | A party record. |

**Warnings.** Throws `ArgumentException` for a box record or one whose checksum fails, and `InvalidOperationException`
if the party is full.

### `GameStateView.BoxName(int)`

```csharp
public string BoxName(int box)
```

A box's name.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |

**Returns:** the name.

**Warnings.** Throws `ArgumentOutOfRangeException` for a box the PC doesn't have, and `InvalidOperationException` if
the view has no PC storage.

### `GameStateView.SetBoxName(int, string)`

```csharp
public void SetBoxName(int box, string name)
```

Renames a box.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `name` | `string` | The name. |

**Warnings.** The same as [`BoxName`](#gamestateviewboxnameint), and `ArgumentException` for a name that's empty, too
long, or has a character the game can't write.

### `GameStateView.BoxPokemon(int, int)`

```csharp
public PokemonRecord? BoxPokemon(int box, int slot)
```

The Pokémon in a box slot, decoded.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `slot` | `int` | The slot. |

**Returns:** the record, or `null` for an empty slot. A slot is empty when it has no species, as the game reads it,
whatever other bytes it keeps. A record that fails its checksum is a Bad Egg, which the game shows, so it's returned.

**Warnings.** Throws `ArgumentOutOfRangeException` for a box or slot the PC doesn't have, and `InvalidOperationException`
if the view has no PC storage.

### `GameStateView.BoxContents()`

```csharp
public IEnumerable<(int Box, int Slot, PokemonRecord Pokemon)> BoxContents()
```

Every Pokémon in the PC, box by box.

**Returns:** each one with its box and slot, read as you go.

**Warnings.** Throws `InvalidOperationException` if the view has no PC storage. The list is made as you go through it,
so the exception comes when you first enumerate it, not when you call the method.

### `GameStateView.FirstEmptyBoxSlot()`

```csharp
public (int Box, int Slot)? FirstEmptyBoxSlot()
```

The first empty slot in the PC, box by box.

**Returns:** its box and slot, or `null` if the PC is full.

**Warnings.** Throws `InvalidOperationException` if the view has no PC storage.

### `GameStateView.PutBoxPokemon(int, int, PokemonRecord)`

```csharp
public void PutBoxPokemon(int box, int slot, PokemonRecord mon)
```

Stores a box record in an empty slot.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `slot` | `int` | The slot. |
| `mon` | `PokemonRecord` | A box record. |

**Warnings.** Throws `ArgumentException` for a party record, one whose checksum fails or one without a species, and
`InvalidOperationException` if the slot is occupied. Otherwise the same as [`BoxPokemon`](#gamestateviewboxpokemonint-int).

### `GameStateView.EditBoxPokemon(int, int, Action<PokemonRecord>)`

```csharp
public void EditBoxPokemon(int box, int slot, Action<PokemonRecord> edit)
```

Decodes a boxed Pokémon, changes it, and writes it back with a fresh checksum.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `slot` | `int` | The slot. |
| `edit` | `Action<PokemonRecord>` | Changes the record. |

**Warnings.** Throws `InvalidOperationException` for an empty slot or a record whose checksum fails. Otherwise the same
as [`BoxPokemon`](#gamestateviewboxpokemonint-int).

### `GameStateView.RemoveBoxPokemon(int, int)`

```csharp
public void RemoveBoxPokemon(int box, int slot)
```

Empties a box slot.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `slot` | `int` | The slot. |

**Warnings.** Throws `InvalidOperationException` if the slot is already empty. Otherwise the same as
[`BoxPokemon`](#gamestateviewboxpokemonint-int).

### `GameStateView.MoveBoxPokemon(int, int, int, int)`

```csharp
public void MoveBoxPokemon(int fromBox, int fromSlot, int toBox, int toSlot)
```

Moves a boxed Pokémon to an empty slot, in any box. Its bytes move unchanged.

| Parameter | Type | Meaning |
|---|---|---|
| `fromBox` | `int` | The box it's in. |
| `fromSlot` | `int` | Its slot. |
| `toBox` | `int` | The box it goes to. |
| `toSlot` | `int` | The slot it goes to. |

**Warnings.** Throws `InvalidOperationException` if the first slot is empty or the second is occupied. Otherwise the
same as [`BoxPokemon`](#gamestateviewboxpokemonint-int).

### `GameStateView.DepositPartyPokemon(int, int, int)`

```csharp
public void DepositPartyPokemon(int partyIndex, int box, int slot)
```

Moves a party Pokémon into an empty box slot. The party keeps at least one Pokémon.

| Parameter | Type | Meaning |
|---|---|---|
| `partyIndex` | `int` | The party slot. |
| `box` | `int` | The box. |
| `slot` | `int` | The slot. |

**Warnings.** Throws `InvalidOperationException` if the slot is occupied, it's the party's last Pokémon, the party
slot's data fails its checksum, or the Pokémon has a status condition its box record doesn't carry (heal it first).
Otherwise
the same as [`PartyPokemon`](#gamestateviewpartypokemonint) and [`BoxPokemon`](#gamestateviewboxpokemonint-int).

### `GameStateView.WithdrawBoxPokemon(int, int, PokemonFactory)`

```csharp
public void WithdrawBoxPokemon(int box, int slot, PokemonFactory factory)
```

Moves a boxed Pokémon into the party, with its stats worked out as the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `slot` | `int` | The slot. |
| `factory` | `PokemonFactory` | Works out the party stats. See [`PokemonFactory`](PokemonFactory.md). |

**Warnings.** Throws `InvalidOperationException` if the slot is empty, the party is full, the boxed data fails its
checksum, or the Pokémon has a status condition stored in the box (heal it first). Otherwise the same as
[`BoxPokemon`](#gamestateviewboxpokemonint-int).

### `GameStateView.Validate()`

```csharp
public IReadOnlyList<string> Validate()
```

The problems the game would meet with this state: a party count outside 0 to 6, Bad Eggs, empty or unknown species in
the party or boxes, money over its maximum, and unknown or overfull items in the bag.

**Returns:** the problems, as messages; empty when the state is consistent.

### `GameStateView.Storage`

```csharp
public IStateMemory Storage { get; }
```

The PC storage: the save's storage block in a save file, or what `gPokemonStoragePtr` points at, live.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the view has no PC storage.

### `GameStateView.Layout`

```csharp
public StateLayout Layout { get; }
```

The build's state layout.

Read-only.

### `GameStateView.SaveBlock1`

```csharp
public IStateMemory SaveBlock1 { get; }
```

SaveBlock1's memory.

Read-only.

### `GameStateView.SaveBlock2`

```csharp
public IStateMemory SaveBlock2 { get; }
```

SaveBlock2's memory.

Read-only.

### `GameStateView.Party`

```csharp
public PartyRegion Party { get; }
```

Where the party is.

Read-only.

### `GameStateView.AddedSpecies`

```csharp
public IReadOnlySet<int> AddedSpecies { get; init; }
```

The species the running game has beyond the build's names: in a build that can add content, the ones mods added.
[`Validate`](#gamestateviewvalidate) accepts them. The host's own view and `game.State` set it from the composed content, and
the save editor from the save's ID map. Before the content is composed it's empty.

Set when the object is created (`init`), read-only after that.

### `GameStateView.PlayerName`

```csharp
public string PlayerName { get; set; }
```

The player's name.

Read-write.

**Warnings.** Setting it throws `ArgumentException` for a name that's empty, too long, or has a character the game
can't write.

### `GameStateView.Gender`

```csharp
public int Gender { get; set; }
```

The player's gender: 0 male, 1 female.

Read-write.

**Warnings.** Setting it throws `ArgumentOutOfRangeException` for any other value.

### `GameStateView.TrainerId`

```csharp
public uint TrainerId { get; set; }
```

The full 32-bit trainer ID. The ID No. the game shows is its low 16 bits.

Read-write.

### `GameStateView.PlayTime`

```csharp
public TimeSpan PlayTime { get; }
```

The play time the save shows.

Read-only.

### `GameStateView.Money`

```csharp
public uint Money { get; set; }
```

The player's money, decoded from the save's encryption.

Read-write.

**Warnings.** Setting it throws `ArgumentOutOfRangeException` above the build's maximum.

### `GameStateView.Location`

```csharp
public MapLocation Location { get; }
```

Where the player is: the map from the saved location, with the player's position. See [`MapLocation`](MapLocation.md).

Read-only.

### `GameStateView.LocationName`

```csharp
public string LocationName { get; }
```

The name of the player's map, or its number when it has none.

Read-only.

### `GameStateView.PendingContinueWarp`

```csharp
public MapLocation? PendingContinueWarp { get; }
```

Where the game puts the player when the save is continued, if a continue-game warp is set; otherwise `null`.

Read-only.

### `GameStateView.PartyCount`

```csharp
public int PartyCount { get; }
```

How many Pokémon the party has, as the game counts it. A damaged save can count more than six;
[`Validate`](#gamestateviewvalidate) reports that, and the party's methods use six slots at most.

Read-only.

### `GameStateView.PartyList`

```csharp
public IReadOnlyList<PokemonRecord> PartyList { get; }
```

Every party Pokémon, decoded, up to six.

Read-only.

### `GameStateView.BoxCount`

```csharp
public int BoxCount { get; }
```

How many boxes the PC has.

Read-only.

### `GameStateView.BoxSlots`

```csharp
public int BoxSlots { get; }
```

How many slots each box has.

Read-only.

### `GameStateView.CurrentBox`

```csharp
public int CurrentBox { get; set; }
```

The box the PC opens on.

Read-write.

**Warnings.** Throws `InvalidOperationException` if the view has no PC storage, and setting it throws
`ArgumentOutOfRangeException` for a box the PC doesn't have.
