# Party.cs

Source: `src/EmeraldExpansion.Sdk/World/Party.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

The game's battle parties: the player's party ([`ExpansionGame.Party`](../ExpansionGame.World.md#expansiongameparty))
and the opponent's ([`ExpansionGame.EnemyParty`](../ExpansionGame.World.md#expansiongameenemyparty)), read and edited
where the game keeps them.

## `Party`

```csharp
public sealed class Party : IReadOnlyList<PartyMon>
```

One of the game's battle parties, `gParties[trainer]`, with its count, `gPartiesCount[trainer]`. The player's live
party is `B_TRAINER_PLAYER`. The opponent's is `B_TRAINER_OPPONENT_A`: the first opposing trainer's party, which also
holds the wild Pokémon in a wild battle. In a battle against two trainers, the second one's party is
`B_TRAINER_OPPONENT_B`, which the SDK doesn't expose.

Each read decodes the Pokémon as they are at that moment, into a [`PartyMon`](PartyMon.md#partymon) copy. The SDK
decodes them with the `ADMG101.GameState` codec and the build's state layout, the same codec the save editor uses.

**Warnings.** The SDK checks, the first time you get a party, that the build's `gParties` and `gPartiesCount` are the
shape it expects (`[MAX_BATTLE_TRAINERS][PARTY_SIZE]` and `[MAX_BATTLE_TRAINERS]` of `u8`), and that the codec reads
`struct Pokemon` at the build's own offsets. A mismatch throws, `InvalidDataException` for the shape and
`InvalidOperationException` for the codec, so a party is never decoded from the wrong bytes.

**Example:**

```csharp
foreach (var mon in game.Party)
    mod.Log.Info($"{mon.Nickname}: {game.Species[mon.Species].Name} Lv{mon.Level}, {mon.Hp}/{mon.MaxHp} HP");
```

### `Party.Name`

```csharp
public string Name { get; }
```

Which party it is, for messages: `gParties[B_TRAINER_PLAYER]` or `gParties[B_TRAINER_OPPONENT_A]`.

Read-only.

### `Party.Trainer`

```csharp
public int Trainer { get; }
```

The party's index in `gParties`, an `enum BattleTrainer` value.

Read-only.

### `Party.Address`

```csharp
public uint Address { get; }
```

Where the party's first Pokémon is. The parties don't move.

Read-only.

### `Party.CountAddress`

```csharp
public uint CountAddress { get; }
```

Where the party's count, a byte of `gPartiesCount`, is.

Read-only.

### `Party.Capacity`

```csharp
public int Capacity { get; }
```

How many Pokémon a party holds (`PARTY_SIZE`).

Read-only.

### `Party.Count`

```csharp
public int Count { get; }
```

How many Pokémon the party has: the count the game last set, at most [`Capacity`](#partycapacity). The game sets it
whenever it changes the party, for example through `CalculatePlayerPartyCount` and `CalculateEnemyPartyCount`, in
battle setup, when it gives the player a Pokémon, loads the save, or finishes a trade. While it's in the middle of a
change, the count can lag behind the party. Outside a battle, the opponent's party holds whatever the game last put
there.

Read-only.

### `Party[int]`

```csharp
public PartyMon this[int slot] { get; }
```

The Pokémon in a slot, decoded now.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to `Count` − 1. |

Read-only.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot at or past `Count`, and the exceptions of
[`Read`](#partyreadint).

### `Party.AddressOf(int)`

```csharp
public uint AddressOf(int slot)
```

Where a slot's record is, for any of the `Capacity` slots, counted or not.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to `Capacity` − 1. |

**Returns:** the record's address.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot a party doesn't have.

### `Party.Read(int)`

```csharp
public PartyMon Read(int slot)
```

The record in any of the `Capacity` slots, decoded now, whatever `Count` says. An empty slot reads as a Pokémon whose
[`HasSpecies`](PartyMon.md#partymonhasspecies) is `false`.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to `Capacity` − 1. |

**Returns:** the Pokémon, as a copy.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot a party doesn't have, `NotSupportedException` if the
SDK has no state layout, and so no Pokémon codec, for the build, and `InvalidOperationException` if the record isn't
in RAM.

### `Party.Edit(int, Action<PokemonRecord>)`

```csharp
public PartyMon Edit(int slot, Action<PokemonRecord> edit)
```

Changes the Pokémon in a slot. It decodes the record, lets `edit` change it with the `PokemonRecord` setters, such as
the nickname, held item, moves, friendship, experience and `Heal`, and then writes it back. The record is encoded as
the game stores it, with a new checksum. A build that saves natively, such as build 46, keeps the record's secure part
unencrypted, so nothing is encrypted; on a build that saves to flash, the secure part is encrypted again too.

Stats aren't recalculated. When the change affects them, call the game's `CalculateMonStats` afterwards.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to `Capacity` − 1. |
| `edit` | `Action<PokemonRecord>` | Changes the decoded record. |

**Returns:** the Pokémon as it's now stored, read again.

**Warnings.** Edit at a safe point, such as
[`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext) work, not
in the middle of a game routine that holds the record: the routine would carry on with the old one.

Throws `ArgumentNullException` if `edit` is null, and the exceptions of [`Read`](#partyreadint). Throws
`InvalidOperationException` if the slot holds no Pokémon, or its record fails its checksum (a Bad Egg). Nothing is
written then. If `edit` throws, nothing is written either, and the exception comes through.

**Example:**

```csharp
game.RunAtFieldBoundary(_ => game.Party.Edit(0, mon =>
{
    mon.Heal();
    mon.Friendship = 255;
}));
```

### `Party.GetEnumerator()`

```csharp
public IEnumerator<PartyMon> GetEnumerator()
```

Goes through the counted Pokémon, slots 0 to `Count` − 1, decoding each as it comes. `Count` is read once, when the
enumeration starts.

**Returns:** the enumerator.

### `Party.ToString()`

```csharp
public override string ToString()
```

The party, for logs.

**Returns:** `<name>: <count> Pokémon`.
