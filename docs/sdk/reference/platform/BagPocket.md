# BagPocket

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

A pocket of the player's bag.

## `BagPocket`

```csharp
public enum BagPocket
```

A pocket of the player's bag, as [`GameStateView`](GameStateView.md) and [`BagEntry`](BagEntry.md) read it.

| Value | Number | Meaning |
|---|---|---|
| `Items` | 0 | The items pocket. |
| `KeyItems` | 1 | The key items pocket. |
| `PokeBalls` | 2 | The Poké Balls pocket. |
| `TmHm` | 3 | The TMs and HMs pocket. |
| `Berries` | 4 | The berries pocket. |
