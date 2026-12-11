# BattleScripts.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/BattleScripts.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Battle scripts for the move effects a mod adds, and C# functions they call. Get them from
[`ExpansionGame.BattleScripts`](../ExpansionGame.BattleScripts.md#expansiongamebattlescripts).
[Battle scripts](https://github.com/WeAreAllYokoi/eesdk/wiki/Battle-scripts) walks through adding a move effect.

## `BattleScriptBuilder`

```csharp
public sealed class BattleScriptBuilder
```

Builds battle script bytecode for one build.

It writes a curated set of the game's battle script commands. Each is encoded as the build's assembler macros
(`asm/macros/battle_script.inc`) encode it, and the SDK's battle script fixture test checks that byte for byte against
the assembler. Jumps go to labels in the same script, or to the game's own battle scripts by name, such as
`BattleScript_MoveEnd`. Every command method returns the builder, for chaining.

The game runs a move in C. `attackcanceler` does everything up to the damage, and `BattleScript_MoveEnd` prints the
critical hit and effectiveness messages and applies the additional effects. The game's own script for every move,
`BattleScript_MoveResolution`, is just those two:

```
attackcanceler; goto BattleScript_MoveEnd
```

**Warnings.** A command the build doesn't have throws `NotSupportedException`. A 2-byte operand outside 0 to 65535
throws `ArgumentOutOfRangeException`. A label is checked only by its index: a label from another builder whose index
this builder also has is accepted without an error, and jumps to this script's label of that index.

### `BattleScriptBuilder(SdkLayout)`

```csharp
public BattleScriptBuilder(SdkLayout layout)
```

A builder for battle scripts of the build `layout` describes. A mod normally gets one from
[`GameBattleScripts.Builder`](#gamebattlescriptsbuilder) or `Build` instead.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `SdkLayout` | The build's layout. |

**Warnings.** Throws `NotSupportedException` if the build's descriptor has no battle script opcodes, and
`ArgumentNullException` if `layout` is null.

### `BattleScriptBuilder.MoveEnd`

```csharp
public const string MoveEnd = "BattleScript_MoveEnd"
```

The game's script that every move ends with, `BattleScript_MoveEnd` (`moveendall`, `end`).

Read-only.

### `BattleScriptBuilder.Length`

```csharp
public int Length { get; }
```

How many bytes of code there are so far.

Read-only.

### `BattleScriptBuilder.DefineLabel(string?)`

```csharp
public ScriptLabel DefineLabel(string? name = null)
```

A new label, to place later with [`Mark`](#battlescriptbuildermarkscriptlabel).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string?` | A name for messages. |

**Returns:** the label.

**Default:** `name` is `null`, which names it `label<index>`.

### `BattleScriptBuilder.Label(string)`

```csharp
public ScriptLabel Label(string name)
```

The label with this name, defined the first time it's asked for.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The label's name. |

**Returns:** the label.

**Warnings.** Throws `ArgumentException` if `name` is null or blank.

### `BattleScriptBuilder.Mark(ScriptLabel)`

```csharp
public BattleScriptBuilder Mark(ScriptLabel label)
```

Places a label at the current point in the script.

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `ScriptLabel` | The label. |

**Returns:** the builder.

**Warnings.** Throws `InvalidOperationException` if the label is already placed.

### `BattleScriptBuilder.AttackCanceler()`

```csharp
public BattleScriptBuilder AttackCanceler()
```

`attackcanceler`: runs the move up to its damage: whether it can be used, accuracy, the animation and the HP it takes. A
move that fails, or misses every target, goes straight to the move's end, so the rest of the script doesn't run.

**Returns:** the builder.

### `BattleScriptBuilder.AttackAnimation()`

```csharp
public BattleScriptBuilder AttackAnimation()
```

`attackanimation`.

**Returns:** the builder.

### `BattleScriptBuilder.WaitAnimation()`

```csharp
public BattleScriptBuilder WaitAnimation()
```

`waitanimation`.

**Returns:** the builder.

### `BattleScriptBuilder.WaitMessage(int)`

```csharp
public BattleScriptBuilder WaitMessage(int frames)
```

`waitmessage`: waits for the message.

The game's `ADMG_BattleWaitFrames` reads the operand. From 0 to 0x7FFF, it's a number of frames. With bit 15 set
(`B_WAIT_TIME_UNITS`, 0x8000), the low bits are units of `B_WAIT_TIME_MULTIPLIER` frames, a game setting that's 16 by
default. The game's own scripts use units: `B_WAIT_TIME_LONG` is 0x8004, which is 64 frames at the default setting.

| Parameter | Type | Meaning |
|---|---|---|
| `frames` | `int` | 0 to 0x7FFF frames, or 0x8000 plus a number of units. |

**Returns:** the builder.

### `BattleScriptBuilder.Pause(int)`

```csharp
public BattleScriptBuilder Pause(int frames)
```

`pause`: waits. The operand is read as for [`WaitMessage`](#battlescriptbuilderwaitmessageint).

| Parameter | Type | Meaning |
|---|---|---|
| `frames` | `int` | 0 to 0x7FFF frames, or 0x8000 plus a number of units. |

**Returns:** the builder.

### `BattleScriptBuilder.PrintString(int)`

```csharp
public BattleScriptBuilder PrintString(int stringId)
```

`printstring`: shows a battle string, printed for the attacker.

| Parameter | Type | Meaning |
|---|---|---|
| `stringId` | `int` | A `STRINGID_` value. |

**Returns:** the builder.

### `BattleScriptBuilder.PlaySe(int)`

```csharp
public BattleScriptBuilder PlaySe(int song)
```

`playse`: plays a sound effect.

| Parameter | Type | Meaning |
|---|---|---|
| `song` | `int` | An `SE_` song number. |

**Returns:** the builder.

### `BattleScriptBuilder.Goto(ScriptLabel)`

```csharp
public BattleScriptBuilder Goto(ScriptLabel target)
```

`goto` a label in this script.

| Parameter | Type | Meaning |
|---|---|---|
| `target` | `ScriptLabel` | The label. |

**Returns:** the builder.

### `BattleScriptBuilder.Goto(string)`

```csharp
public BattleScriptBuilder Goto(string gameScript)
```

`goto` one of the game's battle scripts by name.

| Parameter | Type | Meaning |
|---|---|---|
| `gameScript` | `string` | The script's label, such as `BattleScript_MoveEnd`. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentException` if `gameScript` is null or blank. Whether the build has the label is checked
when the script is built through [`GameBattleScripts.Build`](#gamebattlescriptsbuildactionbattlescriptbuilder), and
again when [`SetBattleScript`](#battlescriptrowssetbattlescriptirowwriter-battlescriptprogram-gamebattlescripts-string)
links it as content is composed.

### `BattleScriptBuilder.GotoMoveEnd()`

```csharp
public BattleScriptBuilder GotoMoveEnd()
```

`goto BattleScript_MoveEnd`: the end that every move's script reaches.

**Returns:** the builder.

### `BattleScriptBuilder.Call(ScriptLabel)`

```csharp
public BattleScriptBuilder Call(ScriptLabel target)
```

`call` a label in this script; it comes back on `return`.

| Parameter | Type | Meaning |
|---|---|---|
| `target` | `ScriptLabel` | The label. |

**Returns:** the builder.

### `BattleScriptBuilder.Call(string)`

```csharp
public BattleScriptBuilder Call(string gameScript)
```

`call` one of the game's battle scripts by name; it comes back on `return`.

| Parameter | Type | Meaning |
|---|---|---|
| `gameScript` | `string` | The script's label. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentException` if `gameScript` is null or blank. The label is checked as for
[`Goto(string)`](#battlescriptbuildergotostring).

### `BattleScriptBuilder.Return()`

```csharp
public BattleScriptBuilder Return()
```

`return`.

**Returns:** the builder.

### `BattleScriptBuilder.End()`

```csharp
public BattleScriptBuilder End()
```

`end`.

**Returns:** the builder.

### `BattleScriptBuilder.CallNative(BattleScriptNative)`

```csharp
public BattleScriptBuilder CallNative(BattleScriptNative native)
```

`callnative`: calls a C# function of yours, made with [`GameBattleScripts.Native`](#gamebattlescriptsnativestring-actionbattlescriptcall).
The script goes on after it.

| Parameter | Type | Meaning |
|---|---|---|
| `native` | `BattleScriptNative` | The function. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `native` is null.

### `BattleScriptBuilder.Build()`

```csharp
public BattleScriptProgram Build()
```

Finishes the script, with every label placed. [`GameBattleScripts.Build`](#gamebattlescriptsbuildactionbattlescriptbuilder)
calls this for you and also checks the game scripts it names.

**Returns:** the built script.

**Warnings.** Throws `InvalidOperationException` if a label is used but never placed.

### `BattleScriptBuilder.Opcode(string)`

```csharp
public byte Opcode(string command)
```

The opcode of a battle script command.

| Parameter | Type | Meaning |
|---|---|---|
| `command` | `string` | Its `B_SCR_OP_` name without the prefix, such as `CALLNATIVE`. |

**Returns:** the opcode byte.

**Warnings.** Throws `NotSupportedException` if the build has no such command.

## `BattleScriptCall`

```csharp
public sealed class BattleScriptCall
```

One call of a C# battle script function from `callnative`: the battlers it's about and the move. Change battlers through
[`Battler`](#battlescriptcallbattlerint). When the function returns, the script goes on with its next command. It's
valid only while the function runs.

### `BattleScriptCall.Context`

```csharp
public GuestContext Context { get; }
```

The game's registers and memory while the function runs.

Read-only.

### `BattleScriptCall.Attacker`

```csharp
public int Attacker { get; }
```

The attacker, `gBattlerAttacker`.

Read-only.

### `BattleScriptCall.Target`

```csharp
public int Target { get; }
```

The target, `gBattlerTarget`.

Read-only.

### `BattleScriptCall.Move`

```csharp
public uint Move { get; }
```

The move being used, `gCurrentMove`.

Read-only.

### `BattleScriptCall.Battler(int)`

```csharp
public BattlerState Battler(int index)
```

A battler, to read and change. It's [`Battle.Battler`](../Behaviours/BattlerState.md#battlebattlerint).

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The battler, 0 to 3. |

**Returns:** the battler.

**Warnings.** The same exceptions as `Battle.Battler`.

## `BattleScriptNative`

```csharp
public sealed class BattleScriptNative
```

A C# function battle scripts call with `callnative`, made with [`GameBattleScripts.Native`](#gamebattlescriptsnativestring-actionbattlescriptcall).

### `BattleScriptNative.Owner`

```csharp
public string Owner { get; }
```

The ID of the mod it belongs to.

Read-only.

### `BattleScriptNative.Name`

```csharp
public string Name { get; }
```

Its name, for messages.

Read-only.

### `BattleScriptNative.Address`

```csharp
public uint Address { get; }
```

Its guest address, with the Thumb bit set: what `callnative` carries.

Read-only.

### `BattleScriptNative.ToString()`

```csharp
public override string ToString()
```

The function, for logs.

**Returns:** `owner:name (0x<address>)`.

## `BattleScriptProgram`

```csharp
public sealed class BattleScriptProgram
```

One built battle script: its code, the places that need its own address (labels), and the places that need the address
of one of the game's battle scripts (by name). Put it in a move effect's row with
[`BattleScriptRows.SetBattleScript`](#battlescriptrowssetbattlescriptirowwriter-battlescriptprogram-gamebattlescripts-string).

### `BattleScriptProgram.Length`

```csharp
public int Length { get; }
```

How many bytes it takes.

Read-only.

### `BattleScriptProgram.References`

```csharp
public IReadOnlyList<string> References { get; }
```

The game's battle scripts it jumps to or calls, each once.

Read-only.

### `BattleScriptProgram.Link(uint, Func<string, uint>)`

```csharp
public byte[] Link(uint address, Func<string, uint> symbol)
```

The script's final bytes, placed at an address. `SetBattleScript` calls this for you.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | Where the script is placed. |
| `symbol` | `Func<string, uint>` | Gives the address of each game battle script it names. |

**Returns:** the bytes.

**Warnings.** Throws `ArgumentNullException` if `symbol` is null, and `OverflowException` if a jump to one of its own labels
would land past the 32-bit address space. Whatever `symbol` throws, for a name it can't resolve, comes through.

## `BattleScriptRows`

```csharp
public static class BattleScriptRows
```

Puts battle scripts in content rows.

### `BattleScriptRows.SetBattleScript(IRowWriter, BattleScriptProgram, GameBattleScripts, string)`

```csharp
public static IRowWriter SetBattleScript(this IRowWriter row, BattleScriptProgram program, GameBattleScripts scripts, string field = "battleScript")
```

Sets a move effect's battle script. The script is placed in native memory, linked there to the game's battle scripts it
names, and the row's member points at it.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The move effect row being written. |
| `program` | `BattleScriptProgram` | The built script. |
| `scripts` | `GameBattleScripts` | Your mod's battle scripts, which resolve the game's labels. |
| `field` | `string` | The row member to point at it. |

**Returns:** `row`, for chaining.

**When it fires:** like every row helper, while the registry composes content as the game starts.

**Default:** `field` is `battleScript`.

**Warnings.** Throws `ArgumentNullException` if any of the first three is null, `ArgumentOutOfRangeException` for an
empty script, and an exception for a game battle script name the build lacks. Any of these stops composition, so the
game doesn't start.

## `GameBattleScripts`

```csharp
public sealed class GameBattleScripts
```

Your mod's battle scripts: building them for the move effects you add
([`ExpansionContent.MoveEffects`](../Content/ExpansionContent.md#expansioncontentmoveeffects)), and giving them C#
functions to call.

**Example:**

```csharp
var battle = game.BattleScripts;
var boost = battle.Native("boost", call => call.Battler(call.Attacker).SetStatStage(BattleStat.Speed, 7));
var script = battle.Build(s => s
    .AttackCanceler()
    .CallNative(boost)
    .GotoMoveEnd());
var effect = game.Content.Add(ExpansionContent.MoveEffects, "spark-burst", row => row
    .CopyFrom("EFFECT_HIT")
    .SetBattleScript(script, battle));
```

### `GameBattleScripts.Builder()`

```csharp
public BattleScriptBuilder Builder()
```

A builder for one battle script.

**Returns:** a new builder. Most mods use [`Build`](#gamebattlescriptsbuildactionbattlescriptbuilder) instead.

### `GameBattleScripts.Build(Action<BattleScriptBuilder>)`

```csharp
public BattleScriptProgram Build(Action<BattleScriptBuilder> build)
```

Builds a battle script straight away, so a mistake fails your mod's load.

Each of the game's scripts it names must exist in this build as a label in the cartridge that isn't a C function.
That's all a build's symbols can show, so a label of other cartridge data, such as a text or a table, would be taken.

| Parameter | Type | Meaning |
|---|---|---|
| `build` | `Action<BattleScriptBuilder>` | Writes the script's commands. |

**Returns:** the built script.

**Warnings.** Throws `KeyNotFoundException` if the build has no symbol by a name the script uses, and
`ArgumentException` if that name is a C function or data outside the cartridge. Throws `ArgumentNullException` if
`build` is null.

### `GameBattleScripts.Native(string, Action<BattleScriptCall>)`

```csharp
public BattleScriptNative Native(string name, Action<BattleScriptCall> body)
```

Makes a C# function that battle scripts call with `callnative`.

It runs inside the battle script command, on the game thread. When it returns, the SDK moves the battle script cursor
past the `callnative`, and the script goes on with its next command.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name, for messages. |
| `body` | `Action<BattleScriptCall>` | What it does. |

**Returns:** the function, for [`BattleScriptBuilder.CallNative`](#battlescriptbuildercallnativebattlescriptnative).

**When it fires:** each time a battle script runs the `callnative` command that names it.

**Warnings.** If `body` throws, the game stops, naming your mod: the battle would otherwise go on as if the call had
done its work. The function also refuses to run, and the game stops, if it's called from anywhere other than a
`callnative` of itself. Throws `ArgumentException` if `name` is null or blank, and `ArgumentNullException` if `body` is
null.
