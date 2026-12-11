# Evolution.cs

Source: `src/EmeraldExpansion.Sdk/Evolution.cs`. Namespace: `EmeraldExpansion.Sdk`.

Evolving the player's Pokémon from C#: asking the game what a Pokémon would evolve into, and running the game's own
evolution scene from the field. Get it from [`ExpansionGame.Evolution`](#expansiongameevolution).

## `EvolutionCheck`

```csharp
public sealed record EvolutionCheck
```

What the game's evolution check says about one Pokémon, as
[`GameEvolution.Check`](#gameevolutioncheckguestcontext-int-evolutiontrigger-uint) returns it.

### `EvolutionCheck(uint, bool)`

```csharp
public EvolutionCheck(uint Target, bool CanStop)
```

Describes a check. The SDK makes these from the game's answer; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Target` | `uint` | The species it would evolve into, or 0. |
| `CanStop` | `bool` | Whether the player could stop the evolution. |

### `EvolutionCheck.Target`

```csharp
public uint Target { get; init; }
```

The species the Pokémon would evolve into now, or 0 if it wouldn't evolve.

Set when the object is created (`init`), read-only after that.

### `EvolutionCheck.CanStop`

```csharp
public bool CanStop { get; init; }
```

Whether the game would let the player stop this evolution with B. It's `false` when [`Target`](#evolutionchecktarget)
is 0.

Set when the object is created (`init`), read-only after that.

## `EvolutionRequest`

```csharp
public sealed class EvolutionRequest
```

A request to evolve a party Pokémon, as [`GameEvolution.Request`](#gameevolutionrequestint-evolutiontrigger-uint-bool)
returns it. The scene's own end decides how it finishes.

### `EvolutionRequest.Slot`

```csharp
public int Slot { get; }
```

The party slot of the Pokémon to evolve.

Read-only.

### `EvolutionRequest.State`

```csharp
public EvolutionRequestState State { get; }
```

Where the request is in its life. See [`EvolutionRequestState`](#evolutionrequeststate-1). You can read it from any
thread.

Read-only.

### `EvolutionRequest.Failure`

```csharp
public Exception? Failure { get; }
```

For a `Faulted` request, what was thrown; otherwise `null`.

Read-only.

### `EvolutionRequest.FromSpecies`

```csharp
public uint FromSpecies { get; }
```

The Pokémon's species before the evolution, read as the request reached the field. It's 0 until then, and stays 0 if
the slot was empty.

Read-only. The SDK sets it.

### `EvolutionRequest.ToSpecies`

```csharp
public uint ToSpecies { get; }
```

The species the scene evolves the Pokémon into, set when the scene starts. It's 0 until then, and if the scene never
starts.

Read-only. The SDK sets it.

### `EvolutionRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. Once the scene runs, only the player can stop it, where the game
allows, and a game reset ends it as `Cancelled`.

**Returns:** `true` if the request was `Queued` and is now `Cancelled`.

## `EvolutionRequestState`

```csharp
public enum EvolutionRequestState
```

Where an evolution request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary. |
| `Active` | 1 | The request has reached the field, and the evolution scene is starting or running. |
| `Completed` | 2 | The Pokémon evolved, and the scene returned to the field. |
| `Cancelled` | 3 | The player stopped the evolution with B, the request was withdrawn while waiting, or a game reset ended it. |
| `Refused` | 4 | Nothing evolved: the slot is empty or an egg, there's no evolution for this trigger now, a battle is on, or, for an item, the item isn't in the bag. |
| `Faulted` | 5 | Something threw while starting the scene or returning from it. See [`Failure`](#evolutionrequestfailure). |
| `Busy` | 6 | Your mod's evolution scene was already running when the request reached the field, so this one never started. Ask again once that one has ended. |

## `EvolutionTrigger`

```csharp
public enum EvolutionTrigger
```

What starts an evolution: which of the species' evolution rows the game considers, the build's `enum EvolutionMode`.

| Value | Number | Meaning |
|---|---|---|
| `LevelUp` | 0 | Level-up rows and their conditions, as after a battle or a Rare Candy (`EVO_MODE_NORMAL`). |
| `Item` | 1 | An evolution item used from the bag (`EVO_MODE_ITEM_USE`). The parameter is the item. |
| `Script` | 2 | A script's `tryspecialevo` (`EVO_MODE_SCRIPT_TRIGGER`). The parameter is the trigger's version. |
| `OverworldSpecial` | 3 | Overworld rows, such as spins and steps (`EVO_MODE_OVERWORLD_SPECIAL`). |

### `ExpansionGame.Evolution`

```csharp
public GameEvolution Evolution { get; }
```

Evolution checks and requests. See [`GameEvolution`](#gameevolution).

Read-only.

**Warnings.** Getting it checks [`GameEvolution.Requirements`](#gameevolutionrequirements) and the field boundary,
until a check passes. It throws `InvalidOperationException` naming whatever the build lacks, and
`NotSupportedException` if the field boundary needs the build's API descriptor and there's none.

## `GameEvolution`

```csharp
public sealed class GameEvolution
```

Evolution for mods, through the game's own evolution code.

[`Check`](#gameevolutioncheckguestcontext-int-evolutiontrigger-uint) asks the game's check
(`GetEvolutionTargetSpecies` with `CHECK_EVO`), which counts mods' evolution methods too, and changes nothing.
[`Request`](#gameevolutionrequestint-evolutiontrigger-uint-bool) evolves a party Pokémon from the field the way the
game's own paths do:

- the row's conditions use up what they consume (`DO_EVO`);
- an evolution item is used up, unless it's a key item;
- the player may stop it only where the game lets them;
- the game's evolution scene runs, and returns to the field through the SDK.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    uint moonStone = (uint)game.Ids.Items["ITEM_MOON_STONE"];
    if (game.Evolution.Check(ctx, 0, EvolutionTrigger.Item, moonStone).Target != 0)
        game.Evolution.Request(0, EvolutionTrigger.Item, moonStone);
});
```

### `GameEvolution.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What evolution needs from the build: the native functions `ADMG_GetEvolutionTarget` and `ADMG_StartEvolution`,
`SetMainCallback2` and `CB2_ReturnToField`, and the symbol `gCB2_AfterEvolution`. They're checked when you get
[`ExpansionGame.Evolution`](#expansiongameevolution).

Read-only.

### `GameEvolution.Check(GuestContext, int, EvolutionTrigger, uint)`

```csharp
public EvolutionCheck Check(GuestContext context, int slot, EvolutionTrigger trigger, uint itemOrParameter = 0)
```

What a party Pokémon would evolve into by a trigger now. Nothing changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `slot` | `int` | The party slot. |
| `trigger` | `EvolutionTrigger` | The trigger to check. |
| `itemOrParameter` | `uint` | For `Item`, the item; for `Script`, the trigger's version. The game's check gets it for the other triggers too. |

**Returns:** the check. Its [`Target`](#evolutionchecktarget) is 0 for a slot outside the party, an empty slot, an egg,
or no evolution now. See [`EvolutionCheck`](#evolutioncheck).

**Default:** `itemOrParameter` is 0.

**Warnings.** Throws `ArgumentOutOfRangeException` for a `trigger` that isn't an `EvolutionTrigger`, and
`InvalidDataException` if the descriptor lacks its `EVO_MODE_*` constant. Calling the game function throws
`ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread or with a context
that isn't the current one. Reading the party throws what
[`ExpansionGame.Party`](ExpansionGame.World.md#expansiongameparty) throws.

### `GameEvolution.Request(int, EvolutionTrigger, uint, bool)`

```csharp
public EvolutionRequest Request(int slot, EvolutionTrigger trigger, uint itemOrParameter = 0, bool allowCancel = true)
```

Evolves a party Pokémon. The request waits for an idle field boundary, checks again, and then starts the game's
evolution scene. When the scene ends, the SDK returns to the field and finishes the request: `Completed` if the
Pokémon is now the target species, `Cancelled` if not.

You can call this from any thread. The field's controls are locked while the scene runs.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The party slot. |
| `trigger` | `EvolutionTrigger` | The trigger to evolve by. |
| `itemOrParameter` | `uint` | For `Item`, the item; for `Script`, the trigger's version. |
| `allowCancel` | `bool` | Whether the player may stop the evolution. The player can stop it only if this is `true` and the game allows it too. |

**Returns:** the request, `Queued`. See [`EvolutionRequest`](#evolutionrequest).

**Default:** `itemOrParameter` is 0, and `allowCancel` is `true`.

**Warnings.** Nothing is checked until the request reaches the field. Then a problem marks it `Refused`; `Busy` if
your mod already has an evolution running; or `Faulted` when something throws there, such as for a `trigger` that
isn't an `EvolutionTrigger`. A fault is blamed on your mod.
