# ExpansionGame.Scripts.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Scripts.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod gets event scripts, trainer battle composition, trainer slides and per-battle AI.

Each of these checks what it needs from the build when you get it, until a check passes. `BattleAi`, `TrainerSlides` and
`TrainerScripts` throw `InvalidOperationException`, naming every missing item, if the build lacks any of it, and that
includes a build with no API descriptor.

### `ExpansionGame.BattleAi`

```csharp
public GameBattleAi BattleAi { get; }
```

Temporary AI for one battle: a move scorer or a switching callback. See [`GameBattleAi`](BattleAi.md#gamebattleai).

Read-only.

**Warnings.** Throws `InvalidOperationException` if the build lacks the setters the AI needs.

### `ExpansionGame.TrainerSlides`

```csharp
public GameTrainerSlides TrainerSlides { get; }
```

Trainer slides: messages a trainer slides in with at battle events. See [`GameTrainerSlides`](TrainerSlides.md#gametrainerslides).

Read-only.

**Warnings.** Throws `InvalidOperationException` if the build lacks the slide provider, and `KeyNotFoundException` if
it has no `TRAINER_SLIDE_ADMG_CUSTOM`.

### `ExpansionGame.TrainerScripts`

```csharp
public GameTrainerScripts TrainerScripts { get; }
```

Trainer battle composition: change the steps every trainer battle runs. See
[`GameTrainerScripts`](Scripts/TrainerScripts.md#gametrainerscripts). The battles themselves are
[`ScriptBuilder.TrainerBattle`](Scripts/ScriptBuilder.md#scriptbuildertrainerbattletrainerbattle) commands.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the build lacks the composition hook
([`GameTrainerScripts.Requirements`](Scripts/TrainerScripts.md#gametrainerscriptsrequirements)), and
`NotSupportedException` if its `ADMG_TRAINER_SCRIPT_CAPACITY` isn't the 19 entries the SDK expects.

### `ExpansionGame.Scripts`

```csharp
public GameScripts Scripts { get; }
```

Your mod's event scripts. You define scripts with the [`ScriptBuilder`](Scripts/ScriptBuilder.md#scriptbuilder), call
C# from them, call other mods' scripts by key, and run them at the field boundary. See
[`GameScripts`](Scripts/GameScripts.md#gamescripts).

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no scripts for mods: the SDK's script builder is verified
only against registry-capable builds. Throws `InvalidOperationException` if the build lacks something scripts need
([`Capabilities.Scripts`](Capabilities.md#capabilitiesscripts)).
