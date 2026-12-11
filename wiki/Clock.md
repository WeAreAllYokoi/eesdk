Emerald Expansion keeps an in-game date and time that drives the time of day, daily events, berry growth and
time-based encounters. With its fake real-time clock on, the clock runs on play time, at a rate you choose. A mod
controls it through [`game.Clock`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclock).

## Turn the clock on and set its pace

The fake clock runs only while the `OW_USE_FAKE_RTC` option is on. Turn it on, and choose how many game seconds pass for
each second of play, while your mod loads:

```csharp
game.Config.ConfigureNamed("OW_USE_FAKE_RTC", "TRUE");
game.Clock.ConfigureRate(60);   // one game minute per second of play
```

Choosing a rate doesn't turn the clock on; the option does. Without a rate of yours, the game's own rate, from
`OW_ALTERED_TIME_RATIO`, stays. When several mods choose a rate, the mod higher in the [load order](Load-order) wins; the clash is listed in
[`Conflicts`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclockconflicts).

To stop time while something happens, bind `OW_FLAG_PAUSE_TIME` and set its flag; see
[feature bindings](Feature-bindings).

## Read and change the time

From a game callback, such as field-boundary work:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    mod.Log.Info($"It's {game.Clock.GetTime(ctx)}.");
    game.Clock.ForwardTo(ctx, 20, 0, 0);   // on to 8 p.m.
});
```

- [`GetTime`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclockgettimeguestcontext) reads the date and time.
- [`ForwardTo`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclockforwardtoguestcontext-uint-uint-uint) moves on to the next time of day
  that matches. If it's already that time, nothing changes.
- [`AdvanceSeconds`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclockadvancesecondsguestcontext-uint) moves on by up to a day's worth of seconds,
  86,400.
- [`SetTime`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclocksettimeguestcontext-datetime) sets any date from 2000 to 2255.

Each goes through the game's own clock functions, so the game sees the change as it would its own. They need the clock
to be on: [`IsActive`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Clock.md#gameclockisactiveguestcontext) says whether it is. A change the game
refuses throws, and the time is unchanged.

See [time encounters](Time-encounters) for wild Pokémon that depend on the time.
