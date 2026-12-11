# AddedIds

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

The items and moves a running game has beyond the build's names, for a [`PokemonRecord`](PokemonRecord.md).

## `AddedIds`

```csharp
public sealed record AddedIds
```

IDs a running game has beyond the build's name tables: the items and moves mods added. A record decoded with them
accepts them in [`HeldItem`](PokemonRecord.md#pokemonrecordhelditem) and
[`SetMove`](PokemonRecord.md#pokemonrecordsetmoveint-int-int). Once the content is composed, the SDK passes them when it
reads the party, PC storage, a Pokémon it creates, and a fusion's partner. The records of
[`game.State`](GameStateView.md) are decoded without them, so those still refuse the items and moves mods added.

### `AddedIds(IReadOnlySet<int>, IReadOnlySet<int>)`

```csharp
public AddedIds(IReadOnlySet<int> Items, IReadOnlySet<int> Moves)
```

Describes the added IDs.

| Parameter | Type | Meaning |
|---|---|---|
| `Items` | `IReadOnlySet<int>` | The items mods added. |
| `Moves` | `IReadOnlySet<int>` | The moves mods added. |

### `AddedIds.None`

```csharp
public static AddedIds None { get; }
```

No added IDs: only the build's own items and moves.

Read-only.

### `AddedIds.Items`

```csharp
public IReadOnlySet<int> Items { get; init; }
```

The items mods added.

Set when the object is created (`init`), read-only after that.

### `AddedIds.Moves`

```csharp
public IReadOnlySet<int> Moves { get; init; }
```

The moves mods added.

Set when the object is created (`init`), read-only after that.
