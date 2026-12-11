# BehaviourDispatch.cs

Source: `src/EmeraldExpansion.Sdk/Behaviours/BehaviourDispatch.cs`. Namespace: `EmeraldExpansion.Sdk.Behaviours`.

How the SDK calls the behaviour providers that mods claim through
[`GameBehaviours`](GameBehaviours.md#gamebehaviours). A mod doesn't call anything here.

## `BehaviourDispatch`

```csharp
public static class BehaviourDispatch
```

Calls the behaviour providers from the game's own dispatch points, on a registry-capable build.

| Game function | What it dispatches |
|---|---|
| `AbilityBattleEffects` | Ability events, by the ability the game passes. |
| `ItemBattleEffects` | Held item events, by the item battler's item ID. For the berry and Fling timings it's the last used item instead, as the game reads it, when the build has `gLastUsedItem`. |
| `GetEvolutionTargetSpecies` | Evolution rows with a mod's method number, when the game's own methods found no evolution. |
| `CalculateMoveDamage`, `CalculateMoveDamageVars` | Damage, after the game computed it. |
| `CalcTypeEffectivenessMultiplier` | Type effectiveness. |
| `GetTotalAccuracy` | Accuracy. |
| `DoAIScoreProcessing` | The AI's move scores, after every AI flag scored them. |

A function is hooked only when some mod claims a kind of behaviour it dispatches. Content nobody claims takes the
game's own path. Reading game memory costs no cycles, and the only writes are a provider's result, put where the game
reads it.

**Warnings.** Claims need the SDK's built-in mod; without it, nothing is dispatched and the host logs a warning.
Evolution methods also need the SDK's Pokémon layout and species table for the build, and AI scorers need
`gAiThinkingStruct`.

It's all or nothing. The SDK checks every function and requirement the claimed kinds need before it hooks any of them:
a missing function, a missing Pokémon layout or species table, or a missing `gAiThinkingStruct` leaves no function
hooked, and the game runs its own behaviour for every kind. The warning that's logged says "no behaviour provider is
dispatched", with the reason.

### `BehaviourDispatch.Install(GameApiDescriptor, IGameSurface, Action<string>, Action<string>)`

```csharp
public static void Install(GameApiDescriptor descriptor, IGameSurface surface, Action<string> info, Action<string> warn)
```

Makes behaviour claims possible on the descriptor's build, and dispatches them once the game starts. The host calls it
before mods load, because claims name content through the build's name tables. A mod doesn't call it.

It binds the battle layout straight away, so [`Battle.Battler`](BattlerState.md#battlebattlerint) works from then on
whether or not any mod claims a behaviour. The hooks go in as the game starts, after the content registry has composed
every mod's rows, and only for the claimed kinds. At that point it logs each claim it resolved, each claim for content
the game doesn't have, and each conflict between mods.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor, with its battle structs and name tables. |
| `surface` | `IGameSurface` | The running game's functions, which the hooks are attached through. |
| `info` | `Action<string>` | Receives what was claimed and hooked. `null` discards it. |
| `warn` | `Action<string>` | Receives claims that never apply, conflicts, and problems hooking. `null` discards them. |

**When it fires:** the hooks go in as the game starts (`Relocations.Freezing`).

**Warnings.** Throws `ArgumentNullException` if `descriptor` or `surface` is null. Throws `ArgumentException` if the
build has no `gBattleMons` symbol, or more than one, and `KeyNotFoundException` if the descriptor lacks a battle struct
or member the SDK reads. If setting up dispatch at the start of the game throws an
`ArgumentException`, `InvalidOperationException`, `NotSupportedException` or `KeyNotFoundException`, that's caught and
logged as a warning, and the game doesn't stop. Hooks already in place by then stay, as described under
[`BehaviourDispatch`](#behaviourdispatch); for everything else, the game's own behaviour runs.
