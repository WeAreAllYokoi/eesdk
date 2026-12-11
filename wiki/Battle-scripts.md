What a move does in battle is its effect. The game runs its own effects in C. A mod adds a move effect with a battle
script of its own, written in C#: a short list of steps that runs the move and adds yours. Require
`sdk.battle-scripts` in your manifest.

Battle scripts are a different language from [event scripts](Event-scripts), with their own commands and their
own builder.

## Add a move effect

Build the script, add the effect with it, then give a move that effect:

```csharp
var battle = game.BattleScripts;
var boost = battle.Native("boost", call =>
{
    var attacker = call.Battler(call.Attacker);
    if (attacker.StatStage(BattleStat.Speed) < 12)
        attacker.SetStatStage(BattleStat.Speed, attacker.StatStage(BattleStat.Speed) + 1);
});

var script = battle.Build(s => s
    .AttackCanceler()
    .CallNative(boost)
    .GotoMoveEnd());

var sparkBurst = game.Content.Add(ExpansionContent.MoveEffects, "spark-burst", row => row
    .CopyFrom("EFFECT_HIT")
    .SetBattleScript(script, battle));

game.Content.Patch(ExpansionContent.Moves, "MOVE_SPARK", row => row
    .Set("effect", ContentRef.Added(sparkBurst)));
```

- [`Build`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/BattleScripts.md#gamebattlescriptsbuildactionbattlescriptbuilder) writes the script
  with a [`BattleScriptBuilder`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/BattleScripts.md#battlescriptbuilder) and checks it straight away,
  so a mistake fails your mod's load.
- [`SetBattleScript`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/BattleScripts.md#battlescriptrowssetbattlescriptirowwriter-battlescriptprogram-gamebattlescripts-string)
  places it when content is composed and points the effect row at it.
- An added effect starts as the game's placeholder, so copy it from the effect most like yours.

## What a move's script does

The game's own script for every move, `BattleScript_MoveResolution`, has two steps:

1. `AttackCanceler` runs the move up to its damage: whether it can be used, accuracy, the animation and the HP it takes.
2. `GotoMoveEnd` jumps to the game's `BattleScript_MoveEnd`. It prints "A critical hit!" and the effectiveness message,
   applies the move's additional effects, and ends the move.

Add your steps between the two. They run after the target loses HP and before those messages. If the move fails or
misses every target, they don't run. For a move that hits several times, they run for each hit.

`Goto` and `Call` also reach the game's other battle scripts by name.

## Call C# from a battle script

[`Native`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/BattleScripts.md#gamebattlescriptsnativestring-actionbattlescriptcall) makes a C#
function a battle script calls with `CallNative`. It runs inside the command, on the game thread, and the script goes
on with its next command. Its [`BattleScriptCall`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/BattleScripts.md#battlescriptcall) has the
attacker, the target and the move, and reaches any battler through
[`Battle.Battler`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/BattlerState.md#battlebattlerint).

If the function throws, the game stops, naming your mod: the battle would otherwise go on as if the call had done its
work.

## Numbers you have to write yourself

Some commands take the game's constants, and the build's descriptor doesn't carry them, so you write their values:

- **Wait times:** `WaitMessage` and `Pause` take a `B_WAIT_TIME_` value. `B_WAIT_TIME_LONG` is `0x8004`: the
  `0x8000` bit makes the game count it in units of `B_WAIT_TIME_MULTIPLIER` frames, 16 unless a mod configures it.
- **Battle strings:** `PrintString` takes a `STRINGID_` value. Read it from the build's
  `include/constants/battle_string_ids.h`.

Check these against the build you target: another build can number them differently.

## Changing what existing moves do

A battle script only adds an effect. To change damage, accuracy or type effectiveness for a move, or to give an
ability or item behaviour, see [behaviours](Behaviours). For moves that charge or hide for a turn, the
[`MoveRows`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/MoveRows.md#moverows) helpers write those rows.
