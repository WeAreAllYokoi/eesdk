# ScriptGameFunctions.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/ScriptGameFunctions.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

How mods' scripts find the game's own functions and scripts in the running build.

## `ScriptGameFunctions`

```csharp
public sealed class ScriptGameFunctions
```

The game's own functions and scripts as the running build places them, for scripts that call them. It gives the
address `callnative` carries (with the Thumb bit set, as `.4byte func` assembles), the address `call` and `goto` carry
for one of the game's scripts, and the number `special` carries. That last one is found in the build's own specials
table (`gSpecials` to `gSpecialsEnd`, from `data/specials.inc`), by the function it holds.

The host makes one for the [`ScriptRegistry`](ScriptRegistry.md#scriptregistry); a mod rarely needs its own.

### `ScriptGameFunctions.RomSize`

```csharp
public const uint RomSize = 33554432
```

`ROM_SIZE` (`0x02000000`, from `constants/gba_constants.inc`): what `requests_effects=1` adds to a function's address
in the specials table.

Read-only.

### `ScriptGameFunctions(Func<string, uint?>, Func<uint, uint>)`

```csharp
public ScriptGameFunctions(Func<string, uint?> address, Func<uint, uint> read32)
```

Functions found through your own lookups. Used by tests and hosts; a mod uses [`For`](#scriptgamefunctionsforigamesymbols).

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `Func<string, uint?>` | A symbol's address, without the Thumb bit, or `null` when the build has none. |
| `read32` | `Func<uint, uint>` | Reads a 32-bit word, for the specials table. |

**Warnings.** Throws `ArgumentNullException` if either is null.

### `ScriptGameFunctions.For(IGameSymbols)`

```csharp
public static ScriptGameFunctions For(IGameSymbols symbols)
```

The functions of the running game, with its specials table read from guest memory.

| Parameter | Type | Meaning |
|---|---|---|
| `symbols` | `IGameSymbols` | The running game's symbols. |

**Returns:** the functions.

**Warnings.** Throws `ArgumentNullException` if `symbols` is null.

### `ScriptGameFunctions.Native(string)`

```csharp
public uint Native(string function)
```

The address `callnative` carries for one of the game's functions: its code address with the Thumb bit set.

| Parameter | Type | Meaning |
|---|---|---|
| `function` | `string` | The function's name. |

**Returns:** the address.

**Warnings.** Throws `KeyNotFoundException` if the running build has no such function, and `ArgumentException` if
`function` is null or blank.

### `ScriptGameFunctions.Script(string)`

```csharp
public uint Script(string label)
```

The address of one of the game's own scripts, such as `EventSnippet_RevealTrainer`: what `call` and `goto` carry.
Script data has no Thumb bit.

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `string` | The script's label. |

**Returns:** the address.

**Warnings.** Throws `KeyNotFoundException` if the running build has no such label, and `ArgumentException` if `label`
is null or blank.

### `ScriptGameFunctions.Special(string)`

```csharp
public ushort Special(string function)
```

The number `special` carries for one of the game's functions: its index in the build's specials table. If the table
lists the function twice, the last index wins, as each `def_special` sets `SPECIAL_<name>` again.

| Parameter | Type | Meaning |
|---|---|---|
| `function` | `string` | The function's name. |

**Returns:** the special's number.

**Warnings.** Throws `KeyNotFoundException` if the build has no such function, or its specials table doesn't hold it,
and `ArgumentException` if `function` is null or blank. Throws `InvalidDataException` if the specials table isn't a list of function words.
