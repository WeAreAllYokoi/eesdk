# Codes.cs

Source: `src/EmeraldExpansion.Sdk/Codes.cs`. Namespace: `EmeraldExpansion.Sdk`.

Codes the player types on the game's code screen, such as a password that gives a reward. Mods register the codes, a
script opens the screen, and the SDK checks what the player entered. Get it from
[`ExpansionGame.Codes`](#expansiongamecodes).

## `CodeDefinition`

```csharp
public sealed record CodeDefinition
```

A code the player can enter, for [`GameCodes.Register`](#gamecodesregisterstring-codedefinition-actioncoderedemption).

### `CodeDefinition(string)`

```csharp
public CodeDefinition(string Code)
```

Describes a code. It isn't checked until it's registered.

| Parameter | Type | Meaning |
|---|---|---|
| `Code` | `string` | The text the player types. |

### `CodeDefinition.Code`

```csharp
public string Code { get; init; }
```

The text the player types: 1 to [`MaxLength`](#codedefinitionmaxlength) characters the code screen's keyboard has.
Those are the letters A to Z and a to z, the digits, the space, and `. , ! ? ♂ ♀ / - … “ ” ‘ '`. It can't start or
end with a space.

Set when the object is created (`init`), read-only after that.

### `CodeDefinition.MaxLength`

```csharp
public const int MaxLength = 11
```

The most characters the code screen takes, the build's `CODE_NAME_LENGTH`.

### `CodeDefinition.CaseSensitive`

```csharp
public bool CaseSensitive { get; init; }
```

Whether upper and lower case must match. When it's `false`, a to z match A to Z; no other character changes.

**Default:** `true`, as the game's own sample code check (`GetCodeFeedback`) compares exactly.

Set when the object is created (`init`), read-only after that.

### `CodeDefinition.OneTime`

```csharp
public bool OneTime { get; init; }
```

Whether the code works once per save. Entering it again in the same save gives `AlreadyRedeemed`, and nothing runs.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `CodeDefinition.Encode(ScriptEncoding)`

```csharp
public byte[] Encode(ScriptEncoding encoding)
```

The code in the game's text encoding, after checking that the code screen can produce it. Registering calls it.

| Parameter | Type | Meaning |
|---|---|---|
| `encoding` | `ScriptEncoding` | The game's text encoding, as [`GameScripts.Encoding`](Scripts/GameScripts.md#gamescriptsencoding) gives. |

**Returns:** one byte per character, without the end-of-text byte.

**Warnings.** Throws `ArgumentNullException` if `encoding` is null. Throws `ArgumentException` if the code is null,
empty or longer than `MaxLength`, starts or ends with a space, has a character the keyboard lacks, or doesn't encode
to one byte per character.

## `CodeEntryRequest`

```csharp
public sealed class CodeEntryRequest
```

A code entry asked for from C#, as [`GameCodes.RequestEntry`](#gamecodesrequestentry) returns it. Every property reads
its current state, from any thread.

### `CodeEntryRequest.State`

```csharp
public CodeEntryState State { get; }
```

Where the entry is. See [`CodeEntryState`](#codeentrystate).

Read-only.

### `CodeEntryRequest.Result`

```csharp
public CodeResult Result { get; }
```

What the entry gave, once [`State`](#codeentryrequeststate) is `Completed`. Before that, it's `NoMatch`.

Read-only.

### `CodeEntryRequest.Code`

```csharp
public ContentKey? Code { get; }
```

The registered code the player entered, or `null` if none matched. For `AlreadyRedeemed`, it's the code that was
already redeemed.

Read-only.

### `CodeEntryRequest.Failure`

```csharp
public Exception? Failure { get; }
```

What went wrong, once `State` is `Failed`; otherwise `null`.

Read-only.

## `CodeEntryState`

```csharp
public enum CodeEntryState
```

Where a [`RequestEntry`](#gamecodesrequestentry) is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field. |
| `Open` | 1 | The entry script has started: the code screen is open, or about to open. |
| `Completed` | 2 | The player entered a code and it was checked. See [`Result`](#codeentryrequestresult). |
| `Failed` | 3 | The entry script couldn't start, or the code's handler threw. See [`Failure`](#codeentryrequestfailure). |
| `Cancelled` | 4 | The game was reset before the player entered a code. |
| `Busy` | 5 | Another entry of your mod was still open when this one reached the field, so this one didn't open. |

## `CodeRedemption`

```csharp
public sealed class CodeRedemption
```

A code being redeemed, as the registering mod's handler gets it.

### `CodeRedemption.Context`

```csharp
public GuestContext Context { get; }
```

The game thread's context, for the SDK services that grant the reward, such as flags, vars and items.

Read-only.

### `CodeRedemption.Code`

```csharp
public ContentKey Code { get; }
```

The registered code the player entered.

Read-only.

## `CodeResult`

```csharp
public enum CodeResult
```

What entering a code gave. The SDK's check puts the number in `VAR_RESULT` for the script.

| Value | Number | Meaning |
|---|---|---|
| `NoMatch` | 0 | No registered code matches, or nothing was entered. |
| `Matched` | 1 | A registered code matched, and its handler ran. |
| `AlreadyRedeemed` | 2 | A one-time code this save has already redeemed; nothing ran. |

### `ExpansionGame.Codes`

```csharp
public GameCodes Codes { get; }
```

Codes the player enters on the game's code screen. See [`GameCodes`](#gamecodes).

Read-only.

## `GameCodes`

```csharp
public sealed class GameCodes
```

Codes the player enters on the game's own code screen.

1. Your mod registers its codes while it loads.
2. A script runs code entry. That's upstream Expansion's `special EnterCode`: the naming screen titled "Enter code:",
   which leaves what the player typed in `gStringVar2`.
3. The SDK compares what was typed with every loaded mod's codes, byte for byte. A match runs the registering mod's
   handler.
4. The script reads the [`CodeResult`](#coderesult) from `VAR_RESULT`, and branches on it.

The SDK only compares the entered text; it never decodes or runs it. The naming screen keeps nothing that's all
spaces, so entering nothing gives `NoMatch`.

One-time codes are remembered in the registering mod's
[save data](ExpansionGame.SaveData.md#expansiongamesavedata), so each save file can redeem them once.

Registered codes last until the game is closed: a soft reset keeps them, because mods don't load again after a reset.

**Example:**

```csharp
// While the mod loads
game.Codes.Register("bonus", new CodeDefinition("RARECANDY") { OneTime = true },
    redemption => game.Vars.Set(redemption.Context, 0x4001, 1));
game.Scripts.Define("code-desk", s => game.Codes.EnterCode(s.Lock())
    .GotoIf("VAR_RESULT", Comparison.Equal, (int)CodeResult.Matched, s.Label("ok"))
    .MsgBox("Nothing happened.").Release().End()
    .Mark(s.Label("ok")).MsgBox("The code worked!").Release().End());
```

### `GameCodes.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What code entry needs from the build: the function `EnterCode`, the `special` script command (`ScrCmd_special`) and
the specials table (`gSpecials`, `gSpecialsEnd`), and `gStringVar2`, the buffer the code screen fills.

Read-only.

### `GameCodes.Register(string, CodeDefinition, Action<CodeRedemption>?)`

```csharp
public ContentKey Register(string name, CodeDefinition definition, Action<CodeRedemption>? redeemed = null)
```

Registers a code of your mod, keyed `your-mod-id:name`. Call it while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The code's name within your mod. |
| `definition` | `CodeDefinition` | What the player types, and how it matches. |
| `redeemed` | `Action<CodeRedemption>?` | What to do when the player enters it, or `null` to do nothing but report the match. |

**Returns:** the code's key.

**When it fires:** `redeemed` runs on the game thread, inside the script's code check, each time a player enters the
code, or once per save for a [`OneTime`](#codedefinitiononetime) code. A one-time code is recorded as redeemed only
after `redeemed` returns.

**Default:** `redeemed` is `null`.

**Warnings.**

- Throws `ArgumentNullException` if `definition` is null, and `FormatException` if `name` isn't a valid content name.
- Throws the exceptions of [`Encode`](#codedefinitionencodescriptencoding) for a code the player couldn't enter.
- Throws `InvalidOperationException` if the build lacks [`Requirements`](#gamecodesrequirements), if your mod already
  has a code of this name, or if a code of any loaded mod would match the same entry. Two codes clash when they're
  equal, or equal apart from letter case when either of them ignores case.
- If `redeemed` throws, the game stops and names your mod, as for any script function.

### `GameCodes.EnterCode(ScriptBuilder)`

```csharp
public ScriptBuilder EnterCode(ScriptBuilder script)
```

Writes code entry into a script: `special EnterCode`, then `waitstate` until the player leaves the code screen, then
the SDK's check, which leaves a [`CodeResult`](#coderesult) in `VAR_RESULT`. Use it in a script your mod defines while
it loads.

| Parameter | Type | Meaning |
|---|---|---|
| `script` | `ScriptBuilder` | The script to write into. |

**Returns:** `script`, to write more.

**Warnings.** Throws `ArgumentNullException` if `script` is null.

### `GameCodes.CheckCode(ScriptBuilder)`

```csharp
public ScriptBuilder CheckCode(ScriptBuilder script)
```

Writes only the SDK's check of `gStringVar2`, for a script that opens the code screen itself.

| Parameter | Type | Meaning |
|---|---|---|
| `script` | `ScriptBuilder` | The script to write into. |

**Returns:** `script`, to write more.

**Warnings.** Throws `ArgumentNullException` if `script` is null.

### `GameCodes.Prepare()`

```csharp
public void Prepare()
```

Defines the script [`RequestEntry`](#gamecodesrequestentry) runs. Call it while your mod loads; calling it again does
nothing.

**Warnings.** Throws `InvalidOperationException` if the build lacks [`Requirements`](#gamecodesrequirements) or what
the field boundary needs, or if the game has already started. Throws `NotSupportedException` if the field boundary
needs the build's API descriptor and there's none, as
[`RequireCapability`](ExpansionGame.md#expansiongamerequirecapabilitystring) does.

### `GameCodes.RequestEntry()`

```csharp
public CodeEntryRequest RequestEntry()
```

Opens the code screen at the next idle field boundary, and reports what the player entered. While the screen is open,
the player can't move.

**Returns:** the request, `Queued`. See [`CodeEntryRequest`](#codeentryrequest).

**Warnings.** Throws `InvalidOperationException` if [`Prepare`](#gamecodesprepare) wasn't called while your mod
loaded.

One entry of your mod is open at a time. A request that reaches the field while another is still open ends as `Busy`
without opening the screen. A game reset ends a request that's still waiting or open as `Cancelled`.

### `GameCodes.Redeem(GuestContext, ReadOnlySpan<byte>)`

```csharp
public (CodeResult Result, ContentKey? Code) Redeem(GuestContext context, ReadOnlySpan<byte> entered)
```

Checks an entry from C#, as the script's check does with `gStringVar2`. A match runs the code's handler, and, for a
one-time code, records it as redeemed.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context, passed to the handler. |
| `entered` | `ReadOnlySpan<byte>` | The entry in the game's text encoding, without its end-of-text byte. |

**Returns:** the result, and the matching code's key, or `null` for `NoMatch`.

**Warnings.** The whole of `entered` is compared, so text that still ends in its end-of-text byte (`0xFF`) matches no
code. A handler that throws is passed on to you.
