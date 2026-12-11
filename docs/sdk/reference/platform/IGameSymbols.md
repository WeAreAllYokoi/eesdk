# IGameSymbols

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Symbols`.

Looking up the running game's symbols by name, as a game SDK plugin sees it.

## `IGameSymbols`

```csharp
public interface IGameSymbols
```

The running game's symbols, looked up by name in the prepared game and, where it has them, the build's descriptor.

The platform's [`GameSymbols`](IGameSymbols.md) implements it.

### `IGameSymbols.Address(string)`

```csharp
uint Address(string name)
```

The address of a data symbol (`gSaveBlock1Ptr`, `gSpeciesInfo`) or of a function's code (`CB2_Overworld`). A function's address has no Thumb bit; compare pointers the game stores with `& ~1u`.

**Warnings.** Throws `ArgumentException` if the build has no such symbol, or more than one, such as a static name used
in several files.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The symbol's name. |

**Returns:** the address.

### `IGameSymbols.TryGetAddress(string, uint)`

```csharp
bool TryGetAddress(string name, out uint address)
```

The address [`Address`](#igamesymbolsaddressstring) would return, if the game has the symbol.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The symbol's name. |
| `address` | `uint` | Set to the address, or 0. |

**Returns:** `true` if the build has exactly one.

### `IGameSymbols.Function(uint)`

```csharp
string? Function(uint address)
```

The name of the function whose code starts at `address` (the Thumb bit is ignored), or null.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The address. |

**Returns:** the function's name, or `null` if no function starts there.
