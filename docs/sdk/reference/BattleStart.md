# BattleStart.cs

Source: `src/EmeraldExpansion.Sdk/BattleStart.cs`. Namespace: `EmeraldExpansion.Sdk`.

Conditions a battle starts with, set from a mod: field conditions, and stat stages for battlers as they come in.

## `BattleStart`

```csharp
public static class BattleStart
```

Conditions a battle starts with. Field conditions go through the game's own `SetStartingStatus`, the function the
`setstartingstatus` script command and a trainer's `startingStatus` use. Stat stages are set when a battler first
comes in: at the start of the battle, or as it switches in; see
[`StatStages`](#battlestartstatstagesexpansiongame-funcint-ireadonlydictionarybattlestat-int).

**Example:**

```csharp
// Before a scripted battle, from field boundary work
game.RunAtFieldBoundary(ctx => BattleStart.QueueStartingStatus(game, ctx, ["STARTING_STATUS_WEATHER_RAIN", "trickRoomTemporary"]));
```

### `BattleStart.QueueStartingStatus(ExpansionGame, GuestContext, string)`

```csharp
public static void QueueStartingStatus(ExpansionGame game, GuestContext ctx, string status)
```

Starts the next battle with a field condition, by calling `SetStartingStatus` as the `setstartingstatus` script
command does before a battle. The game keeps the condition in `gStartingStatuses` and applies it when the battle
starts.

`status` names one of `enum StartingStatus`, either as its constant (`STARTING_STATUS_WEATHER_RAIN`) or as its member
of `struct StartingStatuses` (`weatherRain`). They cover terrains, rooms, Tailwind, the pledge effects, hazards and
weather. Most come as a permanent condition and as a temporary one (`...Temporary`), which lasts as long as the
condition normally does, such as five turns for a terrain. The values
are the order of the struct's members, which upstream declares from the same list as the enum, so the SDK reads them
from the running build's descriptor.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The game. |
| `ctx` | `GuestContext` | The game thread's current context. |
| `status` | `string` | The condition's constant or member name. |

**Warnings.** Throws `ArgumentNullException` if `game`, `ctx` or `status` is null, and `KeyNotFoundException` if the
build has no such starting status.

### `BattleStart.QueueStartingStatus(ExpansionGame, GuestContext, IEnumerable<string>)`

```csharp
public static void QueueStartingStatus(ExpansionGame game, GuestContext ctx, IEnumerable<string> statuses)
```

Starts the next battle with each of several field conditions, as the other overload does for one. Every name is
looked up before any is queued, so an unknown name queues nothing.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The game. |
| `ctx` | `GuestContext` | The game thread's current context. |
| `statuses` | `IEnumerable<string>` | The conditions' constants or member names. |

**Warnings.** Throws `ArgumentNullException` if `statuses` is null, and `KeyNotFoundException` if the build has no
such starting status. `game` and `ctx` aren't checked up front: a null `game` throws only when `statuses` isn't empty,
and a null `ctx` fails when the game function is called.

### `BattleStart.StartingStatusValue(ExpansionGame, string)`

```csharp
public static uint StartingStatusValue(ExpansionGame game, string status)
```

The `enum StartingStatus` value of a condition: the index of its member among `struct StartingStatuses`'s members.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The game. |
| `status` | `string` | The condition's constant (`STARTING_STATUS_WEATHER_RAIN`) or member name (`weatherRain`). |

**Returns:** the value.

**Warnings.** Throws `ArgumentNullException` if `game` or `status` is null, and `KeyNotFoundException` if the build has
no such starting status; the message lists the ones it has.

### `BattleStart.StatStages(ExpansionGame, Func<int, IReadOnlyDictionary<BattleStat, int>?>)`

```csharp
public static void StatStages(ExpansionGame game, Func<int, IReadOnlyDictionary<BattleStat, int>?> stages)
```

Gives battlers stat stages when they come in during a battle: the Pokémon sent out at the start, and each one that
switches in later.

- The Pokémon sent out at the start get them as `TryDoEventsBeforeFirstTurn` first runs: after the battle intro has
  set their stages, and before any effect of their coming in, such as Intimidate or a hazard, applies.
- A Pokémon that switches in later (`Cmd_switchindataupdate`: a switch, or a replacement for a fainted Pokémon) gets them
  after `SwitchInClearSetData` has cleared its stages.

Each battler slot, 0 to 3, gets its stages once per battle: the first time `stages` returns a dictionary for it. A
slot for which it returns `null` is left alone, and asked again at its next switch-in. The record of which slots got
stages is cleared when [`GameEvents.BattleEnded`](Events/GameEvents.md#gameeventsbattleended) is raised. That event
isn't raised for every battle end, link battles among them, and after such a battle the slots that got stages get
none in the next battle.

The stages replace whatever the battler came in with, including stages passed on by Baton Pass.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The game. |
| `stages` | `Func<int, IReadOnlyDictionary<BattleStat, int>?>` | Given a battler, 0 to 3, returns its stages by [`BattleStat`](Behaviours/BattlerState.md#battlestat), 0 to 12 with 6 neutral, or `null`. |

**When it fires:** `stages` runs on the game thread: inside `TryDoEventsBeforeFirstTurn` for each battler of the battle
(`gBattlersCount`), and inside `SwitchInClearSetData` each time a battler switches in, until it has given that battler
its stages.

**Warnings.** Throws `ArgumentNullException` if `game` or `stages` is null. Subscribing to `BattleEnded` checks
[`Capabilities.EventsBattle`](Capabilities.md#capabilitieseventsbattle) and throws if the build lacks it, and wrapping
throws `ArgumentException` if the build has no `TryDoEventsBeforeFirstTurn` or `SwitchInClearSetData`, or no
`gBattlersCount`. A stage
outside 0 to 12 throws `ArgumentOutOfRangeException` inside the hook, as does anything `stages` throws, and a hook that
throws stops the game.

**Example:**

```csharp
// A Pokémon the opponent switches into slot 1 during the battle comes in at +2 Speed
BattleStart.StatStages(game, battler => battler == 1
    ? new Dictionary<BattleStat, int> { [BattleStat.Speed] = 8 }
    : null);
```
