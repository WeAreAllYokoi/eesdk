# ExpansionGame.BattleScripts.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.BattleScripts.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod gets its battle scripts.

### `ExpansionGame.BattleScripts`

```csharp
public GameBattleScripts BattleScripts { get; }
```

Your mod's battle scripts ([`GameBattleScripts`](Scripts/BattleScripts.md#gamebattlescripts)). With them you build the
battle scripts of the move effects you add ([`ExpansionContent.MoveEffects`](Content/ExpansionContent.md#expansioncontentmoveeffects))
with the [`BattleScriptBuilder`](Scripts/BattleScripts.md#battlescriptbuilder), and give those scripts C# functions to
call.

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no content registries, because the battle script
builder is verified only against registry-capable builds. Throws `InvalidOperationException` if the build lacks
something battle scripts need ([`Capabilities.BattleScripts`](Capabilities.md#capabilitiesbattlescripts)).
