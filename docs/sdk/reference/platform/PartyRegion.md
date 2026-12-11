# PartyRegion

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

Where the party is, for a [`GameStateView`](GameStateView.md).

## `PartyRegion`

```csharp
public sealed record PartyRegion
```

Where the party is: inside SaveBlock1 in a save file, or in the game's party arrays in the running game.

### `PartyRegion(IStateMemory, int, int)`

```csharp
public PartyRegion(IStateMemory Memory, int PartyOffset, int CountOffset)
```

Describes where the party is.

| Parameter | Type | Meaning |
|---|---|---|
| `Memory` | `IStateMemory` | The memory that holds it. |
| `PartyOffset` | `int` | The offset of the first party record. |
| `CountOffset` | `int` | The offset of the party's count. |

### `PartyRegion.Memory`

```csharp
public IStateMemory Memory { get; init; }
```

The memory that holds the party. See [`IStateMemory`](IStateMemory.md).

Set when the object is created (`init`), read-only after that.

### `PartyRegion.PartyOffset`

```csharp
public int PartyOffset { get; init; }
```

The offset in [`Memory`](#partyregionmemory) of the first party record.

Set when the object is created (`init`), read-only after that.

### `PartyRegion.CountOffset`

```csharp
public int CountOffset { get; init; }
```

The offset in [`Memory`](#partyregionmemory) of the byte that counts the party.

Set when the object is created (`init`), read-only after that.
