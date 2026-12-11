# GameScripts.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/GameScripts.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Your mod's event scripts: defining them, giving them C# functions to call, and running them. Get it from
[`ExpansionGame.Scripts`](../ExpansionGame.Scripts.md#expansiongamescripts). [Event scripts](https://github.com/WeAreAllYokoi/eesdk/wiki/Event-scripts)
walks through writing one.

## `GameScripts`

```csharp
public sealed class GameScripts
```

Your mod's event scripts.

You define scripts with the [`ScriptBuilder`](ScriptBuilder.md#scriptbuilder), keyed `mod-id:name`. They're placed in
native memory as the game starts, by the [`ScriptRegistry`](ScriptRegistry.md#scriptregistry). They can call C#
functions of yours with `callnative`, and you can start one from C#. Other mods' scripts can call yours by key, and
yours can call theirs.

**When a script can't be linked.** As the game starts, a script that refers to a script no loaded mod defines, or
names a game function, item, map or trainer the running game doesn't have, isn't placed. Neither is any script that
refers to it. Each is logged as a warning, and the other scripts are placed as usual. Asking for its address, or
running it, then says why. If your script calls into another mod, declare that mod as a dependency.

**Example:**

```csharp
var scripts = game.Scripts;
var count = scripts.Native("count", call => call.Result = call.GetVar("VAR_TEMP_1") + 1);
scripts.Define("hello", s => s
    .Lock()
    .CallNative(count)
    .MsgBox("Hello!", MessageBox.Default)
    .Call("other-mod:shared")
    .Release()
    .End());
game.Events.MapEntered += _ => scripts.RunAtFieldBoundary("hello");
```

### `GameScripts.Encoding`

```csharp
public ScriptEncoding Encoding { get; }
```

The build's script facts: its opcodes, the flag and var IDs it accepts, and its text encoding. See
[`ScriptEncoding`](ScriptEncoding.md#scriptencoding).

Read-only.

### `GameScripts.Builder()`

```csharp
public ScriptBuilder Builder()
```

A builder for one script of your mod. In it, a key without `mod-id:` names one of your own scripts.

**Returns:** a new builder. Most mods use [`Define`](#gamescriptsdefinestring-actionscriptbuilder) instead, which makes
one for you.

### `GameScripts.Define(string, Action<ScriptBuilder>)`

```csharp
public ContentKey Define(string name, Action<ScriptBuilder> build)
```

Defines a script of your mod, keyed `your-mod-id:name`.

The script is built straight away, so a mistake in it fails your mod's load rather than the game. It's placed as the
game starts, so define it while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The script's name: 1 to 96 letters, digits, `-`, `_` and `.`. |
| `build` | `Action<ScriptBuilder>` | Writes the script's commands. |

**Returns:** the script's key.

**Warnings.** Throws `ArgumentException` if `build` added no command, because the game would run whatever lies after
an empty script. Throws `InvalidOperationException` once the game has started, if your mod already defines this
name, or if the script uses a label it never places, `FormatException` if the name isn't a valid key, and `ArgumentNullException` if `build` is null. A mistake the builder finds, such as a name the build
doesn't have, throws from `build` itself.

### `GameScripts.Native(string, Action<ScriptCall>)`

```csharp
public ScriptNative Native(string name, Action<ScriptCall> body)
```

Makes a C# function that scripts call with `callnative`.

It runs inside the script command, on the game thread. Read and change the script's state through the
[`ScriptCall`](ScriptCall.md#scriptcall) it's given.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name, for messages. |
| `body` | `Action<ScriptCall>` | What it does. |

**Returns:** the function, to pass to [`ScriptBuilder.CallNative`](ScriptBuilder.md#scriptbuildercallnativescriptnative).

**When it fires:** each time a script runs the `callnative` command that names it.

**Warnings.** If `body` throws, the game stops, naming your mod, the function and the script that called it. Carrying
on would leave the script running as if the call had done its work. The game also analyses some scripts for their
effects without running them (`RunScriptImmediatelyUntilEffect`); such an analysis stops at a `callnative` of a mod
function without calling it. Throws `ArgumentException` if `name` is null or blank, and `ArgumentNullException` if
`body` is null.

### `GameScripts.AddressOf(string)`

```csharp
public uint AddressOf(string script)
```

The address of a placed script.

| Parameter | Type | Meaning |
|---|---|---|
| `script` | `string` | `name` for one of your scripts, or `mod-id:name` for anyone's. |

**Returns:** the script's address in native memory.

**Warnings.** Throws `InvalidOperationException` before the game has started, or if the script wasn't placed; the
message says why. Throws `KeyNotFoundException` if no loaded mod defines it, `ArgumentException` if `script` is null
or blank, and `FormatException` for a malformed key.

### `GameScripts.Run(GuestContext, string)`

```csharp
public void Run(GuestContext context, string script)
```

Starts a script the way the game's own scripts start, with `ScriptContext_SetupScript`. It runs from the next script
step, in the frame's normal order.

Call it from [`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext)
work, where the field is idle and no script runs. [`RunAtFieldBoundary`](#gamescriptsrunatfieldboundarystring) does
that for you.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `script` | `string` | `name` for one of your scripts, or `mod-id:name`. |

**Warnings.** Throws `InvalidOperationException` if a script is already running, the field isn't idle, or the script
wasn't placed, and `KeyNotFoundException` if no loaded mod defines it. Throws `ArgumentNullException` if `context` is
null, and the key exceptions of [`AddressOf`](#gamescriptsaddressofstring).

### `GameScripts.RunAtFieldBoundary(string)`

```csharp
public void RunAtFieldBoundary(string script)
```

Starts a script at the next moment it's safe to, in the overworld, through
[`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext).

| Parameter | Type | Meaning |
|---|---|---|
| `script` | `string` | `name` for one of your scripts, or `mod-id:name`. |

**Warnings.** Once the game has started, the key is checked straight away, so an unplaced or unknown script throws
here, as [`AddressOf`](#gamescriptsaddressofstring) does. It's checked again when it runs. A null, blank or malformed
key throws `ArgumentException` or `FormatException` at any time.
