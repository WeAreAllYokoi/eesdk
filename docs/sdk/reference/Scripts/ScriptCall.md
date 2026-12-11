# ScriptCall.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/ScriptCall.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

What a C# script function gets when a script calls it.

## `ScriptCall`

```csharp
public sealed class ScriptCall
```

One call of a C# script function from a script's `callnative` ([`GameScripts.Native`](GameScripts.md#gamescriptsnativestring-actionscriptcall)).

It gives you the script context the game passed (`struct ScriptContext *ctx`), the script's flags and vars through the
game's own accessors, `VAR_RESULT`, the comparison result the next `goto_if` reads, and whether the script waits a
frame before its next command. It's valid only while the function runs.

Flags and vars are named as in scripts: a `FLAG_` or `VAR_` name, or a number (decimal or `0x` hex). The
name-or-number accessors throw `KeyNotFoundException` for a name the build doesn't have, and
`ArgumentOutOfRangeException` for an ID the game's accessors refuse.

**Example:**

```csharp
var roll = game.Scripts.Native("roll", call =>
{
    uint value = call.GetVar("VAR_TEMP_1");
    call.SetCondition(value > 5);   // goto_if TRUE jumps when it's over 5
});
```

### `ScriptCall.Context`

```csharp
public GuestContext Context { get; }
```

The game's registers and memory while the function runs. Pass it to game functions and to the SDK's accessors.

Read-only.

### `ScriptCall.Address`

```csharp
public uint Address { get; }
```

The address of the script context, `ctx`.

Read-only.

### `ScriptCall.Script`

```csharp
public string? Script { get; }
```

The key (`mod-id:name`) of the placed script that made the call, or `null` when it wasn't one of the mods' scripts.

Read-only.

### `ScriptCall.Result`

```csharp
public uint Result { get; set; }
```

`VAR_RESULT`, which scripts read after a call (`compare VAR_RESULT, ...`). Reading and setting it go through the
game's `VarGet` and `VarSet`.

Read-write.

**Warnings.** Setting a value above [`ExpansionVars.MaxValue`](../Flags/FlagsAndVars.md#expansionvarsmaxvalue) throws `ArgumentOutOfRangeException`, as `SetVar` does.

### `ScriptCall.Data(int)`

```csharp
public uint Data(int index)
```

One of the script context's four data words, `ctx->data[index]`: what `loadword` and `msgbox` load.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | 0 to 3. |

**Returns:** the word.

**Warnings.** Throws `ArgumentOutOfRangeException` if `index` is outside 0 to 3.

### `ScriptCall.SetData(int, uint)`

```csharp
public void SetData(int index, uint value)
```

Sets one of the script context's data words, `ctx->data[index]`.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | 0 to 3. |
| `value` | `uint` | The new value. |

**Warnings.** Throws `ArgumentOutOfRangeException` if `index` is outside 0 to 3.

### `ScriptCall.SetCondition(bool)`

```csharp
public void SetCondition(bool value)
```

Sets the comparison result that the script's next `goto_if` or `call_if` reads, as `checkflag` does. `goto_if TRUE`
jumps when it's `true`, and `goto_if FALSE` when it's `false`.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `bool` | The result. |

### `ScriptCall.WaitForNextFrame()`

```csharp
public void WaitForNextFrame()
```

Makes the script wait for the next frame before its next command (`ctx->waitAfterCallNative`), so the game draws a
frame first. The script then carries on where it was.

### `ScriptCall.GetVar(string)`

```csharp
public uint GetVar(string var)
```

A var, through the game's `VarGet`.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |

**Returns:** the var's value.

### `ScriptCall.SetVar(string, uint)`

```csharp
public void SetVar(string var, uint value)
```

Sets a var, through the game's `VarSet`.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `value` | `uint` | The new value. |

**Warnings.** Throws `ArgumentOutOfRangeException` if the build's vars can't hold `value`
([`ExpansionVars.MaxValue`](../Flags/FlagsAndVars.md#expansionvarsmaxvalue)).

### `ScriptCall.GetFlag(string)`

```csharp
public bool GetFlag(string flag)
```

A flag, through the game's `FlagGet`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |

**Returns:** `true` if the flag is set.

### `ScriptCall.SetFlag(string)`

```csharp
public void SetFlag(string flag)
```

Sets a flag, through the game's `FlagSet`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |

### `ScriptCall.ClearFlag(string)`

```csharp
public void ClearFlag(string flag)
```

Clears a flag, through the game's `FlagClear`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |
