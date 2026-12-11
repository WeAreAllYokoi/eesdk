Event scripts are what the game runs when the player talks to someone, reads a sign or steps on a trigger: lock the
player, show a message, check a flag, give an item, start a battle. A mod writes them in C# with a
[`ScriptBuilder`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/ScriptBuilder.md#scriptbuilder), and the SDK turns them into the game's own
script bytecode. The game runs them as it runs its own. Require `sdk.scripts` in your manifest.

## Write a script

Define a script under a name in [`game.Scripts`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/GameScripts.md#gamescripts), command by command:

```csharp
game.Scripts.Define("greeting", s => s
    .Lock()
    .GotoIfSet("FLAG_TEMP_1", s.Label("seen"))
    .MsgBox("Hello, {PLAYER}!", MessageBox.Default)
    .SetFlag("FLAG_TEMP_1")
    .Mark(s.Label("seen"))
    .Release()
    .End());
```

Its key is `your-mod-id:greeting`. The commands are the game's own: their names follow the game's script macros
(`lock`, `msgbox`, `goto_if_set`, `release`, `end`), and each is encoded exactly as the game's assembler encodes it. The
[builder](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/ScriptBuilder.md#scriptbuilder) lists every command it has.

- **Labels:** `s.Label("name")` names a place in the script; `Mark` puts it there, and `Goto`, `GotoIf` and
  `Call` jump to it. The same calls take another script's key: `name` for one of yours, `mod-id:name` for another
  mod's.
- **The game's scripts:** `CallGameScript` and `GotoGameScript` reach the game's own scripts by label.
- **Text** can use the game's placeholders, such as `{PLAYER}`. It's encoded as you write it, so text the game can't
  show fails your mod's load.

The builder checks what it can as you write: a flag or var the build doesn't have, an operand out of range, a command
the build lacks. A mistake throws while your mod loads, naming what's wrong.

## Attach it to the world

A script runs when something starts it. Give it to:

- an object on a map you add, with `Npc(…, "my-mod:greeting")`, or a trigger or sign; see [maps](Maps);
- an object, trigger or sign you add to one of the game's maps with
  [`game.Maps.Patch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md#gamemapspatchcontentref-actionmappatch). To give
  an existing object another script, remove it and add it again with yours;
- a map script: `Script` on a map you build or patch, for one that runs as the map loads, when the player enters it or
  when the field resumes; `TableScript` on a map you build, for the tables checked each frame or on a warp in. A base
  map's tables can't be patched.

## Start it from C#

[`RunAtFieldBoundary`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/GameScripts.md#gamescriptsrunatfieldboundarystring) starts a script at the
next moment the overworld is idle, with no other script running:

```csharp
game.Events.MapEntered += _ => game.Scripts.RunAtFieldBoundary("greeting");
```

From inside field-boundary work of your own, [`Run`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/GameScripts.md#gamescriptsrunguestcontext-string)
starts it directly.

## Call C# from a script

A script can call a C# function of yours with `callnative`. Make the function with
[`Native`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/GameScripts.md#gamescriptsnativestring-actionscriptcall), then call it:

```csharp
var count = game.Scripts.Native("count", call => call.Result = call.GetVar("VAR_TEMP_1") + 1);

game.Scripts.Define("counter", s => s
    .Lock()
    .CallNative(count)
    .MsgBox("Counted.", MessageBox.Default)
    .Release()
    .End());
```

The function runs inside the script command, on the game thread. Its
[`ScriptCall`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/ScriptCall.md#scriptcall) reads and sets flags and vars, sets `VAR_RESULT` through
`Result`, sets the script's condition for a following `GotoIf`, and can make the script wait for the next frame.

If the function throws, the game stops, naming your mod, the function and the script: going on would leave the script
running as if the call had done its work.

## When a script can't be linked

Scripts are placed in memory as the game starts, once every mod has loaded. A script that refers to something the game
doesn't have, or to a script no loaded mod defines, isn't placed, and neither is any script that refers to it. Each is
logged as a warning, and starting one then says why. If your scripts call another mod's, declare that mod as a
dependency.

## More script features

- Speaker names over message boxes: [speakers](Speakers).
- Trainer battles started from a script: [trainer battles](Trainer-battles).
- Multiple-choice menus: [multichoice](Multichoice).
- Shops: [shops](Shops).
- Battle scripts, which are a different language: [battle scripts](Battle-scripts).
