# ScriptEncoding.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/ScriptEncoding.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

What the script builder needs from one build: its opcodes, comparison operators, flag and var IDs, and text encoding.

## `Comparison`

```csharp
public enum Comparison
```

A comparison of the script engine, the build's `enum ComparisonOperators`, as `goto_if` and `call_if` take it. The
byte each one assembles to comes from the build, through [`ScriptEncoding.ComparisonValue`](#scriptencodingcomparisonvaluecomparison).

| Value | Number | Meaning |
|---|---|---|
| `LessThan` | 0 | `LESS_THAN`. |
| `Equal` | 1 | `EQUAL`. |
| `GreaterThan` | 2 | `GREATER_THAN`. |
| `LessThanOrEqual` | 3 | `LESS_THAN_OR_EQUAL`. |
| `GreaterThanOrEqual` | 4 | `GREATER_THAN_OR_EQUAL`. |
| `NotEqual` | 5 | `NOT_EQUAL`. |

## `MessageBox`

```csharp
public enum MessageBox : byte
```

The standard message boxes of `msgbox`: the `MSGBOX_` values in `asm/macros/event.inc`, which index `gStdScripts`.
They're assembler constants, not C ones, so no descriptor carries them. The SDK's script fixture test checks them
against the build's assembler.

| Value | Number | Meaning |
|---|---|---|
| `Npc` | 2 | `MSGBOX_NPC`: locks, faces the player, shows the text, waits for a button and releases. |
| `Sign` | 3 | `MSGBOX_SIGN`: like `Npc`, without facing the player. |
| `Default` | 4 | `MSGBOX_DEFAULT`: shows the text and waits for a button. |
| `YesNo` | 5 | `MSGBOX_YESNO`: shows the text with a yes/no menu. `VAR_RESULT` is 1 for yes, 0 for no. |
| `AutoClose` | 6 | `MSGBOX_AUTOCLOSE`: shows the text, waits for a button and closes it. |

## `ScreenFade`

```csharp
public enum ScreenFade : byte
```

The fades of `fadescreen` and `fadescreenspeed` (`ScriptBuilder.FadeScreen`): the `FADE_` values in
`include/constants/field_weather.h`.

| Value | Number | Meaning |
|---|---|---|
| `FromBlack` | 0 | `FADE_FROM_BLACK`: fades the screen in from black. |
| `ToBlack` | 1 | `FADE_TO_BLACK`: fades the screen out to black. |
| `FromWhite` | 2 | `FADE_FROM_WHITE`: fades the screen in from white. |
| `ToWhite` | 3 | `FADE_TO_WHITE`: fades the screen out to white. |

## `ScriptEncoding`

```csharp
public sealed class ScriptEncoding
```

What the script builder needs from one build: its opcode values (`enum ScrOp`), its comparison operators, the flag and
var IDs its accessors accept, and its text encoding. Everything comes from the build's API descriptor and state
layout. Get it from [`GameScripts.Encoding`](GameScripts.md#gamescriptsencoding).

### `ScriptEncoding.Layout`

```csharp
public SdkLayout Layout { get; }
```

The build's layout the encoding comes from.

Read-only.

### `ScriptEncoding.HasTextEncoding`

```csharp
public bool HasTextEncoding { get; }
```

Whether the SDK has the build's text encoding, which scripts with messages need. Scripts without text work either way.

Read-only.

### `ScriptEncoding.For(SdkLayout)`

```csharp
public static ScriptEncoding For(SdkLayout layout)
```

The script encoding of a build.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `SdkLayout` | The build's layout. |

**Returns:** the encoding.

**Warnings.** Throws `NotSupportedException` if the build's descriptor has no script opcodes or comparison operators,
and `ArgumentNullException` if `layout` is null.

### `ScriptEncoding.Opcode(string)`

```csharp
public byte Opcode(string command)
```

The value of a script command.

| Parameter | Type | Meaning |
|---|---|---|
| `command` | `string` | The command's `SCR_OP_` name without the prefix, such as `GOTO_IF`. |

**Returns:** its opcode byte.

**Warnings.** Throws `NotSupportedException` if the build has no such command.

### `ScriptEncoding.ComparisonValue(Comparison)`

```csharp
public byte ComparisonValue(Comparison comparison)
```

The byte a comparison assembles to in this build.

| Parameter | Type | Meaning |
|---|---|---|
| `comparison` | `Comparison` | The comparison. |

**Returns:** its byte.

**Warnings.** Throws `ArgumentOutOfRangeException` for a value outside [`Comparison`](#comparison). Throws
`KeyNotFoundException` if the build doesn't name the comparison, and `OverflowException` if its value doesn't fit a
byte.

### `ScriptEncoding.Flag(string)`

```csharp
public ushort Flag(string nameOrNumber)
```

A flag ID from a name or a number, checked to be one the game's accessors accept and to fit a script's 2-byte operand.

| Parameter | Type | Meaning |
|---|---|---|
| `nameOrNumber` | `string` | A `FLAG_` name, or a number in decimal or `0x` hex. |

**Returns:** the ID.

**Warnings.** Throws `ArgumentException` if `nameOrNumber` is null or blank, `KeyNotFoundException` for a name the
build doesn't have, and `ArgumentOutOfRangeException` for an ID that doesn't fit two bytes or that the game's accessors
refuse. Script operands are two bytes in every build, so a
wider ID is refused rather than cut down.

### `ScriptEncoding.Var(string)`

```csharp
public ushort Var(string nameOrNumber)
```

A var ID from a name or a number, checked as [`Flag(string)`](#scriptencodingflagstring) checks flags.

| Parameter | Type | Meaning |
|---|---|---|
| `nameOrNumber` | `string` | A `VAR_` name, or a number in decimal or `0x` hex. |

**Returns:** the ID.

**Warnings.** The same exceptions as `Flag(string)`.

### `ScriptEncoding.Flag(int)`

```csharp
public ushort Flag(int id)
```

Checks a flag ID: the game's accessors must accept it, and it must fit a script's 2-byte operand.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The flag ID. |

**Returns:** the ID.

**Warnings.** Throws `ArgumentOutOfRangeException` if it doesn't fit two bytes or the game refuses it.

### `ScriptEncoding.Var(int)`

```csharp
public ushort Var(int id)
```

Checks a var ID, as [`Flag(int)`](#scriptencodingflagint) checks flags.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The var ID. |

**Returns:** the ID.

**Warnings.** Throws `ArgumentOutOfRangeException` if it doesn't fit two bytes or the game refuses it.

### `ScriptEncoding.EncodeText(string)`

```csharp
public byte[] EncodeText(string text)
```

Encodes message text in the game's character set, ending it with `0xFF`.

It takes the characters of the build's charmap, `\n` (new line), `\l` (scroll a line), `\p` (new paragraph), `{PLAYER}`,
`{RIVAL}`, and `{STR_VAR_1}` to `{STR_VAR_3}`.

The three escapes are a backslash in the text followed by the letter, as in the decomp's own scripts, not C# escapes.
Write them in a verbatim string (`@"...\p..."`) or with a doubled backslash (`"...\\p..."`). In an ordinary C# string,
`"\p"` doesn't compile, and `"\n"` is a newline character, which isn't the same thing.

It also takes these control codes:

- `{COLOR c}`, `{HIGHLIGHT c}` and `{SHADOW c}`, with a colour name such as `RED`, or 0 to 15
- `{PAUSE n}`, with a frame count from 0 to 255
- `{SPEAKER n}`, with a speaker ID from 0 to 255, whose name box the message opens
- the `{FONT_...}` names, such as `{FONT_NARROW}`

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the encoded bytes, terminator included.

**Warnings.** Throws `ArgumentException` for anything else, including a `$` (the terminator's character) or an escape
other than the three above. Throws `NotSupportedException` if the SDK has no text encoding for the build
([`HasTextEncoding`](#scriptencodinghastextencoding)), and `ArgumentNullException` if `text` is null.

**Example:**

```csharp
byte[] bytes = game.Scripts.Encoding.EncodeText(@"Welcome, {PLAYER}!\pThe {COLOR RED}grove{COLOR DARK_GRAY} is north.");
```
