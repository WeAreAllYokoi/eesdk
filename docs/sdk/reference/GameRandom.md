# GameRandom.cs

Source: `src/EmeraldExpansion.Sdk/GameRandom.cs`. Namespace: `EmeraldExpansion.Sdk`.

The game's own random number generator, used from a mod, so a mod's random choices stay in step with the game's.

## `GameRandom`

```csharp
public static class GameRandom
```

Helpers for the game's random number generator: build 46's SFC32 generator in `src/random.c`, whose state is
`gRngValue`. For a single draw, call the game's own `Random32`:
`game.Functions.Call(ctx, "Random32").AsUInt32()`.

Both helpers call game functions, so they run on the game thread with the current context. Calling a game function
throws `ArgumentNullException` for a null context, and `InvalidOperationException` off the game thread or with a
context that isn't the current one.

### `GameRandom.WithSeed<T>(ExpansionGame, GuestContext, uint, Func<Func<uint>, T>)`

```csharp
public static T WithSeed<T>(ExpansionGame game, GuestContext ctx, uint seed, Func<Func<uint>, T> draw)
```

Runs `draw` on a stream seeded with `seed`, then puts the game's own generator state back. The same seed gives the
same draws every time, and the game's own stream carries on as if nothing had happened.

The SDK saves `gRngValue`, seeds it with the game's `SeedRng`, runs `draw`, and writes the saved state back, even if
`draw` throws.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `ctx` | `GuestContext` | The game thread's current context. |
| `seed` | `uint` | The seed. |
| `draw` | `Func<Func<uint>, T>` | Gets a function that draws the next 32-bit number (`Random32`), and returns the result. |

**Returns:** what `draw` returns.

**Warnings.** Throws `ArgumentNullException` if `game`, `ctx` or `draw` is null, and `ArgumentException` if the build
has no `gRngValue` symbol. Anything the game calls inside `draw` draws from the seeded stream too.

**Example:**

```csharp
// The same three numbers each time this seed is used
uint[] picks = GameRandom.WithSeed(game, ctx, 1234u, next => new[] { next() % 10, next() % 10, next() % 10 });
```

### `GameRandom.WeightedIndex(ExpansionGame, GuestContext, ReadOnlySpan<byte>)`

```csharp
public static byte WeightedIndex(ExpansionGame game, GuestContext ctx, ReadOnlySpan<byte> weights)
```

Picks an index into `weights`, in proportion to its weight, with the game's `RandomWeightedIndex`. It draws one
number from the game's generator.

The weights are copied onto the game's stack for the call, so don't call this from a wrap before its `next` has run.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `ctx` | `GuestContext` | The game thread's current context. |
| `weights` | `ReadOnlySpan<byte>` | The weights, each 0 to 255; there are 1 to 255 of them. |

**Returns:** the index picked. An index whose weight is 0 is never picked.

**Warnings.** Throws `ArgumentNullException` if `game` or `ctx` is null, and `ArgumentException` for no weights, more
than 255, or all of them 0.
