# ScriptBuilder.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/ScriptBuilder.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Writing event scripts command by command, and the built script that results. You get a builder inside
[`GameScripts.Define`](GameScripts.md#gamescriptsdefinestring-actionscriptbuilder). [Event scripts](https://github.com/WeAreAllYokoi/eesdk/wiki/Event-scripts)
walks through writing one.

## `ScriptBuilder`

```csharp
public sealed class ScriptBuilder
```

Builds event script bytecode for one build.

It writes a curated set of the game's script commands. Each is encoded exactly as the build's own assembler macros
(`asm/macros/event.inc`) encode it, and the SDK's script fixture test checks that byte for byte against the assembler.
Jumps go to labels in the same script, or to other scripts by key: `name` for your mod's own, `mod-id:name` for another
mod's. Message text is placed after the code. Script keys, game functions, game script labels, items, maps and trainers
are resolved when the scripts are composed, as the game starts. Every command method returns the builder, for
chaining.

**Checks.** The builder checks what it can as you write, so a mistake fails your mod's load:

- Flags and vars are checked against the IDs the build's accessors accept, and must fit a 2-byte operand
  ([`ScriptEncoding.Flag`](ScriptEncoding.md#scriptencodingflagstring)). A name the build doesn't have throws
  `KeyNotFoundException`, and a refused ID `ArgumentOutOfRangeException`.
- Every other operand is checked against its width, 0 to 65535 for a 2-byte operand and 0 to 255 for a 1-byte one.
  Out of range throws `ArgumentOutOfRangeException`. Nothing is cut to fit.
- A `Comparison` that isn't one of its values throws `ArgumentOutOfRangeException`.
- A null or blank name, key or text throws `ArgumentException` (`ArgumentNullException` for a null text).
- A command the build doesn't have throws `NotSupportedException`. So does a build constant a command needs and the
  build lacks: `OBJ_EVENT_ID_FOLLOWER`, `OBJ_EVENT_ID_NPC_FOLLOWER`, `MOVES_COUNT`, `SPECIES_NONE`, `MAP_UNDEFINED` or
  `FRONTIER_UTIL_FUNC_SAVE_PARTY`, and a game function that `Special`, `SpecialVar` or `CallNative` names and the build
  lacks.
- Message text is encoded straight away ([`ScriptEncoding.EncodeText`](ScriptEncoding.md#scriptencodingencodetextstring)),
  so text the game can't show throws `ArgumentException`, and a build without a text encoding throws
  `NotSupportedException`.
- A script key is checked as a content name: a malformed one (an empty part, more than one `:`, a part over 96
  characters, or characters other than those a content name takes) throws `FormatException`. A key without `mod-id:`
  needs a builder that knows its mod. A builder from `GameScripts` does; one made with no owner throws
  `InvalidOperationException`.
- A label is checked only by its index. A label from another builder whose index this builder also has is accepted
  without an error, and stands for this builder's label of that index.

**Example:**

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

### `ScriptBuilder(ScriptEncoding, string?)`

```csharp
public ScriptBuilder(ScriptEncoding encoding, string? owner = null)
```

A builder for scripts of the build that `encoding` describes. A mod normally gets one from
[`GameScripts.Builder`](GameScripts.md#gamescriptsbuilder) or `Define` instead.

| Parameter | Type | Meaning |
|---|---|---|
| `encoding` | `ScriptEncoding` | The build's script facts. |
| `owner` | `string?` | The mod the script belongs to, so a key without `mod-id:` names one of its scripts. |

**Default:** `owner` is `null`: every key must name its mod.

**Warnings.** Throws `ArgumentNullException` if `encoding` is null.

### `ScriptBuilder.Length`

```csharp
public int Length { get; }
```

How many bytes of code there are so far, not counting texts.

Read-only.

### `ScriptBuilder.DefineLabel(string?)`

```csharp
public ScriptLabel DefineLabel(string? name = null)
```

A new label, to place later with [`Mark`](#scriptbuildermarkscriptlabel).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string?` | A name for messages. |

**Returns:** the label.

**Default:** `name` is `null`, which names it `label<index>`.

### `ScriptBuilder.Label(string)`

```csharp
public ScriptLabel Label(string name)
```

The label with this name, defined the first time it's asked for. That lets you jump to a label before marking it, as
the example above does.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The label's name. |

**Returns:** the label.

**Warnings.** Throws `ArgumentException` if `name` is null or blank.

### `ScriptBuilder.Mark(ScriptLabel)`

```csharp
public ScriptBuilder Mark(ScriptLabel label)
```

Places a label at the current point in the script.

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `ScriptLabel` | The label. |

**Returns:** the builder.

**Warnings.** Throws `InvalidOperationException` if the label is already placed.

### `ScriptBuilder.Nop()`

```csharp
public ScriptBuilder Nop()
```

`nop`: does nothing.

**Returns:** the builder.

### `ScriptBuilder.End()`

```csharp
public ScriptBuilder End()
```

`end`: ends the script.

**Returns:** the builder.

### `ScriptBuilder.Return()`

```csharp
public ScriptBuilder Return()
```

`return`: goes back to just after the last `call`.

**Returns:** the builder.

### `ScriptBuilder.Goto(ScriptLabel)`

```csharp
public ScriptBuilder Goto(ScriptLabel target)
```

`goto` a label in this script.

| Parameter | Type | Meaning |
|---|---|---|
| `target` | `ScriptLabel` | The label. |

**Returns:** the builder.

### `ScriptBuilder.Goto(string)`

```csharp
public ScriptBuilder Goto(string script)
```

`goto` another mod script, by key.

| Parameter | Type | Meaning |
|---|---|---|
| `script` | `string` | `name` or `mod-id:name`. |

**Returns:** the builder.

### `ScriptBuilder.Call(ScriptLabel)`

```csharp
public ScriptBuilder Call(ScriptLabel target)
```

`call` a label in this script; it comes back on `return`.

| Parameter | Type | Meaning |
|---|---|---|
| `target` | `ScriptLabel` | The label. |

**Returns:** the builder.

### `ScriptBuilder.Call(string)`

```csharp
public ScriptBuilder Call(string script)
```

`call` another mod script, by key; it comes back on `return`.

| Parameter | Type | Meaning |
|---|---|---|
| `script` | `string` | `name` or `mod-id:name`. |

**Returns:** the builder.

### `ScriptBuilder.GotoIf(Comparison, ScriptLabel)`

```csharp
public ScriptBuilder GotoIf(Comparison condition, ScriptLabel target)
```

`goto_if`: jumps to a label when the last comparison matches.

| Parameter | Type | Meaning |
|---|---|---|
| `condition` | `Comparison` | What the comparison must be. |
| `target` | `ScriptLabel` | The label. |

**Returns:** the builder.

### `ScriptBuilder.GotoIf(Comparison, string)`

```csharp
public ScriptBuilder GotoIf(Comparison condition, string script)
```

`goto_if` to another mod script, by key.

| Parameter | Type | Meaning |
|---|---|---|
| `condition` | `Comparison` | What the comparison must be. |
| `script` | `string` | `name` or `mod-id:name`. |

**Returns:** the builder.

### `ScriptBuilder.CallIf(Comparison, ScriptLabel)`

```csharp
public ScriptBuilder CallIf(Comparison condition, ScriptLabel target)
```

`call_if`: calls a label when the last comparison matches.

| Parameter | Type | Meaning |
|---|---|---|
| `condition` | `Comparison` | What the comparison must be. |
| `target` | `ScriptLabel` | The label. |

**Returns:** the builder.

### `ScriptBuilder.CallIf(Comparison, string)`

```csharp
public ScriptBuilder CallIf(Comparison condition, string script)
```

`call_if` another mod script, by key.

| Parameter | Type | Meaning |
|---|---|---|
| `condition` | `Comparison` | What the comparison must be. |
| `script` | `string` | `name` or `mod-id:name`. |

**Returns:** the builder.

### `ScriptBuilder.SetFlag(string)`

```csharp
public ScriptBuilder SetFlag(string flag)
```

`setflag`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |

**Returns:** the builder.

### `ScriptBuilder.ClearFlag(string)`

```csharp
public ScriptBuilder ClearFlag(string flag)
```

`clearflag`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |

**Returns:** the builder.

### `ScriptBuilder.CheckFlag(string)`

```csharp
public ScriptBuilder CheckFlag(string flag)
```

`checkflag`: sets the comparison result to the flag, for a following `goto_if` on 1 or 0.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |

**Returns:** the builder.

### `ScriptBuilder.GotoIfSet(string, ScriptLabel)`

```csharp
public ScriptBuilder GotoIfSet(string flag, ScriptLabel target)
```

`goto_if_set`: `checkflag`, then `goto_if TRUE`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |
| `target` | `ScriptLabel` | Where to jump when it's set. |

**Returns:** the builder.

### `ScriptBuilder.GotoIfUnset(string, ScriptLabel)`

```csharp
public ScriptBuilder GotoIfUnset(string flag, ScriptLabel target)
```

`goto_if_unset`: `checkflag`, then `goto_if FALSE`.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | A `FLAG_` name or a number. |
| `target` | `ScriptLabel` | Where to jump when it isn't set. |

**Returns:** the builder.

### `ScriptBuilder.SetVar(string, int)`

```csharp
public ScriptBuilder SetVar(string var, int value)
```

`setvar`: sets a var to a value.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `value` | `int` | 0 to 65535. |

**Returns:** the builder.

### `ScriptBuilder.AddVar(string, int)`

```csharp
public ScriptBuilder AddVar(string var, int value)
```

`addvar`: adds a value to a var. It wraps at 16 bits, as the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `value` | `int` | 0 to 65535. |

**Returns:** the builder.

### `ScriptBuilder.SubVar(string, int)`

```csharp
public ScriptBuilder SubVar(string var, int value)
```

`subvar`: subtracts a value from a var.

The game's `ScrCmd_subvar` reads `value` the way it reads a var ID (`ADMG_SCRIPT_VALUE`). From 0 to 0x3FFF, that
number is subtracted. From 0x4000, it names a var, and that var's value is subtracted; a var the game refuses stops
the script. `AddVar` and `SetVar` don't do this: they write their value as it is.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `value` | `int` | 0 to 0x3FFF to subtract that number; 0x4000 to 65535 for a var whose value is subtracted. |

**Returns:** the builder.

### `ScriptBuilder.CopyVar(string, string)`

```csharp
public ScriptBuilder CopyVar(string destination, string source)
```

`copyvar`: copies one var to another.

| Parameter | Type | Meaning |
|---|---|---|
| `destination` | `string` | The var to set. |
| `source` | `string` | The var to copy. |

**Returns:** the builder.

### `ScriptBuilder.CompareVar(string, int)`

```csharp
public ScriptBuilder CompareVar(string var, int value)
```

`compare_var_to_value`: compares a var with a value, for a following `goto_if` or `call_if`.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `value` | `int` | 0 to 65535. |

**Returns:** the builder.

### `ScriptBuilder.CompareVars(string, string)`

```csharp
public ScriptBuilder CompareVars(string var1, string var2)
```

`compare_var_to_var`: compares two vars.

| Parameter | Type | Meaning |
|---|---|---|
| `var1` | `string` | The first var. |
| `var2` | `string` | The second var. |

**Returns:** the builder.

### `ScriptBuilder.GotoIf(string, Comparison, int, ScriptLabel)`

```csharp
public ScriptBuilder GotoIf(string var, Comparison condition, int value, ScriptLabel target)
```

`compare_var_to_value`, then `goto_if`: jumps when `var condition value` holds.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `condition` | `Comparison` | The comparison. |
| `value` | `int` | 0 to 65535. |
| `target` | `ScriptLabel` | Where to jump. |

**Returns:** the builder.

### `ScriptBuilder.Lock()`

```csharp
public ScriptBuilder Lock()
```

`lock`: freezes the player and the object the player is talking to.

**Returns:** the builder.

### `ScriptBuilder.FacePlayer()`

```csharp
public ScriptBuilder FacePlayer()
```

`faceplayer`: turns the object the player is talking to toward the player.

**Returns:** the builder.

### `ScriptBuilder.Release()`

```csharp
public ScriptBuilder Release()
```

`release`: undoes [`Lock`](#scriptbuilderlock).

**Returns:** the builder.

### `ScriptBuilder.LockAll()`

```csharp
public ScriptBuilder LockAll()
```

`lockall`: freezes every object.

**Returns:** the builder.

### `ScriptBuilder.ReleaseAll()`

```csharp
public ScriptBuilder ReleaseAll()
```

`releaseall`: undoes [`LockAll`](#scriptbuilderlockall).

**Returns:** the builder.

### `ScriptBuilder.LoadWord(int, uint)`

```csharp
public ScriptBuilder LoadWord(int index, uint value)
```

`loadword`: puts a 32-bit value in one of the script context's data words, `data[index]`.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | 0 to 3. |
| `value` | `uint` | The value. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` for an `index` outside 0 to 3.

### `ScriptBuilder.LoadText(int, string)`

```csharp
public ScriptBuilder LoadText(int index, string text)
```

`loadword` with the address of message text, placed after the script's code.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | 0 to 3. |
| `text` | `string` | The text. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` for an `index` outside 0 to 3.

### `ScriptBuilder.CallStd(byte)`

```csharp
public ScriptBuilder CallStd(byte function)
```

`callstd`: calls one of the standard scripts, `gStdScripts[function]`.

| Parameter | Type | Meaning |
|---|---|---|
| `function` | `byte` | Its index, such as a [`MessageBox`](ScriptEncoding.md#messagebox) value. |

**Returns:** the builder.

### `ScriptBuilder.MsgBox(string, MessageBox)`

```csharp
public ScriptBuilder MsgBox(string text, MessageBox type = Default)
```

`msgbox`: `loadword 0, text`, then `callstd type`.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |
| `type` | `MessageBox` | Which standard message box. |

**Returns:** the builder.

**Default:** `type` is `MessageBox.Default`.

### `ScriptBuilder.Message(string)`

```csharp
public ScriptBuilder Message(string text)
```

`message`: starts showing text. Follow it with [`WaitMessage`](#scriptbuilderwaitmessage).

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the builder.

### `ScriptBuilder.WaitMessage()`

```csharp
public ScriptBuilder WaitMessage()
```

`waitmessage`: waits until the text is shown.

**Returns:** the builder.

### `ScriptBuilder.CloseMessage()`

```csharp
public ScriptBuilder CloseMessage()
```

`closemessage`.

**Returns:** the builder.

### `ScriptBuilder.WaitButtonPress()`

```csharp
public ScriptBuilder WaitButtonPress()
```

`waitbuttonpress`.

**Returns:** the builder.

### `ScriptBuilder.WaitState()`

```csharp
public ScriptBuilder WaitState()
```

`waitstate`: stops the script until the game enables it again (`ScriptContext_Enable`), as a menu does when it closes.
Right after a command that already waits (a `special` of a waiting function, `callnative ..., waitstate=1`, or one of
the warp commands) it writes nothing, as the assembler ignores it there.

**Returns:** the builder.

### `ScriptBuilder.CallNative(ScriptNative)`

```csharp
public ScriptBuilder CallNative(ScriptNative native)
```

`callnative`: calls a C# function of yours, made with [`GameScripts.Native`](GameScripts.md#gamescriptsnativestring-actionscriptcall).

| Parameter | Type | Meaning |
|---|---|---|
| `native` | `ScriptNative` | The function. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `native` is null.

### `ScriptBuilder.CallNative(string, bool, bool)`

```csharp
public ScriptBuilder CallNative(string function, bool requestsEffects = false, bool waitState = false)
```

`callnative function, requests_effects, waitstate`: calls one of the game's own script functions,
`void function(struct ScriptContext *)`, resolved in the running build when the scripts are placed. Operands the
function reads are written by the typed commands built on it.

| Parameter | Type | Meaning |
|---|---|---|
| `function` | `string` | The game function's name. |
| `requestsEffects` | `bool` | Set it as the game's macros do for a function that calls `Script_RequestEffects`. It adds `ROM_SIZE` to the address, so the game's effect analysis runs it. |
| `waitState` | `bool` | Whether a `waitstate` follows. |

**Returns:** the builder.

**Default:** both are `false`.

**Warnings.** Throws `NotSupportedException` if the build's descriptor has no such function, and `ArgumentException`
if it isn't one a script can call: it takes other parameters, or the name means static functions of several files.

### `ScriptBuilder.Special(string)`

```csharp
public ScriptBuilder Special(string function)
```

`special function`: calls a function of the build's specials table (`data/specials.inc`) by name. Its number is filled
in when the scripts are placed. A special the game marks as waiting (`waitstate=1`) is followed by a `waitstate`, as the
macro writes it.

| Parameter | Type | Meaning |
|---|---|---|
| `function` | `string` | The function's name. |

**Returns:** the builder.

**Warnings.** Throws `NotSupportedException` if the build's descriptor has no such function, and `ArgumentException`
if it takes parameters, which no special does, or if the name means static functions of several files. A function the specials table doesn't hold stops the script from being
placed, as the game starts.

### `ScriptBuilder.SpecialVar(string, string)`

```csharp
public ScriptBuilder SpecialVar(string output, string function)
```

`specialvar output, function`: [`Special`](#scriptbuilderspecialstring), with the function's result put in a var.

| Parameter | Type | Meaning |
|---|---|---|
| `output` | `string` | The var for the result. |
| `function` | `string` | The function's name. |

**Returns:** the builder.

**Warnings.** The same exceptions as `Special`.

### `ScriptBuilder.SetVarWord(string, uint)`

```csharp
public ScriptBuilder SetVarWord(string var, uint value)
```

`setvarword`: sets a var to a 32-bit value (`callnative ScrCmd_setvarword, requests_effects=1`). An added item's ID is
filled in when the scripts are linked, as a 32-bit word, so it reaches a command through a var set with
[`SetVarWord(string, ContentRef)`](#scriptbuildersetvarwordstring-contentref).

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `value` | `uint` | The value. |

**Returns:** the builder.

### `ScriptBuilder.SetVarWord(string, ContentRef)`

```csharp
public ScriptBuilder SetVarWord(string var, ContentRef item)
```

`setvarword` with an item's ID. An added item gets its composed ID when the scripts are linked.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | A `VAR_` name or a number. |
| `item` | `ContentRef` | The item. |

**Returns:** the builder.

**Warnings.** An item that doesn't resolve, or resolves to `ITEM_NONE`, stops the script from being placed.

### `ScriptBuilder.Warp(ContentRef, int, int, int)`

```csharp
public ScriptBuilder Warp(ContentRef map, int warpId = -1, int x = -1, int y = -1)
```

`warp map, warp, x, y`: fades out and warps the player through the game's own warp. Music, weather and the map's
scripts behave as they do for any warp. A `waitstate` follows, as the game's own scripts write it, because the script
mustn't end while the warp runs.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `ContentRef` | A base map (`MAP_ROUTE101`) or one a mod added, resolved to its `MapId` when the scripts are linked. |
| `warpId` | `int` | The warp to arrive on, 0 to 254, or −1 to arrive at `x`, `y`. |
| `x` | `int` | The arrival x coordinate, 0 to 32767, or −1. |
| `y` | `int` | The arrival y coordinate, 0 to 32767, or −1. |

**Returns:** the builder.

**Default:** all three are −1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a warp ID or coordinate out of range.

### `ScriptBuilder.WarpSilent(ContentRef, int, int, int)`

```csharp
public ScriptBuilder WarpSilent(ContentRef map, int warpId = -1, int x = -1, int y = -1)
```

`warpsilent`: [`Warp`](#scriptbuilderwarpcontentref-int-int-int) without the warp sound. A `waitstate` follows, as
for `Warp`.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `ContentRef` | The map. |
| `warpId` | `int` | The warp, 0 to 254, or −1. |
| `x` | `int` | The x coordinate, 0 to 32767, or −1. |
| `y` | `int` | The y coordinate, 0 to 32767, or −1. |

**Returns:** the builder.

**Default:** all three are −1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a warp ID or coordinate out of range.

### `ScriptBuilder.WarpDoor(ContentRef, int, int, int)`

```csharp
public ScriptBuilder WarpDoor(ContentRef map, int warpId = -1, int x = -1, int y = -1)
```

`warpdoor`: [`Warp`](#scriptbuilderwarpcontentref-int-int-int) with the door's closing animation. A `waitstate`
follows, as for `Warp`.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `ContentRef` | The map. |
| `warpId` | `int` | The warp, 0 to 254, or −1. |
| `x` | `int` | The x coordinate, 0 to 32767, or −1. |
| `y` | `int` | The y coordinate, 0 to 32767, or −1. |

**Returns:** the builder.

**Default:** all three are −1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a warp ID or coordinate out of range.

### `ScriptBuilder.SetSpeaker(string)`

```csharp
public ScriptBuilder SetSpeaker(string text)
```

`setspeaker` with text: the next message has a name box showing it (`callnative SetSpeaker`). The text is placed after
the code like message text, so it lasts as long as the script. `release`, `releaseall` and `closemessage` end the
speaker.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The name to show. |

**Returns:** the builder.

### `ScriptBuilder.SetSpeaker(SpeakerName)`

```csharp
public ScriptBuilder SetSpeaker(SpeakerName name)
```

`setspeaker SP_NAME_...`: a built-in name from `gSpeakerNamesTable`, or [`SpeakerName.None`](#speakername) for no box.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `SpeakerName` | The name. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value that isn't a `SpeakerName`.

### `ScriptBuilder.SetSpeaker(Speaker)`

```csharp
public ScriptBuilder SetSpeaker(Speaker speaker)
```

`setspeaker` with a mod's speaker, made with [`GameSpeakers.Define`](../Speakers.md#gamespeakersdefinestring-string).
The speaker's ID is read now, while the script is built, and reading it gives out every speaker's ID, after which no
mod can define a speaker. See [speakers](https://github.com/WeAreAllYokoi/eesdk/wiki/Speakers#define-speakers-before-any-script-that-uses-one).

| Parameter | Type | Meaning |
|---|---|---|
| `speaker` | `Speaker` | The speaker. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `speaker` is null.

### `ScriptBuilder.ShowItemDescription()`

```csharp
public ScriptBuilder ShowItemDescription()
```

`showitemdescription`: shows the description header and icon of the item in `VAR_0x8006`, as the build's
`OW_SHOW_ITEM_DESCRIPTIONS` setting selects. When that's off, it shows nothing. Pair it with
[`HideItemDescription`](#scriptbuilderhideitemdescription).

**Returns:** the builder.

### `ScriptBuilder.ShowBerryDescription()`

```csharp
public ScriptBuilder ShowBerryDescription()
```

`showberrydescription`: [`ShowItemDescription`](#scriptbuildershowitemdescription) as berry scripts write it.

**Returns:** the builder.

### `ScriptBuilder.HideItemDescription()`

```csharp
public ScriptBuilder HideItemDescription()
```

`hideitemdescription`: removes what `ShowItemDescription` showed.

**Returns:** the builder.

### `ScriptBuilder.WaitMovement(int)`

```csharp
public ScriptBuilder WaitMovement(int localId)
```

`waitmovement localId`: waits until the object's movement ends.

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The object's local ID, or an `OBJ_EVENT_ID_` value. |

**Returns:** the builder.

### `ScriptBuilder.ApplyMovement(int, IReadOnlyList<int>)`

```csharp
public ScriptBuilder ApplyMovement(int localId, IReadOnlyList<int> actions)
```

`applymovement localId, movements`: the object runs these steps. The closing `step_end` is added for you. Wait for it
with [`WaitMovement`](#scriptbuilderwaitmovementint).

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The object's local ID, or an `OBJ_EVENT_ID_` value such as the follower NPC's. |
| `actions` | `IReadOnlyList<int>` | `MOVEMENT_ACTION_` values, each 0 to 255. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `actions` is null, and `NotSupportedException` if the build doesn't
name `MOVEMENT_ACTION_STEP_END`.

### `ScriptBuilder.HideFollower(int)`

```csharp
public ScriptBuilder HideFollower(int wait = 1)
```

`hidefollower wait`: puts the following Pokémon away.

| Parameter | Type | Meaning |
|---|---|---|
| `wait` | `int` | The macro's wait operand. |

**Returns:** the builder.

**Default:** `wait` is 1.

### `ScriptBuilder.SetFollowerNpc(int, int, string?, int)`

```csharp
public ScriptBuilder SetFollowerNpc(int localId, int flags, string? script = null, int battlePartner = 0)
```

`setfollowernpc localId, flags, script, battlePartner`: an existing NPC starts following the player, after the
following Pokémon is put away. When there's already a follower NPC, nothing happens.

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The NPC's local ID, 0 to 255. |
| `flags` | `int` | `FNPC_` flags. |
| `script` | `string?` | A script key, run when the player talks to it. |
| `battlePartner` | `int` | Its battle partner number. |

**Returns:** the builder.

**Default:** no script, battle partner 0.

### `ScriptBuilder.CreateFollowerNpc(int, int, string?, int)`

```csharp
public ScriptBuilder CreateFollowerNpc(int graphicsId, int flags, string? script = null, int battlePartner = 0)
```

`createfollowernpc gfx, flags, script, battlePartner`: creates a new follower NPC with these graphics.

| Parameter | Type | Meaning |
|---|---|---|
| `graphicsId` | `int` | The graphics ID. |
| `flags` | `int` | `FNPC_` flags. |
| `script` | `string?` | A script key, run when the player talks to it. |
| `battlePartner` | `int` | Its battle partner number. |

**Returns:** the builder.

**Default:** no script, battle partner 0.

### `ScriptBuilder.DestroyFollowerNpc()`

```csharp
public ScriptBuilder DestroyFollowerNpc()
```

`destroyfollowernpc`: removes the follower NPC.

**Returns:** the builder.

### `ScriptBuilder.FaceFollowerNpc()`

```csharp
public ScriptBuilder FaceFollowerNpc()
```

`facefollowernpc`: the player and the follower NPC face each other.

**Returns:** the builder.

### `ScriptBuilder.HideFollowerNpc(int)`

```csharp
public ScriptBuilder HideFollowerNpc(int speed = 1)
```

`hidefollowernpc speed`: the follower NPC walks into the player and is hidden.

| Parameter | Type | Meaning |
|---|---|---|
| `speed` | `int` | 0 (slow) to 3 (faster). The operand is one byte, 0 to 255; the game treats anything above 3 as 3. |

**Returns:** the builder.

**Default:** `speed` is 1.

### `ScriptBuilder.CheckFollowerNpc()`

```csharp
public ScriptBuilder CheckFollowerNpc()
```

`checkfollowernpc`: sets `VAR_RESULT` to whether there's a follower NPC.

**Returns:** the builder.

### `ScriptBuilder.UpdateFollowingMon()`

```csharp
public ScriptBuilder UpdateFollowingMon()
```

`updatefollowingmon`: updates the following Pokémon.

**Returns:** the builder.

### `ScriptBuilder.ChangeFollowerBattler(int)`

```csharp
public ScriptBuilder ChangeFollowerBattler(int battlePartner)
```

`changefollowerbattler battlePartner`: sets the follower NPC's battle partner.

| Parameter | Type | Meaning |
|---|---|---|
| `battlePartner` | `int` | The battle partner number. |

**Returns:** the builder.

### `ScriptBuilder.SetStaticOutbreak(int, bool)`

```csharp
public ScriptBuilder SetStaticOutbreak(int outbreak, bool noReplacement = true)
```

`setstaticoutbreak outbreakIndex, noReplacement`: starts one of the build's own outbreaks.

| Parameter | Type | Meaning |
|---|---|---|
| `outbreak` | `int` | An `OUTBREAK_ID_` value. |
| `noReplacement` | `bool` | Whether it fails while another outbreak is active. |

**Returns:** the builder.

**Default:** `noReplacement` is `true`.

### `ScriptBuilder.SetDynamicOutbreak(int, int, int, int, int, int, int, int, int, bool)`

```csharp
public ScriptBuilder SetDynamicOutbreak(int species, int level, int move1, int move2, int move3, int move4, int probability, int daysLeft, int map, bool noReplacement = true)
```

`setdynamicoutbreak`: starts the outbreak described.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `int` | The species. |
| `level` | `int` | The level. |
| `move1` | `int` | The first move. |
| `move2` | `int` | The second move. |
| `move3` | `int` | The third move. |
| `move4` | `int` | The fourth move. |
| `probability` | `int` | How likely an encounter is the outbreak's species. |
| `daysLeft` | `int` | How many days it lasts. |
| `map` | `int` | The map. |
| `noReplacement` | `bool` | Whether it fails while another outbreak is active. |

**Returns:** the builder.

**Default:** `noReplacement` is `true`.

### `ScriptBuilder.EditOutbreak(int?, int?, int?, int?, int?, int?, int?, int?, int?)`

```csharp
public ScriptBuilder EditOutbreak(int? species = null, int? level = null, int? move1 = null, int? move2 = null, int? move3 = null, int? move4 = null, int? probability = null, int? daysLeft = null, int? map = null)
```

`editoutbreak`: changes the active outbreak. A value left out keeps what the outbreak has, through the macro's
defaults: `SPECIES_NONE`, level 0, `MOVES_COUNT` for each move, probability `0xFF`, `0x3FFF` days and `MAP_UNDEFINED`.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `int?` | The species. |
| `level` | `int?` | The level. |
| `move1` | `int?` | The first move. |
| `move2` | `int?` | The second move. |
| `move3` | `int?` | The third move. |
| `move4` | `int?` | The fourth move. |
| `probability` | `int?` | The probability. |
| `daysLeft` | `int?` | How many days it lasts. |
| `map` | `int?` | The map. |

**Returns:** the builder.

**Default:** every value is `null`, which keeps the outbreak's own.

### `ScriptBuilder.ClearActiveOutbreak()`

```csharp
public ScriptBuilder ClearActiveOutbreak()
```

`clearactiveoutbreak`: ends the active outbreak (`editoutbreak daysLeft=0`).

**Returns:** the builder.

### `ScriptBuilder.StartOutbreak(int?, bool, int?, int?, int?, int?, int?, int?, int?, int?, int?)`

```csharp
public ScriptBuilder StartOutbreak(int? outbreak = null, bool noReplacement = true, int? species = null, int? level = null, int? move1 = null, int? move2 = null, int? move3 = null, int? move4 = null, int? probability = null, int? daysLeft = null, int? map = null)
```

`startoutbreak`. With `outbreak`, it starts that outbreak changed by the values given (`setstaticoutbreak`, then
`editoutbreak`). Without it, it starts an outbreak of those values (`setdynamicoutbreak`).

| Parameter | Type | Meaning |
|---|---|---|
| `outbreak` | `int?` | An `OUTBREAK_ID_` value, or `null`. |
| `noReplacement` | `bool` | Whether it fails while another outbreak is active. |
| `species` | `int?` | The species. |
| `level` | `int?` | The level. |
| `move1` | `int?` | The first move. |
| `move2` | `int?` | The second move. |
| `move3` | `int?` | The third move. |
| `move4` | `int?` | The fourth move. |
| `probability` | `int?` | The probability. |
| `daysLeft` | `int?` | How many days it lasts. |
| `map` | `int?` | The map. |

**Returns:** the builder.

**Default:** no outbreak, `noReplacement` `true`, and the values as for [`EditOutbreak`](#scriptbuildereditoutbreakint-int-int-int-int-int-int-int-int).

### `ScriptBuilder.CheckHasActiveOutbreak()`

```csharp
public ScriptBuilder CheckHasActiveOutbreak()
```

`checkhasactiveoutbreak`: sets `VAR_RESULT` to whether an outbreak is active.

**Returns:** the builder.

### `ScriptBuilder.GetMassOutbreakData(string, int)`

```csharp
public ScriptBuilder GetMassOutbreakData(string var, int dataField)
```

`getmassoutbreakdata var, dataField`: puts a field of the active outbreak in a var.

| Parameter | Type | Meaning |
|---|---|---|
| `var` | `string` | The var for the value. |
| `dataField` | `int` | An `OUTBREAK_DATA_` value. |

**Returns:** the builder.

### `ScriptBuilder.CallGameScript(string)`

```csharp
public ScriptBuilder CallGameScript(string label)
```

`call` one of the game's own scripts by its label, such as `EventSnippet_RevealTrainer` or
`Common_EventScript_OutOfCenterPartyHeal`. It's resolved in the running build when the scripts are placed. It comes
back on the game script's `return`; a game script that ends with `end` ends yours too.

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `string` | The game script's label. |

**Returns:** the builder.

**Warnings.** A label the build doesn't have stops the script from being placed.

### `ScriptBuilder.GotoGameScript(string)`

```csharp
public ScriptBuilder GotoGameScript(string label)
```

`goto` one of the game's own scripts by its label.

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `string` | The game script's label. |

**Returns:** the builder.

### `ScriptBuilder.Call(TrainerSnippet)`

```csharp
public ScriptBuilder Call(TrainerSnippet snippet)
```

`call` one of the game's trainer battle snippets.

| Parameter | Type | Meaning |
|---|---|---|
| `snippet` | `TrainerSnippet` | The snippet. See [`TrainerSnippet`](TrainerBattles.md#trainersnippet). |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value that isn't a `TrainerSnippet`.

### `ScriptBuilder.TrainerBattle(TrainerBattle)`

```csharp
public ScriptBuilder TrainerBattle(TrainerBattle battle)
```

`trainerbattle`: writes the 44 operand bytes of `struct _TrainerBattleParameter`, as `asm/macros/event.inc` writes them.
The game builds the battle's steps from them: lock, face the player, reveal, music, intro, the battle, and the defeat
or post-battle script. A composer of [`GameTrainerScripts`](TrainerScripts.md#gametrainerscripts) may change those
steps. With [`ContinueScript`](TrainerBattles.md#trainerbattlecontinuescript), the commands written after this one run
after the battle is won; otherwise the battle ends the script. The commands after it also run, with no battle, when the
trainer is beaten already and it isn't a rematch, or for a rematch the trainer isn't ready for or that has no rematch
team. Write the trainer's "after battle" lines there.

| Parameter | Type | Meaning |
|---|---|---|
| `battle` | `TrainerBattle` | The battle. See [`TrainerBattle`](TrainerBattles.md#trainerbattle). |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `battle` is null, `ArgumentOutOfRangeException` if a local ID isn't 0
to 255, and `NotSupportedException` if the build's `_TrainerBattleParameter` isn't the 44 bytes the SDK writes. A trainer that doesn't resolve stops the script
from being placed.

### `ScriptBuilder.StartMultiBattle(MultiBattle, ScriptLabel)`

```csharp
public ScriptBuilder StartMultiBattle(MultiBattle battle, ScriptLabel refused)
```

Starts a multi battle and waits for it, as upstream's `multi_fixed_2_vs_2` and `multi_fixed_2_vs_1` do.

It writes `special SavePlayerParty`, the start, `waitstate`, the frontier party save and `special LoadPlayerParty`.
The start is checked first (`callnative ADMG_ScriptStartMultiBattle`). If the game refuses it, nothing starts, the
party is restored, and the script goes to `refused` with a [`MultiBattleRefusal`](MultiBattles.md#multibattlerefusal)
in `VAR_RESULT`. After a battle, `VAR_RESULT` is its outcome (`B_OUTCOME_*`).

| Parameter | Type | Meaning |
|---|---|---|
| `battle` | `MultiBattle` | The battle. See [`MultiBattle`](MultiBattles.md#multibattle). |
| `refused` | `ScriptLabel` | Where to go if the game refuses to start it. |

**Returns:** the builder.

**Warnings.** A multi battle never blacks the player out and sets no defeat flags, so the script decides what follows.
It overwrites `VAR_0x8004` (for the frontier party save) and, once the battle starts, `VAR_0x8005` (the battle type).
Throws `ArgumentOutOfRangeException` for a format that isn't a `MultiBattleFormat`, `ArgumentNullException` if
`battle` is null, and `NotSupportedException` if the build lacks `FRONTIER_UTIL_FUNC_SAVE_PARTY`.

### `ScriptBuilder.PokenavCall(string)`

```csharp
public ScriptBuilder PokenavCall(string text)
```

`pokenavcall text`: the PokéNav call window shows the text. Follow it with [`WaitMessage`](#scriptbuilderwaitmessage),
as the game's own scripts do. Text that starts with a speaker, or a `SetSpeaker` before it, shows a PokéNav-style name
box.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the builder.

### `ScriptBuilder.Delay(int)`

```csharp
public ScriptBuilder Delay(int frames)
```

`delay`: waits a number of frames.

| Parameter | Type | Meaning |
|---|---|---|
| `frames` | `int` | 0 to 65535. |

**Returns:** the builder.

### `ScriptBuilder.PlaySe(int)`

```csharp
public ScriptBuilder PlaySe(int song)
```

`playse`: plays a sound effect.

| Parameter | Type | Meaning |
|---|---|---|
| `song` | `int` | An `SE_` song number. |

**Returns:** the builder.

### `ScriptBuilder.WaitSe()`

```csharp
public ScriptBuilder WaitSe()
```

`waitse`: waits until the sound effect ends.

**Returns:** the builder.

### `ScriptBuilder.Pokemart(IEnumerable<ContentRef>)`

```csharp
public ScriptBuilder Pokemart(IEnumerable<ContentRef> items)
```

`pokemart`: opens the ordinary shop with these items, in this order. The script stops here and goes on when the player
leaves the shop.

The list is placed after the script's texts, as the build's own mart lists are: word aligned, one 4-byte item ID each,
then `ITEM_NONE`. Added items get their composed IDs when the scripts are linked.

| Parameter | Type | Meaning |
|---|---|---|
| `items` | `IEnumerable<ContentRef>` | The items. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentNullException` if `items` is null, and `ArgumentException` if the list is empty. An item
that doesn't resolve, or resolves to `ITEM_NONE`,
stops the script from being placed.

### `ScriptBuilder.Pokemart(uint)`

```csharp
public ScriptBuilder Pokemart(uint nativeList)
```

`pokemart` with a list the game already has, such as `Pokemart_DefaultItemList`.

| Parameter | Type | Meaning |
|---|---|---|
| `nativeList` | `uint` | The list's address. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` if the address is 0.

### `ScriptBuilder.Build()`

```csharp
public ScriptProgram Build()
```

Finishes the script: every label placed, every text encoded. [`GameScripts.Define`](GameScripts.md#gamescriptsdefinestring-actionscriptbuilder)
calls this for you.

**Returns:** the built script.

**Warnings.** Throws `InvalidOperationException` if a label is used but never placed.

### `ScriptBuilder.GiveItem(int, int)`

```csharp
public ScriptBuilder GiveItem(int item, int quantity = 1)
```

`giveitem`: gives the player items, with the game's "obtained" message. It writes what the macro writes:
`setorcopyvar VAR_0x8000, item`, `setorcopyvar VAR_0x8001, quantity`, then `callstd STD_OBTAIN_ITEM`. `VAR_RESULT` is 0
when the bag had no room.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | An `ITEM_` ID, 0 to 0x3FFF. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |

**Returns:** the builder.

**Default:** `quantity` is 1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a negative value, and for a value of `0x4000` or more, which
`setorcopyvar` would read as a var. For an item a mod added, use [`GiveItem(ContentRef, int)`](#scriptbuildergiveitemcontentref-int).

### `ScriptBuilder.GiveItem(ContentRef, int)`

```csharp
public ScriptBuilder GiveItem(ContentRef item, int quantity = 1)
```

`giveitem` with a `ContentRef` item: writes `setvarword VAR_0x8000, item` in place of the first `setorcopyvar` (an added
item's ID is filled in when the scripts are linked, as a 32-bit word, which only `setvarword`'s 4-byte operand takes),
then `setorcopyvar VAR_0x8001, quantity` and `callstd STD_OBTAIN_ITEM`. `VAR_RESULT` is 0 when the bag had no room.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | The item. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |

**Returns:** the builder.

**Default:** `quantity` is 1.

**Warnings.** Throws `ArgumentOutOfRangeException` if `quantity` is negative or `0x4000` or more.

### `ScriptBuilder.CheckItem(int, int)`

```csharp
public ScriptBuilder CheckItem(int item, int quantity = 1)
```

`checkitem`: sets `VAR_RESULT` to 1 if the bag has at least `quantity` of `item`, else 0.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | An `ITEM_` ID, 0 to 0x3FFF. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |

**Returns:** the builder.

**Default:** `quantity` is 1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a negative value, or `0x4000` or more, which the command reads as a var.

### `ScriptBuilder.CheckItem(ContentRef, int, string)`

```csharp
public ScriptBuilder CheckItem(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005")
```

`checkitem` with a `ContentRef` item: sets `itemVar` with [`SetVarWord`](#scriptbuildersetvarwordstring-contentref)
and passes that var's ID to `checkitem`. `VAR_RESULT` is 1 if the bag has at least `quantity`, else 0.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | The item. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |
| `itemVar` | `string` | A `VAR_` name or number to hold the item ID. |

**Returns:** the builder.

**Default:** `quantity` is 1, `itemVar` is `"VAR_0x8005"`.

**Warnings.** Overwrites `itemVar`. Throws `ArgumentOutOfRangeException` if `quantity` is negative or `0x4000` or more.

### `ScriptBuilder.AddItem(int, int)`

```csharp
public ScriptBuilder AddItem(int item, int quantity = 1)
```

`additem`: adds `quantity` of `item` to the bag. `VAR_RESULT` is 1 on success, 0 if there was no room.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | An `ITEM_` ID, 0 to 0x3FFF. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |

**Returns:** the builder.

**Default:** `quantity` is 1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a negative value, or `0x4000` or more, which the command reads as a var.

### `ScriptBuilder.AddItem(ContentRef, int, string)`

```csharp
public ScriptBuilder AddItem(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005")
```

`additem` with a `ContentRef` item: sets `itemVar` with [`SetVarWord`](#scriptbuildersetvarwordstring-contentref)
and passes that var's ID to `additem`. `VAR_RESULT` is 1 on success, 0 if there was no room.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | The item. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |
| `itemVar` | `string` | A `VAR_` name or number to hold the item ID. |

**Returns:** the builder.

**Default:** `quantity` is 1, `itemVar` is `"VAR_0x8005"`.

**Warnings.** Overwrites `itemVar`. Throws `ArgumentOutOfRangeException` if `quantity` is negative or `0x4000` or more.

### `ScriptBuilder.RemoveItem(int, int)`

```csharp
public ScriptBuilder RemoveItem(int item, int quantity = 1)
```

`removeitem`: removes `quantity` of `item` from the bag. `VAR_RESULT` is 1 on success, 0 if the bag had fewer.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | An `ITEM_` ID, 0 to 0x3FFF. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |

**Returns:** the builder.

**Default:** `quantity` is 1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a negative value, or `0x4000` or more, which the command reads as a var.

### `ScriptBuilder.RemoveItem(ContentRef, int, string)`

```csharp
public ScriptBuilder RemoveItem(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005")
```

`removeitem` with a `ContentRef` item: sets `itemVar` with [`SetVarWord`](#scriptbuildersetvarwordstring-contentref)
and passes that var's ID to `removeitem`. `VAR_RESULT` is 1 on success, 0 if the bag had fewer.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | The item. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |
| `itemVar` | `string` | A `VAR_` name or number to hold the item ID. |

**Returns:** the builder.

**Default:** `quantity` is 1, `itemVar` is `"VAR_0x8005"`.

**Warnings.** Overwrites `itemVar`. Throws `ArgumentOutOfRangeException` if `quantity` is negative or `0x4000` or more.

### `ScriptBuilder.CheckItemSpace(int, int)`

```csharp
public ScriptBuilder CheckItemSpace(int item, int quantity = 1)
```

`checkitemspace`: sets `VAR_RESULT` to 1 if the bag has room for `quantity` of `item`, else 0.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `int` | An `ITEM_` ID, 0 to 0x3FFF. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |

**Returns:** the builder.

**Default:** `quantity` is 1.

**Warnings.** Throws `ArgumentOutOfRangeException` for a negative value, or `0x4000` or more, which the command reads as a var.

### `ScriptBuilder.CheckItemSpace(ContentRef, int, string)`

```csharp
public ScriptBuilder CheckItemSpace(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005")
```

`checkitemspace` with a `ContentRef` item: sets `itemVar` with [`SetVarWord`](#scriptbuildersetvarwordstring-contentref)
and passes that var's ID to `checkitemspace`. `VAR_RESULT` is 1 if the bag has room, else 0.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | The item. |
| `quantity` | `int` | How many, 0 to 0x3FFF. |
| `itemVar` | `string` | A `VAR_` name or number to hold the item ID. |

**Returns:** the builder.

**Default:** `quantity` is 1, `itemVar` is `"VAR_0x8005"`.

**Warnings.** Overwrites `itemVar`. Throws `ArgumentOutOfRangeException` if `quantity` is negative or `0x4000` or more.

### `ScriptBuilder.CheckMoney(uint)`

```csharp
public ScriptBuilder CheckMoney(uint amount)
```

`checkmoney`: sets `VAR_RESULT` to 1 if the player has at least `amount` money, else 0.

| Parameter | Type | Meaning |
|---|---|---|
| `amount` | `uint` | The amount to check. |

**Returns:** the builder.

### `ScriptBuilder.RemoveMoney(uint)`

```csharp
public ScriptBuilder RemoveMoney(uint amount)
```

`removemoney`: subtracts `amount` from the player's money, clamped at 0.

| Parameter | Type | Meaning |
|---|---|---|
| `amount` | `uint` | The amount to subtract. |

**Returns:** the builder.

### `ScriptBuilder.AddMoney(uint)`

```csharp
public ScriptBuilder AddMoney(uint amount)
```

`addmoney`: adds `amount` to the player's money, clamped at `MAX_MONEY`.

| Parameter | Type | Meaning |
|---|---|---|
| `amount` | `uint` | The amount to add. |

**Returns:** the builder.

### `ScriptBuilder.ShowMoneyBox(int, int)`

```csharp
public ScriptBuilder ShowMoneyBox(int x = 0, int y = 0)
```

`showmoneybox`: opens the money box at (`x`, `y`), the tile of the box's top-left border corner; the game's 10x2-tile
money window opens inside its border at `x + 1`, `y + 1`.

| Parameter | Type | Meaning |
|---|---|---|
| `x` | `int` | Tile x of the top-left border corner, 0 to 255. |
| `y` | `int` | Tile y of the top-left border corner, 0 to 255. |

**Returns:** the builder.

**Default:** `x` and `y` are 0.

**Warnings.** Throws `ArgumentOutOfRangeException` if `x` or `y` is outside 0 to 255.

### `ScriptBuilder.HideMoneyBox()`

```csharp
public ScriptBuilder HideMoneyBox()
```

`hidemoneybox`: closes the money box opened by [`ShowMoneyBox`](#scriptbuildershowmoneyboxint-int).

**Returns:** the builder.

### `ScriptBuilder.UpdateMoneyBox()`

```csharp
public ScriptBuilder UpdateMoneyBox()
```

`updatemoneybox`: refreshes the money box opened by [`ShowMoneyBox`](#scriptbuildershowmoneyboxint-int).

**Returns:** the builder.

### `ScriptBuilder.FadeScreen(ScreenFade)`

```csharp
public ScriptBuilder FadeScreen(ScreenFade mode)
```

`fadescreen`: fades the screen to or from black or white and waits until the fade finishes (`gPaletteFade.active`).

| Parameter | Type | Meaning |
|---|---|---|
| `mode` | `ScreenFade` | The fade direction and colour. |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value that isn't a `ScreenFade`.

### `ScriptBuilder.FadeScreen(ScreenFade, int)`

```csharp
public ScriptBuilder FadeScreen(ScreenFade mode, int speed)
```

`fadescreenspeed`: fades the screen and waits until the fade finishes (`gPaletteFade.active`).

| Parameter | Type | Meaning |
|---|---|---|
| `mode` | `ScreenFade` | The fade direction and colour. |
| `speed` | `int` | Frames to wait between the fade's steps: 0 is `fadescreen`'s own pace, and larger is slower (0 to 127). |

**Returns:** the builder.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value that isn't a `ScreenFade`, or a `speed` outside 0 to 127.

## `ScriptLabel`

```csharp
public readonly record struct ScriptLabel
```

A place in the script being built, for `goto` and `call`. Make one with [`ScriptBuilder.Label`](#scriptbuilderlabelstring)
or `DefineLabel`.

### `ScriptLabel(int, string)`

```csharp
public ScriptLabel(int Index, string Name)
```

A label. Use the builder's methods rather than making one yourself: a label only works with the builder that made it.

| Parameter | Type | Meaning |
|---|---|---|
| `Index` | `int` | Its index in its builder. |
| `Name` | `string` | Its name, for messages. |

### `ScriptLabel.Index`

```csharp
public int Index { get; init; }
```

The label's index in its builder.

Set when the object is created (`init`), read-only after that.

### `ScriptLabel.Name`

```csharp
public string Name { get; init; }
```

The label's name, for messages.

Set when the object is created (`init`), read-only after that.

## `ScriptNative`

```csharp
public sealed class ScriptNative
```

A C# function scripts call with `callnative`, made with [`GameScripts.Native`](GameScripts.md#gamescriptsnativestring-actionscriptcall).

### `ScriptNative.Owner`

```csharp
public string Owner { get; }
```

The ID of the mod it belongs to.

Read-only.

### `ScriptNative.Name`

```csharp
public string Name { get; }
```

Its name, for messages.

Read-only.

### `ScriptNative.Address`

```csharp
public uint Address { get; }
```

Its guest address, with the Thumb bit set: what `callnative` carries.

Read-only.

### `ScriptNative.ToString()`

```csharp
public override string ToString()
```

The function, for logs.

**Returns:** `owner:name (0x<address>)`.

## `ScriptProgram`

```csharp
public sealed class ScriptProgram
```

One built script: its code and texts as one image, with the places that need its own address (labels, texts) and the
places that need other things' addresses or IDs (scripts by key, items, maps, trainers, game functions).
[`Link`](#scriptprogramlinkuint-funccontentkey-uint-funccontentref-uint-scriptgamefunctions-funccontentref-uint-funccontentref-uint)
writes the final bytes once it's placed. The script registry does that for mods' scripts.

### `ScriptProgram.Items`

```csharp
public IReadOnlyList<ContentRef> Items { get; }
```

The items it names: `setvarword` items, then its shop lists in list order. They're resolved to IDs when it's linked.

Read-only.

### `ScriptProgram.Maps`

```csharp
public IReadOnlyList<ContentRef> Maps { get; }
```

The maps it warps to, resolved to `MapId`s when it's linked.

Read-only.

### `ScriptProgram.GameFunctions`

```csharp
public IReadOnlyList<string> GameFunctions { get; }
```

The game functions it calls with `callnative` or `special`, each once. They're resolved in the running build when it's
linked.

Read-only.

### `ScriptProgram.GameScripts`

```csharp
public IReadOnlyList<string> GameScripts { get; }
```

The game's own scripts it calls or jumps to by label, each once. They're resolved in the running build when it's
linked.

Read-only.

### `ScriptProgram.Trainers`

```csharp
public IReadOnlyList<ContentRef> Trainers { get; }
```

The trainers its `trainerbattle` commands name. They're resolved to IDs when it's linked, added ones by their composed
IDs.

Read-only.

### `ScriptProgram.Length`

```csharp
public int Length { get; }
```

How many bytes it takes: code, texts and shop lists.

Read-only.

### `ScriptProgram.CodeLength`

```csharp
public int CodeLength { get; }
```

How many of those bytes are code.

Read-only.

### `ScriptProgram.References`

```csharp
public IReadOnlyList<ContentKey> References { get; }
```

The mod scripts it jumps to or calls, by key, each once.

Read-only.

### `ScriptProgram.Link(uint, Func<ContentKey, uint>, Func<ContentRef, uint>?, ScriptGameFunctions?, Func<ContentRef, uint>?, Func<ContentRef, uint>?)`

```csharp
public byte[] Link(uint address, Func<ContentKey, uint> resolve, Func<ContentRef, uint>? resolveItem = null, ScriptGameFunctions? functions = null, Func<ContentRef, uint>? resolveMap = null, Func<ContentRef, uint>? resolveTrainer = null)
```

The script's final bytes, placed at an address. The script registry calls this; a mod needs it only to place a script
itself.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | Where the script is placed. |
| `resolve` | `Func<ContentKey, uint>` | Gives other scripts' addresses, by key. |
| `resolveItem` | `Func<ContentRef, uint>?` | Gives items' IDs. |
| `functions` | `ScriptGameFunctions?` | Gives the game's functions and scripts. |
| `resolveMap` | `Func<ContentRef, uint>?` | Gives maps' IDs. |
| `resolveTrainer` | `Func<ContentRef, uint>?` | Gives trainers' IDs. |

**Returns:** the bytes.

**Default:** the resolvers after `resolve` are `null`.

**Warnings.** Throws `InvalidOperationException` if the script uses something whose resolver is `null`, or names an
item that resolves to `ITEM_NONE`. Throws `KeyNotFoundException` if a resolver doesn't know a script it refers to, or
the build lacks a function it calls. Throws `ArgumentNullException` if `resolve` is null.

## `SpeakerName`

```csharp
public enum SpeakerName
```

The built-in speaker names of `setspeaker`, the build's `enum SpeakerNames` (`include/constants/speaker_names.h`):
indices of `gSpeakerNamesTable`. The SDK's script fixture checks them against the build's assembler.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | `SP_NAME_NONE`: no name box on the next message. |
| `Mom` | 1 | `SP_NAME_MOM`. |
| `Player` | 2 | `SP_NAME_PLAYER`: the player's name. |
