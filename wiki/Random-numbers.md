When your mod makes a random choice that affects the game, such as which item a reward gives or whether an ability
triggers, draw it from the game's own random number generator. Then your choices replay exactly when the game's do: in
link play, where both players' games must stay in step, and in tests that replay a run.
[`GameRandom`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameRandom.md#gamerandom) helps with that.

## Draw a number

From a game callback, call the game's `Random32`:

```csharp
uint roll = game.Functions.Call(ctx, "Random32").AsUInt32();
bool lucky = roll % 100 < 10;
```

This takes the next number of the game's own stream, as the game's code would.

To pick by weights, use [`WeightedIndex`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameRandom.md#gamerandomweightedindexexpansiongame-guestcontext-readonlyspanbyte),
which calls the game's `RandomWeightedIndex`:

```csharp
int pick = GameRandom.WeightedIndex(game, ctx, [60, 30, 10]);   // 0 most often, 2 least
```

## Draw the same numbers every time

[`WithSeed`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameRandom.md#gamerandomwithseedtexpansiongame-guestcontext-uint-funcfuncuint-t) draws from a
stream of your own, seeded as you choose, then puts the game's generator back exactly as it was:

```csharp
uint[] picks = GameRandom.WithSeed(game, ctx, 1234u, next => new[] { next() % 10, next() % 10, next() % 10 });
```

The same seed always gives the same numbers, and the game's own stream carries on as if nothing had been drawn. Use
it for choices that must be the same each time, such as a daily reward seeded by the date. Anything the game itself
draws inside your function comes from your seeded stream too.

## When not to use the game's generator

A choice that only your mod sees, and that never changes game state, such as the colour of an overlay, can use .NET's
own `Random`. Anything that changes what the game does should use the game's.

The game's generator is also what [random generation](Random-generation) draws from, for random species and items by
rules.
