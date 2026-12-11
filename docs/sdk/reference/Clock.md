# Clock.cs

Source: `src/EmeraldExpansion.Sdk/Clock.cs`. Namespace: `EmeraldExpansion.Sdk`.

The game's in-game clock: how fast it runs, and reading and changing the date and time. Get it from
[`ExpansionGame.Clock`](#expansiongameclock).

### `ExpansionGame.Clock`

```csharp
public GameClock Clock { get; }
```

The in-game clock's rate and calendar controls. See [`GameClock`](#gameclock).

Read-only.

**Warnings.** Getting it checks [`GameClock.Requirements`](#gameclockrequirements), until a check passes. It throws
`InvalidOperationException` naming what the build lacks, and `NotSupportedException` if the build's
`ADMG_CLOCK_RATE_DISPATCH_VERSION` isn't 1.

## `GameClock`

```csharp
public sealed class GameClock
```

Controls the game's in-game clock, Emerald Expansion's fake real-time clock (`src/fake_rtc.c`).

The clock is active only while the `OW_USE_FAKE_RTC` option is on and the game's clock state is attached
([`IsActive`](#gameclockisactiveguestcontext)). Then, each second of play time, the game advances it by
[`SecondsPerTick`](#gameclocksecondspertickguestcontext) seconds, unless the flag that `OW_FLAG_PAUSE_TIME` is bound to
is set. Turn the clock on with [`GameConfig`](GameConfig.md#gameconfig) (`OW_USE_FAKE_RTC`); selecting a rate here
doesn't.

The rate is chosen while mods load, by [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) as configuration options are. Changes
to the time run straight away, on the game thread, and need an active clock.

**Example:**

```csharp
// While the mod loads: the clock runs on, one game minute per second of play
game.Config.ConfigureNamed("OW_USE_FAKE_RTC", "TRUE");
game.Clock.ConfigureRate(60);

// Later, from a hook or field boundary work
game.RunAtFieldBoundary(ctx => game.Clock.ForwardTo(ctx, 20, 0, 0));  // to 8 p.m.
```

### `GameClock.MaximumSecondsPerTick`

```csharp
public const uint MaximumSecondsPerTick = 86400
```

The largest rate, one game day per tick. The smallest is 1.

Read-only.

### `GameClock.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the clock controls need from the build: `FakeRtc_GetSecondsRatio`, `FakeRtc_IsActive`,
`FakeRtc_TryManuallySetTime`, `FakeRtc_TryAdvanceTimeBy` and `FakeRtc_TryForwardTimeTo`, and
`ADMG_CLOCK_RATE_DISPATCH_VERSION`, which says the build really reads its rate through the replaceable getter.

Read-only.

### `GameClock.ReadRequirements`

```csharp
public static Requirements ReadRequirements { get; }
```

What reading the calendar needs: `FakeRtc_GetCurrentTime`, and the byte-sized `year`, `month`, `day`, `hour`,
`minute` and `second` of `struct SiiRtcInfo`. [`GetTime`](#gameclockgettimeguestcontext) checks them separately from
[`Requirements`](#gameclockrequirements).

Read-only.

### `GameClock.ConfigureRate(uint)`

```csharp
public void ConfigureRate(uint secondsPerTick)
```

Selects how many game seconds the clock advances each tick. Call it while your mod loads. When several mods select a
rate, the mod higher in the load order wins, and the conflict is reported in [`Conflicts`](#gameclockconflicts). Without
a selection, the game's own rate, from `OW_ALTERED_TIME_RATIO`, stays.

Selecting a rate doesn't turn the clock on.

| Parameter | Type | Meaning |
|---|---|---|
| `secondsPerTick` | `uint` | Game seconds per tick, 1 to 86400. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a rate outside 1 to 86400, and `InvalidOperationException`
once mods have finished loading.

### `GameClock.SecondsPerTick(GuestContext)`

```csharp
public uint SecondsPerTick(GuestContext context)
```

The rate the game uses now, with the winning selection applied.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** game seconds per tick.

**Warnings.** Throws `ArgumentOutOfRangeException` if the game reports a rate outside 1 to 86400.

### `GameClock.IsActive(GuestContext)`

```csharp
public bool IsActive(GuestContext context)
```

Whether the clock is running: the `OW_USE_FAKE_RTC` option is on, and the game's clock state is attached.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if the clock is active.

### `GameClock.GetTime(GuestContext)`

```csharp
public DateTime GetTime(GuestContext context)
```

The in-game date and time, read without advancing the clock. The year is 2000 plus the clock's year byte. No time
zone applies: it's the game's own calendar.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the date and time.

**Warnings.** Throws `InvalidOperationException` if the build lacks [`ReadRequirements`](#gameclockreadrequirements),
the clock isn't active, or the clock state can't be read. Throws `InvalidDataException` if the state isn't fully
readable, a field isn't an unsigned byte, or it holds an invalid date or time.

### `GameClock.SetTime(GuestContext, DateTime)`

```csharp
public void SetTime(GuestContext context, DateTime value)
```

Sets the in-game date and time, through `FakeRtc_TryManuallySetTime`. Parts of a second are dropped.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `value` | `DateTime` | The new date and time, from January 1, 2000 to December 31, 2255. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a year outside 2000 to 2255. Throws `InvalidOperationException`
if the clock isn't active, or the game rejects the change; the time is then unchanged.

### `GameClock.AdvanceSeconds(GuestContext, uint)`

```csharp
public void AdvanceSeconds(GuestContext context, uint seconds)
```

Advances the clock by up to one game day, through `FakeRtc_TryAdvanceTimeBy`. It doesn't touch the pause flag.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `seconds` | `uint` | How far, 0 to 86400 seconds. |

**Warnings.** Throws `ArgumentOutOfRangeException` for more than 86400 seconds. Throws `InvalidOperationException` if
the clock isn't active, or the game rejects the change, such as one that would go past 2255; the time is then
unchanged.

### `GameClock.ForwardTo(GuestContext, uint, uint, uint)`

```csharp
public void ForwardTo(GuestContext context, uint hour, uint minute, uint second)
```

Advances the clock to the next time of day that matches, through `FakeRtc_TryForwardTimeTo`. If the clock already
shows that time, it stays. It doesn't touch the pause flag.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `hour` | `uint` | 0 to 23. |
| `minute` | `uint` | 0 to 59. |
| `second` | `uint` | 0 to 59. |

**Warnings.** Throws `ArgumentOutOfRangeException` for a value out of range. Throws `InvalidOperationException` if the
clock isn't active, or the game rejects the change; the time is then unchanged.

### `GameClock.Conflicts`

```csharp
public static IReadOnlyList<ModKeyConflict> Conflicts { get; }
```

Rate selections that two or more mods make, and which one is used.

Read-only.
