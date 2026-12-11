# GameText

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

A build's text encoding, from its charmap. Get it from [`StateLayout.Text`](StateLayout.md#statelayouttext).

## `GameText`

```csharp
public sealed class GameText
```

The game's character encoding, from the build's charmap: one byte per character, with `0xFF` ending a string. It covers
plain characters only. Script messages, with their control codes, are encoded by the SDK's
[`ScriptEncoding`](../Scripts/ScriptEncoding.md).

### `GameText.End`

```csharp
public const byte End = 255
```

The byte that ends a string, `0xFF`.

Read-only.

### `GameText(Dictionary<char, byte>)`

```csharp
public GameText(Dictionary<char, byte> charmap)
```

An encoding from a charmap. The state layout makes the build's.

| Parameter | Type | Meaning |
|---|---|---|
| `charmap` | `Dictionary<char, byte>` | Each character's byte. |

### `GameText.Decode(ReadOnlySpan<byte>)`

```csharp
public string Decode(ReadOnlySpan<byte> bytes)
```

Decodes game text, up to the first `0xFF`. A byte the charmap has no character for, such as a control code, reads as
`?`. When several characters share a byte, the first in the charmap is used.

| Parameter | Type | Meaning |
|---|---|---|
| `bytes` | `ReadOnlySpan<byte>` | The text. |

**Returns:** the text.

### `GameText.TryEncode(char, byte)`

```csharp
public bool TryEncode(char c, out byte value)
```

The byte of one character, if the charmap has it.

| Parameter | Type | Meaning |
|---|---|---|
| `c` | `char` | The character. |
| `value` | `byte` | Set to its byte. |

**Returns:** `true` if the charmap has it.

### `GameText.Encode(string, int, int)`

```csharp
public byte[] Encode(string text, int length, int maxCharacters)
```

Encodes a name into exactly `length` bytes, ended and padded with `0xFF`. A name that fills all `length` bytes has no
`0xFF` at the end, as the game stores a full-length name.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The name. |
| `length` | `int` | How many bytes to return. |
| `maxCharacters` | `int` | The most characters it may have. |

**Returns:** the bytes.

**Warnings.** Throws `ArgumentException` if the name is empty, has more than `maxCharacters` or `length` characters, or
has a character the charmap can't write.
