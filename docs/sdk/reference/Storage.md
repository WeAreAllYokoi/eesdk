# Storage.cs

Source: `src/EmeraldExpansion.Sdk/Storage.cs`. Namespace: `EmeraldExpansion.Sdk`.

The PC boxes from C#: reading and editing a stored Pokémon, and depositing, withdrawing, moving and releasing with the
storage screen's rules. Get it from [`ExpansionGame.Storage`](#expansiongamestorage).

### `ExpansionGame.Storage`

```csharp
public GameStorage Storage { get; }
```

The PC boxes. See [`GameStorage`](#gamestorage).

Read-only.

**Warnings.** Getting it checks [`GameStorage.Requirements`](#gamestoragerequirements) and the field boundary, until a
check passes. It throws `InvalidOperationException` naming whatever the build lacks, and `NotSupportedException` if the
field boundary needs the build's API descriptor and there's none.

## `GameStorage`

```csharp
public sealed class GameStorage
```

The PC boxes for mods, with the storage screen's rules:

- Depositing and withdrawing heal the Pokémon while `OW_PC_HEAL` is `GEN_7` or older, and apply its deposit and
  withdraw forms. A Pokémon placed by [`Move`](#gamestoragemoveguestcontext-int-int-int-int) is healed and takes its
  deposit form the same way.
- The party's last Pokémon able to battle, and a Pokémon holding mail, stay in the party.
- A release needs at least three usable Pokémon across the party and boxes, and keeps the last Pokémon that knows a move
  the current map needs. Under `OW_PC_RELEASE_ITEM` `GEN_8` or later, it puts the held item back in the bag.

Records are written back in the game's own format, with their checksums. Every change waits for an idle field, and the
game refuses it while the storage screen is open, because the screen holds its own copies of the Pokémon it shows.

Boxes and positions are numbered from 0. The methods that take a context call the game, so they need the current context
on the game thread: a hook, an event, or field boundary work. They throw `ArgumentNullException` if `context` is null,
and `InvalidOperationException` off the game thread or with a context that isn't the current one. A result the SDK
doesn't know throws `InvalidDataException`.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    // Put the second party Pokémon in box 1, wherever there's room
    var result = game.Storage.Deposit(ctx, partySlot: 1, box: 0);
    if (result != StorageResult.Done)
        mod.Log.Info($"Deposit refused: {result}");
});
```

### `GameStorage.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What storage needs from the build: `ADMG_StorageDeposit`, `ADMG_StorageWithdraw`, `ADMG_StorageMove`,
`ADMG_StorageRelease`, `ADMG_StorageApplyHeldItemForm` and `GetBoxedMonPtr`; the symbol `gPokemonStoragePtr`; and the
constants `TOTAL_BOXES_COUNT`, `IN_BOX_COUNT` and `ADMG_STORAGE_ANY_POSITION`. They're checked when you get
[`ExpansionGame.Storage`](#expansiongamestorage).

Read-only.

### `GameStorage.Boxes`

```csharp
public int Boxes { get; }
```

How many boxes the PC has, the build's `TOTAL_BOXES_COUNT`.

Read-only.

### `GameStorage.PositionsPerBox`

```csharp
public int PositionsPerBox { get; }
```

How many positions each box has, the build's `IN_BOX_COUNT`.

Read-only.

### `GameStorage.Read(int, int)`

```csharp
public PokemonRecord? Read(int box, int position)
```

The Pokémon at a box position, decoded now. It reads memory without calling the game, so it takes no context; read it
on the game thread. While the storage screen is open, the Pokémon the screen is moving isn't in its position.

| Parameter | Type | Meaning |
|---|---|---|
| `box` | `int` | The box. |
| `position` | `int` | The position in the box. |

**Returns:** the Pokémon, a Bad Egg included, or `null` for an empty position.

**Warnings.** Throws `ArgumentOutOfRangeException` for a box or position the PC doesn't have,
`InvalidOperationException` if the game hasn't set up the PC yet, and `NotSupportedException` if the SDK has no Pokémon
codec for the build.

### `GameStorage.Edit(GuestContext, int, int, Action<PokemonRecord>)`

```csharp
public StorageResult Edit(GuestContext context, int box, int position, Action<PokemonRecord> edit)
```

Changes a stored Pokémon. `edit` changes the decoded record with its setters, and the SDK writes it back. If the held
item changed, the Pokémon then takes its held-item form, as the storage screen gives it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `box` | `int` | The box. |
| `position` | `int` | The position in the box. |
| `edit` | `Action<PokemonRecord>` | Changes the record. |

**Returns:** `Done`; `NotIdle`; `Invalid` for a position the PC doesn't have; `Empty`; or `BadEgg` for a record whose
checksum fails or that's a Bad Egg, which isn't edited. With a changed held item, the result is the game's, and can be
`ScreenOpen`. See [`StorageResult`](#storageresult).

**Warnings.** Throws `ArgumentNullException` if `edit` is null. If `edit` throws, nothing is written.

### `GameStorage.Deposit(GuestContext, int, int, int?)`

```csharp
public StorageResult Deposit(GuestContext context, int partySlot, int box, int? position = null)
```

Deposits a party Pokémon into a box. The party closes up behind it, and the game remembers the box and position it went
to, as the PC does.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `partySlot` | `int` | The party slot, from 0. |
| `box` | `int` | The box. |
| `position` | `int?` | The position in the box, or `null` for its first free one. |

**Returns:** `Done`; or `NotIdle`, `ScreenOpen`, `Invalid`, `Empty`, `BadEgg`, `LastAlive`, `HoldsMail`, `BoxFull` or
`Occupied`.

**Default:** `position` is `null`.

### `GameStorage.Withdraw(GuestContext, int, int)`

```csharp
public StorageResult Withdraw(GuestContext context, int box, int position)
```

Withdraws a stored Pokémon into the party's first free slot, after the last Pokémon in it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `box` | `int` | The box. |
| `position` | `int` | The position in the box. |

**Returns:** `Done`; or `NotIdle`, `ScreenOpen`, `Invalid`, `Empty`, `BadEgg` or `PartyFull`.

### `GameStorage.Move(GuestContext, int, int, int, int)`

```csharp
public StorageResult Move(GuestContext context, int fromBox, int fromPosition, int toBox, int toPosition)
```

Moves a stored Pokémon to another position. If a Pokémon is there, the two swap places.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `fromBox` | `int` | The box it's in. |
| `fromPosition` | `int` | Its position. |
| `toBox` | `int` | The box it goes to. |
| `toPosition` | `int` | The position it goes to. |

**Returns:** `Done`, also for a move to the same position, which changes nothing; or `NotIdle`, `ScreenOpen`, `Invalid`
or `Empty`.

### `GameStorage.Release(GuestContext, int, int)`

```csharp
public StorageResult Release(GuestContext context, int box, int position)
```

Releases a stored Pokémon, for good.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `box` | `int` | The box. |
| `position` | `int` | The position in the box. |

**Returns:** `Done`; or `NotIdle`, `ScreenOpen`, `Invalid`, `Empty`, `LastUsable` or `KnowsRequiredMove`.

**Warnings.** A held item goes back to the bag only under `OW_PC_RELEASE_ITEM` `GEN_8` or later. If the bag has no room
for it, it's lost.

## `StorageResult`

```csharp
public enum StorageResult
```

What a storage operation did, the build's `enum ADMG_StorageResult`, plus the SDK's own `NotIdle`. Nothing changes
unless it's `Done`.

| Value | Number | Meaning |
|---|---|---|
| `Done` | 0 | It happened. |
| `Invalid` | 1 | There's no such party slot, box or position. |
| `Empty` | 2 | There's no Pokémon there. |
| `Occupied` | 3 | The deposit's position holds a Pokémon. |
| `BoxFull` | 4 | A deposit to the box's first free position found the box full. |
| `PartyFull` | 5 | A withdrawal found the party full. |
| `LastAlive` | 6 | The party Pokémon to deposit is the last one able to battle. |
| `HoldsMail` | 7 | The party Pokémon to deposit holds mail, which stays with it in the party. |
| `BadEgg` | 8 | The Pokémon is a Bad Egg: its record fails the game's check. Deposit and withdraw each use their own version of the check. |
| `LastUsable` | 9 | A release would leave fewer than three usable Pokémon in the party and boxes. |
| `KnowsRequiredMove` | 10 | The Pokémon to release is the last one that knows a move the map needs: Surf or Dive on any map, or Strength or Rock Smash on the Pokémon League's 1F and 2F maps. |
| `ScreenOpen` | 11 | The storage screen is open. |
| `NotIdle` | 12 | The field isn't idle; the SDK called nothing. |
