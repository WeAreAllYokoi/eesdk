# Rematches.cs

Source: `src/EmeraldExpansion.Sdk/Rematches.cs`. Namespace: `EmeraldExpansion.Sdk`.

The VS Seeker from C#: what it would find, using it as the player does, its charge, and the rematch signal it leaves.
Get it from [`ExpansionGame.Rematches`](#expansiongamerematches).

### `ExpansionGame.Rematches`

```csharp
public GameRematches Rematches { get; }
```

The VS Seeker. See [`GameRematches`](#gamerematches).

Read-only.

**Warnings.** Getting it checks [`GameRematches.Requirements`](#gamerematchesrequirements), until a check passes, and
throws `InvalidOperationException` naming whatever the build lacks.

## `GameRematches`

```csharp
public sealed class GameRematches
```

The VS Seeker for mods, over the game's own Expansion VS Seeker. It works only when the feature is switched on, with
`game.Config.Configure("I_VS_SEEKER_CHARGING", 1)`, which binds a flag to it. See [GameConfig](GameConfig.md).

How the item works:

- **Charge.** Each step the player walks with the VS Seeker in the bag adds one step of charge, up to
  `VSSEEKER_RECHARGE_STEPS` (100). The item can be used only when the charge is full.
- **Use.** The item looks at the trainers within reach: spawned, and at most 7 tiles left or right and 5 up or down from
  the player. A use that finds someone to fight empties the charge, and trainers ready for a rematch respond and wait
  for the player.
- **Signal.** While trainers are waiting, the item's flag is set. It ends after 100 more steps or when the player
  leaves the map, and the waiting trainers go back to normal.

The methods that call the game need the current context on the game thread: a hook, an event, or field boundary work.
They throw `ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread or with a
context that isn't the current one.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var probe = game.Rematches.Probe(ctx);
    if (probe.Use == VsSeekerUse.NotCharged)
        mod.Log.Info($"VS Seeker needs {probe.StepsRemaining} more steps");
    else if (probe.Use == VsSeekerUse.CanUse)
        game.Rematches.Use();
});
```

### `GameRematches.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the VS Seeker needs from the build: `ADMG_ProbeVsSeeker`, `ADMG_StartVsSeekerUse`, `ADMG_GetVsSeekerResult`,
`GetRematchTrainerIdVSSeeker`, `MapResetTrainerRematches`, `ADMG_GetFeatureBinding` and `FlagGet`; the fields of
`ADMG_VsSeekerProbeRow` and `SaveBlock1`'s `trainerRematchStepCounter` and `trainerRematches`; and the constants
`VSSEEKER_RECHARGE_STEPS`, `OBJECT_EVENT_TEMPLATES_COUNT`, `ADMG_BINDING_I_VS_SEEKER_CHARGING` and the
`ADMG_VSSEEKER_*` results. They're checked when you get [`ExpansionGame.Rematches`](#expansiongamerematches).

Read-only.

### `GameRematches.Enabled(GuestContext)`

```csharp
public bool Enabled(GuestContext context)
```

Whether the VS Seeker is switched on: a flag is bound to `I_VS_SEEKER_CHARGING`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if it's on.

### `GameRematches.Charge(GuestContext)`

```csharp
public int Charge(GuestContext context)
```

The VS Seeker's charge, in steps, from 0 to `VSSEEKER_RECHARGE_STEPS` (full). It's the low byte of the save's
`trainerRematchStepCounter`, read straight from memory: it doesn't call the game or check `context`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the charge.

### `GameRematches.SetCharge(GuestContext, int)`

```csharp
public void SetCharge(GuestContext context, int steps)
```

Sets the charge. The signal's own step count, in the high byte, is kept.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `steps` | `int` | The charge, from 0 to `VSSEEKER_RECHARGE_STEPS`. |

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `ArgumentOutOfRangeException` for a charge
outside that range. It writes memory without calling the game, so it doesn't check the thread.

### `GameRematches.SignalActive(GuestContext)`

```csharp
public bool SignalActive(GuestContext context)
```

Whether trainers are waiting for a rematch: the item's flag is set.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` while the signal lasts; `false` if it's over or the VS Seeker is off.

### `GameRematches.RematchTrainerFor(GuestContext, uint)`

```csharp
public uint RematchTrainerFor(GuestContext context, uint trainer)
```

The team a battle with a trainer would use now, as the item chooses it. For a trainer with a rematch table, it's the
latest team the game's progress allows whose earlier team the player has beaten; that's the trainer itself until the
first rematch is open. For a gym leader, it's their rematch level instead. A Kanto trainer gets the build's own Kanto
rematch choice.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `trainer` | `uint` | The trainer, by its first battle's ID. |

**Returns:** the trainer ID of the team; or 0 when the trainer has no rematch table, is an Elite Four member, isn't one
the game knows, or the VS Seeker is off.

### `GameRematches.EndSignal(GuestContext)`

```csharp
public void EndSignal(GuestContext context)
```

Ends the signal on the current map, as leaving the map does. With the VS Seeker on, it clears the flag, the signal's
step count, the waiting rematches and the waiting trainers' movements. Either way, it runs the build's reset of Kanto's
rematch state for the map.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

### `GameRematches.Probe(GuestContext)`

```csharp
public VsSeekerProbe Probe(GuestContext context)
```

What the VS Seeker would find now, from the same checks as the item. Nothing moves, plays, prints or is saved, and the
random number generator isn't used, so it can't say which trainers would respond.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** what it found. See [`VsSeekerProbe`](#vsseekerprobe).

**Warnings.** Throws `InvalidDataException` if the game answers with a result the SDK doesn't know.

### `GameRematches.Use()`

```csharp
public VsSeekerRequest Use()
```

Uses the VS Seeker at the next idle field boundary, as the registered key item does. The item's own task shows its
response: the emotes, the sound, and the "not charged" or "no trainers" messages. It records the trainers ready for a
rematch.

The item's location rules apply, but the bag doesn't need to hold a VS Seeker.

**Returns:** the request, `Queued`. See [`VsSeekerRequest`](#vsseekerrequest).

**Warnings.** Throws `InvalidDataException` inside the field boundary work, which is blamed on your mod, if the game
answers with a result the SDK doesn't know.

## `VsSeekerProbe`

```csharp
public sealed record VsSeekerProbe
```

What the VS Seeker would find now, as [`GameRematches.Probe`](#gamerematchesprobeguestcontext) returns it.

### `VsSeekerProbe(VsSeekerUse, int, IReadOnlyList<VsSeekerTrainer>)`

```csharp
public VsSeekerProbe(VsSeekerUse Use, int StepsRemaining, IReadOnlyList<VsSeekerTrainer> Trainers)
```

Describes a probe. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Use` | `VsSeekerUse` | The item's decision. |
| `StepsRemaining` | `int` | The steps of charge still missing. |
| `Trainers` | `IReadOnlyList<VsSeekerTrainer>` | The trainers it looked at. |

### `VsSeekerProbe.Use`

```csharp
public VsSeekerUse Use { get; init; }
```

The item's decision, or why it couldn't look. See [`VsSeekerUse`](#vsseekeruse).

Set when the object is created (`init`), read-only after that.

### `VsSeekerProbe.StepsRemaining`

```csharp
public int StepsRemaining { get; init; }
```

The steps of charge still missing when [`Use`](#vsseekerprobeuse) is `NotCharged`; otherwise 0.

Set when the object is created (`init`), read-only after that.

### `VsSeekerProbe.Trainers`

```csharp
public IReadOnlyList<VsSeekerTrainer> Trainers { get; init; }
```

The map's trainer objects the item gathered, in the map's order, near or not. It's empty when the item couldn't look.
See [`VsSeekerTrainer`](#vsseekertrainer).

Set when the object is created (`init`), read-only after that.

## `VsSeekerRequest`

```csharp
public sealed class VsSeekerRequest
```

A VS Seeker use a mod started, as [`GameRematches.Use`](#gamerematchesuse) returns it. It starts at the next idle field
boundary, and the item's own task then runs.

### `VsSeekerRequest.State`

```csharp
public VsSeekerRequestState State { get; }
```

Where the request is. See [`VsSeekerRequestState`](#vsseekerrequeststate-1). You can read it from any thread.

Read-only.

### `VsSeekerRequest.Rejection`

```csharp
public string? Rejection { get; }
```

For a `Rejected` request, why the game wouldn't start the use; otherwise `null`.

| Value | Meaning |
|---|---|
| `UNAVAILABLE` | The VS Seeker is off. |
| `BUSY` | Another use is under way. |
| `FIELD_NOT_IDLE` | The field isn't idle, or there's no free task. |
| `INVALID_LOCATION` | The item can't be used here. |

Read-only.

### `VsSeekerRequest.Finished`

```csharp
public bool Finished { get; }
```

Whether the field is back in the player's hands: the item's messages have closed and the responding trainers' movements
have started. A rejected request is finished at once.

Read-only.

### `VsSeekerRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. A use that has started runs to its end.

**Returns:** `true` if it was `Queued` and is now `Cancelled`.

## `VsSeekerRequestState`

```csharp
public enum VsSeekerRequestState
```

Where a [`VsSeekerRequest`](#vsseekerrequest) is. Once it's past `Running`, it doesn't change again.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for the next idle field boundary. Only a queued request can be cancelled. |
| `Running` | 1 | The item's task has started and hasn't decided yet. |
| `NotCharged` | 2 | The VS Seeker wasn't charged, and the item said so. |
| `NoTrainersInRange` | 3 | There was nobody within reach to fight, and the item said so. |
| `NoResponse` | 4 | The item looked, but no trainer responded. |
| `UnfoughtOnly` | 5 | Nobody was ready for a rematch, but a trainer within reach hasn't been beaten yet. |
| `RematchesFound` | 6 | At least one trainer was ready for a rematch and responded. |
| `Rejected` | 7 | The game wouldn't start the use. See [`Rejection`](#vsseekerrequestrejection). |
| `Failed` | 8 | The item's task couldn't start, or gave no result. |
| `Cancelled` | 9 | Withdrawn while waiting, or dropped by a game reset. |

## `VsSeekerTrainer`

```csharp
public sealed record VsSeekerTrainer
```

One trainer object of the map, as the VS Seeker gathers them.

### `VsSeekerTrainer(uint, uint, uint, bool, bool, uint)`

```csharp
public VsSeekerTrainer(uint LocalId, uint Trainer, uint ObjectEventId, bool Visible, bool Fought, uint RematchTrainer)
```

Describes a trainer object. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `LocalId` | `uint` | The object's local ID. |
| `Trainer` | `uint` | The trainer behind it. |
| `ObjectEventId` | `uint` | The spawned object. |
| `Visible` | `bool` | Whether it's within reach. |
| `Fought` | `bool` | Whether the player has beaten it. |
| `RematchTrainer` | `uint` | The team a battle would use. |

### `VsSeekerTrainer.LocalId`

```csharp
public uint LocalId { get; init; }
```

The object's local ID on the current map.

Set when the object is created (`init`), read-only after that.

### `VsSeekerTrainer.Trainer`

```csharp
public uint Trainer { get; init; }
```

The trainer from the object's script, or `TRAINER_NONE` for an object shown as a trainer without one.

Set when the object is created (`init`), read-only after that.

### `VsSeekerTrainer.ObjectEventId`

```csharp
public uint ObjectEventId { get; init; }
```

The spawned object's index, or `OBJECT_EVENTS_COUNT` when it isn't spawned.

Set when the object is created (`init`), read-only after that.

### `VsSeekerTrainer.Visible`

```csharp
public bool Visible { get; init; }
```

Whether it's within the item's reach: spawned, and at most 7 tiles left or right and 5 up or down from the player.

Set when the object is created (`init`), read-only after that.

### `VsSeekerTrainer.Fought`

```csharp
public bool Fought { get; init; }
```

Whether the player has beaten this trainer. Always `false` for `TRAINER_NONE`.

Set when the object is created (`init`), read-only after that.

### `VsSeekerTrainer.RematchTrainer`

```csharp
public uint RematchTrainer { get; init; }
```

For a trainer the player has beaten, what
[`RematchTrainerFor`](#gamerematchesrematchtrainerforguestcontext-uint) gives; 0 otherwise.

Set when the object is created (`init`), read-only after that.

## `VsSeekerUse`

```csharp
public enum VsSeekerUse
```

The VS Seeker's first decision, or why it couldn't look.

| Value | Number | Meaning |
|---|---|---|
| `NotCharged` | 0 | The charge isn't full. See [`Charge`](#gamerematcheschargeguestcontext). |
| `NoTrainersInRange` | 1 | It's charged, but nobody within reach could be fought: no trainer there is unbeaten or has a rematch team. |
| `CanUse` | 2 | It's charged, and a trainer within reach could be fought. |
| `Unavailable` | 3 | The VS Seeker is off: no flag is bound to `I_VS_SEEKER_CHARGING`. |
| `Busy` | 4 | A use is under way. |
| `Failed` | 5 | It couldn't look: the game has no save blocks or map events yet, the search's memory couldn't be allocated, gathering the map's trainers failed, or the build has `FREE_MATCH_CALL` set. |
