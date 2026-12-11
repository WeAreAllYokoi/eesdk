# TrainerScripts.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/TrainerScripts.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Changing the steps that trainer battles run. Get it from
[`ExpansionGame.TrainerScripts`](../ExpansionGame.Scripts.md#expansiongametrainerscripts).
[Trainer battles](https://github.com/WeAreAllYokoi/eesdk/wiki/Trainer-battles) shows it in use.

## `GameTrainerScripts`

```csharp
public sealed class GameTrainerScripts
```

Changes which steps trainer battles run. It's ADMG's take on upstream's dynamic trainer scripting
(`docs/tutorials/how_to_dynamic_trainer_script.md`), whose customisation point is the C builders in `battle_setup.c`.

Composers run on the game thread, once for each trainer battle the game's builders accept. That's after the game has
built the battle's steps, and before they move onto the script context, inside the game's
`ADMG_ComposeTrainerBattleScript`. A battle the builder already refused (a trainer that doesn't resolve, a defeated
flag that can't be read, a step that was dropped, or no steps at all) never reaches the composers or
[`Composed`](#gametrainerscriptscomposed). Composers run up the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order):
the composer of the mod highest in it runs last, and sees the others' changes. Of one mod's composers, the one added
first runs last. To write the battles themselves, use
[`ScriptBuilder.TrainerBattle`](ScriptBuilder.md#scriptbuildertrainerbattletrainerbattle).

**Warnings.** A battle is refused natively, so the script releases the field and ends, when a composer throws (any
exception but `OperationCanceledException`, which isn't caught), a composer refuses it, the steps end up empty, they
don't fit the script context, or a step's address is outside ROM and native memory. Using this on a build that lacks
what it needs ([`Requirements`](#gametrainerscriptsrequirements)) throws when you first get `game.TrainerScripts`.

**Example:**

```csharp
game.Scripts.Define("heal", s => s
    .MsgBox("Let me heal you first.")
    .CallGameScript("Common_EventScript_OutOfCenterPartyHeal")
    .Return());
game.TrainerScripts.Compose(c =>
{
    if (c.Kind == TrainerScriptKind.Talk && c.Has(TrainerSnippet.DoTrainerBattle))
        c.InsertBefore(TrainerSnippet.DoTrainerBattle, "heal");
});
```

### `GameTrainerScripts.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What composing trainer scripts needs from the build: the function `ADMG_ComposeTrainerBattleScript`, the
`ScriptStack` members `stackDepth` and `stack`, and the `ADMG_TRAINER_SCRIPT_*` constants.

Read-only.

### `GameTrainerScripts.Composed`

```csharp
public event Action<TrainerScriptKind, IReadOnlyList<TrainerScriptStep>, TrainerScriptComposition>? Composed
```

For diagnostics: what one of this mod's composers did to a battle. Its arguments are the kind of battle, the steps
before the composer ran, and the composition after it, with its steps and any refusal.

**When it fires:** after each of this mod's composers runs, once for each trainer battle that reaches the composers.

### `GameTrainerScripts.Compose(Action<TrainerScriptComposition>)`

```csharp
public void Compose(Action<TrainerScriptComposition> composer)
```

Adds a composer. It sees every trainer battle's steps and may insert, remove or replace steps, or refuse the battle.
Declare it while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `composer` | `Action<TrainerScriptComposition>` | Changes one battle's steps. |

**When it fires:** once for each trainer battle that reaches the composers, as described under
[`GameTrainerScripts`](#gametrainerscripts). A battle a composer that ran earlier refused isn't passed to later ones.

**Warnings.** Throws `ArgumentNullException` if `composer` is null.

## `TrainerScriptComposition`

```csharp
public sealed class TrainerScriptComposition
```

The steps one trainer battle is about to run, in order, given to a composer. It's valid only while the composer runs.

A step a mod inserts is a script, of its own or another mod's, that ends with `return`, as the game's snippets do. It
runs where it's placed. A script key here is `name` for one of your scripts, or `mod-id:name`; it must be a script that
was placed. `InsertBefore`, `InsertAfter` and `Replace` throw `FormatException` for a malformed key and
`KeyNotFoundException` for a script that wasn't placed. Thrown inside a composer, any exception refuses the battle.

### `TrainerScriptComposition.Kind`

```csharp
public TrainerScriptKind Kind { get; }
```

Which of the game's builders made the steps.

Read-only.

### `TrainerScriptComposition.Guest`

```csharp
public GuestContext Guest { get; }
```

The game thread's context, for reading game state. The battle's `gTrainerBattleParameter` is already set.

Read-only.

### `TrainerScriptComposition.ContextDepth`

```csharp
public int ContextDepth { get; }
```

How many script stack entries the script context's own `call` frames use.

Read-only.

### `TrainerScriptComposition.Steps`

```csharp
public IReadOnlyList<TrainerScriptStep> Steps { get; }
```

The steps, in the order they run.

Read-only.

### `TrainerScriptComposition.Capacity`

```csharp
public int Capacity { get; }
```

How many more steps fit. A script context holds 19 entries (`ADMG_TRAINER_SCRIPT_CAPACITY`), shared between its call
frames and the steps.

Read-only.

### `TrainerScriptComposition.Refusal`

```csharp
public string? Refusal { get; }
```

Why the battle was refused, or `null`.

Read-only.

### `TrainerScriptComposition.Has(TrainerSnippet)`

```csharp
public bool Has(TrainerSnippet snippet)
```

Whether the battle has a snippet as one of its steps.

| Parameter | Type | Meaning |
|---|---|---|
| `snippet` | `TrainerSnippet` | The snippet. |

**Returns:** `true` if it does.

### `TrainerScriptComposition.InsertBefore(TrainerSnippet, string)`

```csharp
public void InsertBefore(TrainerSnippet anchor, string script)
```

Puts a script before the first `anchor` step.

| Parameter | Type | Meaning |
|---|---|---|
| `anchor` | `TrainerSnippet` | The step to put it before. |
| `script` | `string` | The script's key. |

**Warnings.** Throws `InvalidOperationException` if the battle has no such step or no room is left, plus the key
exceptions under [`TrainerScriptComposition`](#trainerscriptcomposition).

### `TrainerScriptComposition.InsertAfter(TrainerSnippet, string)`

```csharp
public void InsertAfter(TrainerSnippet anchor, string script)
```

Puts a script after the first `anchor` step.

| Parameter | Type | Meaning |
|---|---|---|
| `anchor` | `TrainerSnippet` | The step to put it after. |
| `script` | `string` | The script's key. |

**Warnings.** Throws `InvalidOperationException` if the battle has no such step, if the anchor ends the script
(`EndTrainerBattle`, `NotEnoughMonsForDoubleBattle` or `Refused`), or if no room is left, plus the key exceptions under
[`TrainerScriptComposition`](#trainerscriptcomposition).

### `TrainerScriptComposition.Remove(TrainerSnippet)`

```csharp
public bool Remove(TrainerSnippet snippet)
```

Removes the first step of a snippet.

| Parameter | Type | Meaning |
|---|---|---|
| `snippet` | `TrainerSnippet` | The snippet. |

**Returns:** `true` if a step was removed, `false` if the battle has none.

**Warnings.** Throws `InvalidOperationException` for `EndTrainerBattle` or `Refused`, which end the script: without
them, the field would stay locked.

### `TrainerScriptComposition.Replace(TrainerSnippet, string)`

```csharp
public void Replace(TrainerSnippet snippet, string script)
```

Replaces the first step of a snippet with a script: for instance, the battle step with a script that starts a
different battle. The script must end with `return`.

| Parameter | Type | Meaning |
|---|---|---|
| `snippet` | `TrainerSnippet` | The step to replace. |
| `script` | `string` | The script's key. |

**Warnings.** Throws `InvalidOperationException` if the battle has no such step, or for `EndTrainerBattle` or
`Refused`, plus the key exceptions under [`TrainerScriptComposition`](#trainerscriptcomposition).

### `TrainerScriptComposition.Refuse(string)`

```csharp
public void Refuse(string reason)
```

Refuses the battle. Nothing starts: the script releases the field and ends.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string` | Why, for [`Refusal`](#trainerscriptcompositionrefusal) and the `Composed` event. |

**Warnings.** Throws `ArgumentException` if `reason` is null or blank.

## `TrainerScriptKind`

```csharp
public enum TrainerScriptKind
```

Which of the game's builders made a trainer battle's steps, the build's `enum ADMG_TrainerScriptKind`.

| Value | Number | Meaning |
|---|---|---|
| `Talk` | 0 | A `trainerbattle` run from a script: the player talked to the trainer, or a script started it. |
| `Approach` | 1 | A trainer that saw the player and walks up. |
| `Facility` | 2 | A Battle Pyramid or Trainer Hill trainer the player talked to. |
| `FacilityApproach` | 3 | A Battle Pyramid or Trainer Hill trainer that saw the player. |

## `TrainerScriptStep`

```csharp
public sealed record TrainerScriptStep
```

One step of a trainer battle: one of the game's snippets, or a mod's script.

### `TrainerScriptStep(uint, TrainerSnippet?, ContentKey?)`

```csharp
public TrainerScriptStep(uint Address, TrainerSnippet? Snippet, ContentKey? Script)
```

Describes a step. The SDK makes these; one a mod makes has no effect on the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Address` | `uint` | The step's script address. |
| `Snippet` | `TrainerSnippet?` | Which snippet it is, if it's one of the game's. |
| `Script` | `ContentKey?` | Which mod script it is, if it's one. |

### `TrainerScriptStep.Address`

```csharp
public uint Address { get; init; }
```

The address of the script the step runs.

Set when the object is created (`init`), read-only after that.

### `TrainerScriptStep.Snippet`

```csharp
public TrainerSnippet? Snippet { get; init; }
```

Which of the game's snippets the step is, or `null` if it's none of them.

Set when the object is created (`init`), read-only after that.

### `TrainerScriptStep.Script`

```csharp
public ContentKey? Script { get; init; }
```

Which mod script the step is, or `null` if it's none of them.

Set when the object is created (`init`), read-only after that.

### `TrainerScriptStep.ToString()`

```csharp
public override string ToString()
```

The step, for logs.

**Returns:** the snippet's name, the script's key, or the address in hex.
