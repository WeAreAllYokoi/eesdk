# IStateMemory

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

A region of game state that [`GameStateView`](GameStateView.md) reads and writes.

## `IStateMemory`

```csharp
public interface IStateMemory
```

A region of game state: a decoded save block, offline, or a live block of the game's memory, in the host. Offsets count
from the region's start. Extension methods in the same namespace read and write `U8`, `U16`, `U32` and bytes through
it.

### `IStateMemory.Read(int, Span<byte>)`

```csharp
void Read(int offset, Span<byte> destination)
```

Reads bytes from the region.

| Parameter | Type | Meaning |
|---|---|---|
| `offset` | `int` | Where to start, from the region's start. |
| `destination` | `Span<byte>` | Where the bytes go: as many as it holds. |

### `IStateMemory.Write(int, ReadOnlySpan<byte>)`

```csharp
void Write(int offset, ReadOnlySpan<byte> source)
```

Writes bytes to the region. The SDK's live view throws `NotSupportedException`.

| Parameter | Type | Meaning |
|---|---|---|
| `offset` | `int` | Where to start, from the region's start. |
| `source` | `ReadOnlySpan<byte>` | The bytes. |
