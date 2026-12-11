# BagEntry

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

One bag slot that holds an item, as [`GameStateView.Pocket`](GameStateView.md#gamestateviewpocketbagpocket) reads it.

## `BagEntry`

```csharp
public readonly record struct BagEntry
```

One bag slot that holds an item.

### `BagEntry(BagPocket, int, int, int)`

```csharp
public BagEntry(BagPocket Pocket, int Slot, int Item, int Quantity)
```

Describes a slot.

| Parameter | Type | Meaning |
|---|---|---|
| `Pocket` | `BagPocket` | The pocket. |
| `Slot` | `int` | The slot. |
| `Item` | `int` | The item. |
| `Quantity` | `int` | How many. |

### `BagEntry.Pocket`

```csharp
public BagPocket Pocket { get; init; }
```

The pocket. See [`BagPocket`](BagPocket.md).

Set when the object is created (`init`), read-only after that.

### `BagEntry.Slot`

```csharp
public int Slot { get; init; }
```

The slot in the pocket, from 0.

Set when the object is created (`init`), read-only after that.

### `BagEntry.Item`

```csharp
public int Item { get; init; }
```

The item.

Set when the object is created (`init`), read-only after that.

### `BagEntry.Quantity`

```csharp
public int Quantity { get; init; }
```

How many the slot holds, decoded.

Set when the object is created (`init`), read-only after that.
