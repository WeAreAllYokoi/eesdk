# IGameSurface

Assembly: `ADMG101.Modding`. Namespace: `ADMG101.Modding.Binding`.

A game's named symbols and functions, as the platform looks them up. Mods use it through
[`GameSymbols`](IGameSymbols.md) and [`GameFunctions`](IGameFunctions.md).

## `IGameSurface`

```csharp
public interface IGameSurface
```

A game's named surface: its data symbols, its functions and their patch slots. The real one is the game assembly the
host loaded. A host's mods report reads a prepared assembly's metadata without loading it, and tests use their own.

### `IGameSurface.FindData(string, uint)`

```csharp
SymbolLookup FindData(string name, out uint address)
```

Looks up a data symbol's address.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The symbol's name. |
| `address` | `uint` | Set to its address when it's found. |

**Returns:** what the lookup found. See [`SymbolLookup`](SymbolLookup.md).

### `IGameSurface.FindFunction(string)`

```csharp
SymbolLookup FindFunction(string name)
```

Whether a function can be hooked and called: it has both a patch slot and a callable entry.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |

**Returns:** what the lookup found.

### `IGameSurface.TryGetFunctionAddress(string, uint)`

```csharp
bool TryGetFunctionAddress(string name, out uint address)
```

Looks up the address of a function's code, from the function table.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |
| `address` | `uint` | Set to its address when it's found. |

**Returns:** `true` if it's found.

### `IGameSurface.FunctionAt(uint)`

```csharp
string? FunctionAt(uint address)
```

The name of the function at an address. The Thumb bit is ignored.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The address. |

**Returns:** the name, or `null`.

### `IGameSurface.CanonicalFunctionName(string)`

```csharp
string CanonicalFunctionName(string name)
```

The patch slot's generated name, which hook ownership is recorded under. Every alias of a slot has the same one.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name, or an alias of it. |

**Returns:** the generated name.

### `IGameSurface.Description`

```csharp
string Description { get; }
```

Which assembly it is, for messages.

Read-only.
