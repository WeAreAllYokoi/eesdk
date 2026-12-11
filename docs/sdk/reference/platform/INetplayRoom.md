# INetplayRoom

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Netplay`.

Online rooms for games played in input lockstep, such as Mario Kart: Super Circuit races. A plugin gets one from
[`IPluginContext.Netplay`](IPluginContext.md#iplugincontextnetplay).

## `INetplayRoom`

```csharp
public interface INetplayRoom
```

Online rooms for a game, through the player's launcher: up to 8 players, matched by game, build, mods and the game's mode and settings, playing rounds in input lockstep. Every PC runs the whole round from every seat's input, so a game that uses this must run the same from the same inputs.

A round: when the room's phase becomes `Round`, the game sets the round up from the state (the roster, `Seed` for its random numbers, `Drawn`) and calls [`BeginRound`](#inetplayroombeginround) on the frame before the round's first frame. From then on the host holds each frame until every seat's input for it has arrived, and during the frame [`TryGetInputs`](#inetplayroomtrygetinputsspanbyte) gives them; this PC's own input is its keypad, read at the start of each frame and applied `InputDelay` frames later on every PC alike. [`EndRound`](#inetplayroomendround) ends it.

Calls and events are on the game thread. Requests are sent at the end of the frame; their effect arrives as a later [`Changed`](#inetplayroomchanged).

### `INetplayRoom.Find(string, string, int, int)`

```csharp
void Find(string mode, string settings, int capacity, int inputBytes)
```

Joins an open public room for this game, mode and settings, or opens one.

| Parameter | Type | Meaning |
|---|---|---|
| `mode` | `string` | The game's own name for what is played; only rooms with the same mode match. |
| `settings` | `string` | The game's own settings string; only rooms with the same settings match. |
| `capacity` | `int` | Most seats in a round, 2 to 8; the room uses 4 when it's outside that. |
| `inputBytes` | `int` | Bytes of input per seat per frame, 1 to 8; the room uses 2 when it's outside that. |

### `INetplayRoom.OpenPrivate(string, string, int, int)`

```csharp
void OpenPrivate(string mode, string settings, int capacity, int inputBytes)
```

Opens a room for the player's lobby; only its members can join. The player must lead the lobby.

| Parameter | Type | Meaning |
|---|---|---|
| `mode` | `string` | The game's own name for what is played; only rooms with the same mode match. |
| `settings` | `string` | The game's own settings string; only rooms with the same settings match. |
| `capacity` | `int` | Most seats in a round, 2 to 8; the room uses 4 when it's outside that. |
| `inputBytes` | `int` | Bytes of input per seat per frame, 1 to 8; the room uses 2 when it's outside that. |

### `INetplayRoom.Start()`

```csharp
void Start()
```

Starts a private room's countdown. Only its owner can.

### `INetplayRoom.Pick(int)`

```csharp
void Pick(int pick)
```

This player's pick for the next round (0-65535: a cup, a course, whatever the game numbers).

| Parameter | Type | Meaning |
|---|---|---|
| `pick` | `int` | The game's number for the choice, 0 to 65535. |

### `INetplayRoom.SetChoice(int)`

```csharp
void SetChoice(int choice)
```

This player's own choice for the coming rounds (0-65535: a racer, a team, whatever the game numbers). The room copies
every member's latest choice into the roster when a round starts, as `NetplaySeat.Choice`, so every PC sets the round up
with the same choices. A choice made during a round applies from the next one.

| Parameter | Type | Meaning |
|---|---|---|
| `choice` | `int` | The game's number for the choice, 0 to 65535. |

### `INetplayRoom.Leave()`

```csharp
void Leave()
```

Leaves the room. In a round, the others play this seat from the next frame they haven't got.

### `INetplayRoom.BeginRound()`

```csharp
void BeginRound()
```

The round starts with the next frame: from then on each frame waits for every seat's input. Call it once per round, in `Round`, on the frame before the round's first.

### `INetplayRoom.TryGetInputs(Span<byte>)`

```csharp
bool TryGetInputs(Span<byte> inputs)
```

Every seat's input for the frame now running, `Seats × InputBytes` bytes in seat order (a seat that left gives zeros). False outside a round.

| Parameter | Type | Meaning |
|---|---|---|
| `inputs` | `Span<byte>` | Where to write the inputs: at least `Seats × InputBytes` bytes, or it throws `ArgumentException`. |

**Returns:** `false` outside a round, and `inputs` is left as it was.

### `INetplayRoom.IsPlaying(int)`

```csharp
bool IsPlaying(int seat)
```

Whether `seat` is still playing the frame now running.

| Parameter | Type | Meaning |
|---|---|---|
| `seat` | `int` | The seat's number, from 0. |

**Returns:** `false` for a seat that has left, a seat outside the round, and outside a round.

### `INetplayRoom.ReportHash(ulong)`

```csharp
void ReportHash(ulong hash)
```

A hash of the game's state after the frame now running, for the room to compare across PCs. Report one every 60 round frames or so; more often costs bandwidth, less often finds a difference later.

| Parameter | Type | Meaning |
|---|---|---|
| `hash` | `ulong` | The game's hash of its own state; the room only compares it. |

### `INetplayRoom.EndRound()`

```csharp
void EndRound()
```

This PC finished the round (the race ended). The room ends the round once every seat has.

### `INetplayRoom.IsAvailable`

```csharp
bool IsAvailable { get; }
```

Whether the game was started for rooms and its launcher is still there; when false, every request is ignored.

Read-only.

### `INetplayRoom.State`

```csharp
NetplayState State { get; }
```

The room now.

Read-only.

### `INetplayRoom.RoundFrame`

```csharp
long RoundFrame { get; }
```

The round frame now running, from 0; -1 outside a round. A round also ends here when the room moves on from it (every seat finished, or it ran out of time), and [`Changed`](#inetplayroomchanged) then brings the room's next phase.

Read-only.

### `INetplayRoom.Changed`

```csharp
event Action<NetplayState>? Changed
```

Raised at a frame boundary when the room changes.

### `INetplayRoom.SeatLeft`

```csharp
event Action<int, long>? SeatLeft
```

Raised at a frame boundary when a seat leaves during a round: it played up to and including `afterFrame` (round frames, from 0; -1 when it played none), and from the next frame the game plays it itself.

### `INetplayRoom.Desynced`

```csharp
event Action<long>? Desynced
```

Raised at a frame boundary when the room finds two PCs' state hashes differ ([`ReportHash`](#inetplayroomreporthashulong)): the round is no longer the same on every PC. The argument is the round frame the hashes are for.
