# IGameFunctions

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Symbols`.

Hooking and calling the game's functions by name, as a game SDK plugin sees it.

## `IGameFunctions`

```csharp
public interface IGameFunctions
```

The game's functions by name: hooks, wrappers and replacements owned by one mod, and calls checked against the build's prototypes. Get one from `CreateFunctions`.

The platform's [`GameFunctions`](IGameFunctions.md) implements it, so a hook added through either runs in the same
chain.

### `IGameFunctions.Exists(string)`

```csharp
bool Exists(string name)
```

Whether the build has the function, hookable and callable.

**Warnings.** Throws `ArgumentNullException` if `name` is null.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |

**Returns:** `true` if it has exactly one.

### `IGameFunctions.Require(string[])`

```csharp
void Require(params string[] names)
```

Makes sure the build has every function your mod needs, so a missing one fails your load and names them all.

**Warnings.** Throws `ArgumentNullException` if `names` is null, and `InvalidOperationException` naming every function
the build lacks.

| Parameter | Type | Meaning |
|---|---|---|
| `names` | `string[]` | The functions' names. |

### `IGameFunctions.Hook(string, Action<GuestContext>)`

```csharp
void Hook(string name, Action<GuestContext> hook)
```

Runs `hook` every time the function is called, right before it runs.

**Warnings.** Throws `ArgumentNullException` if `name` or `hook` is null, and `ArgumentException` if the build has no
such function, or has more than one of that name.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |
| `hook` | `Action<GuestContext>` | What runs. See [`GuestContext`](GuestContext.md). |

### `IGameFunctions.HookReturn(string, Action<GuestContext>)`

```csharp
void HookReturn(string name, Action<GuestContext> hook)
```

Runs `hook` every time the function returns. What it returned is in [`Result`](GuestContext.md#guestcontextresult).

**Warnings.** The same as [`Hook`](#igamefunctionshookstring-actionguestcontext).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |
| `hook` | `Action<GuestContext>` | What runs. |

### `IGameFunctions.Wrap(string, GuestWrapper)`

```csharp
void Wrap(string name, GuestWrapper wrapper)
```

Runs `wrapper` in place of the function; calling its `next` runs the function. Any number of mods can wrap one function, even one the host patches; they nest in the player's order, the mod highest in the list outermost. The function always runs with the stack pointer it was called with, so run `next` before you [`Reserve`](GuestContext.md#guestcontextreserveint) stack: `next` throws `InvalidOperationException` while a reservation is active.

**Warnings.** The same as [`Hook`](#igamefunctionshookstring-actionguestcontext), and `ArgumentNullException` if
`wrapper` is null.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |
| `wrapper` | `GuestWrapper` | What runs, given the context and `next`. |

### `IGameFunctions.Replace(string, Action<GuestContext>)`

```csharp
void Replace(string name, Action<GuestContext> replacement)
```

Runs `replacement` instead of the function; put its result in [`Result`](GuestContext.md#guestcontextresult). Only one mod can replace a function, and none can replace one the host patches: wrap it instead.

**Warnings.** The same as [`Hook`](#igamefunctionshookstring-actionguestcontext), and `InvalidDataException` if another
mod replaces the function already or the project patches it.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |
| `replacement` | `Action<GuestContext>` | What runs instead. |

### `IGameFunctions.Call(GuestContext, string, uint[])`

```csharp
CallResult Call(GuestContext context, string name, params uint[] arguments)
```

Calls a game function from inside your callback. The call is checked against the running build's prototype first: pass one value per parameter (two, low word first, for a 64-bit one); narrow integers must fit their type. It runs through the function's patch slot, so other mods' hooks on it run too. Every register and flag is the same afterwards, even when the call throws. The result is read as the prototype's return type.

**Warnings.**

- Throws `ArgumentNullException` if `context`, `name` or `arguments` is null.
- Throws `InvalidOperationException` off the game thread, with a context that isn't current, or while the game unwinds
  a jump the recompiled code couldn't follow.
- Throws `ArgumentException` if `context` isn't one the host made, the build has no such function or has more than
  one of that name, or the arguments don't fit its prototype: the wrong count, or a value too big for its type.
- Throws `NotSupportedException` if the build has no API descriptor, the descriptor has no prototype for the function,
  or the prototype is one the SDK doesn't call: a struct or union returned by value, floating-point values, variadic
  functions, or old-style declarations.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | Your callback's context. |
| `name` | `string` | The function's name. |
| `arguments` | `uint[]` | The arguments. |

**Returns:** the result, read as the prototype's return type.

### `IGameFunctions.CallUnvalidated(GuestContext, string, uint[])`

```csharp
CallResult CallUnvalidated(GuestContext context, string name, params uint[] arguments)
```

Calls a game function without checking it against a prototype: the arguments go in r0-r3 and then on the stack as given, and the result is the raw r0 ([`ReturnType`](CallResult.md#callresultreturntype) `u32`). It exists for builds without an API descriptor and functions whose prototype the descriptor can't give; the caller checks the signature itself, for every build it runs on. Prefer [`Call`](#igamefunctionscallguestcontext-string-uint).

The host logs the first unvalidated call of each function as a warning under your mod.

**Warnings.**

- Throws `ArgumentNullException` if `context`, `name` or `arguments` is null.
- Throws `InvalidOperationException` in the same cases as [`Call`](#igamefunctionscallguestcontext-string-uint).
- Throws `ArgumentException` if `context` isn't one the host made, the build has no such function or has more than
  one of that name, or there are more argument words than r0-r3 and the stack take.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | Your callback's context. |
| `name` | `string` | The function's name. |
| `arguments` | `uint[]` | The argument words, in order. |

**Returns:** the result, with r0 as an unsigned 32-bit value.

### `IGameFunctions.Prototype(string)`

```csharp
FunctionPrototype Prototype(string name)
```

The running build's prototype of a function, as the build's API descriptor records it.

**Warnings.** Throws `NotSupportedException` if the build has no API descriptor, or the descriptor has no prototype for
the function.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's name. |

**Returns:** the prototype. See [`FunctionPrototype`](FunctionPrototype.md).

### `IGameFunctions.Descriptor`

```csharp
GameApiDescriptor? Descriptor { get; }
```

The build's descriptor, whose prototypes the calls are checked against, or null without one.

Read-only.
