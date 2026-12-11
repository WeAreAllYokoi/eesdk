# GuestContext

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

What a hook, wrapper, replacement or native function receives: the game's registers, stack and memory while it runs.

## `GuestContext`

```csharp
public abstract class GuestContext
```

The game's registers and stack during one hook, replacement, wrapper or native function: its arguments, its result, stack for out-parameters, and memory read and written the way the game does. A context is usable only while its callback runs, on that thread ([`IsCurrent`](#guestcontextiscurrent)). The host implements it and passes one to every hook, wrapper and replacement made through `IGameFunctions`.

### `GuestContext.MaxReservedBytes`

```csharp
public const int MaxReservedBytes = 1024
```

The most stack [`Reserve`](#guestcontextreserveint) hands out in one callback. The game's stack is a few kilobytes of IWRAM.

Read-only.

### `GuestContext.Argument(int)`

```csharp
public abstract uint Argument(int index)
```

Argument `index` of the function as it was called: r0-r3, then the stack (AAPCS). It is meaningful in a hook, a replacement, or a wrapper before it runs the function; a return hook sees the registers the function left.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The argument's position, counting from 0. |

**Returns:** The argument's value.

### `GuestContext.Reserve(int)`

```csharp
public abstract uint Reserve(int bytes)
```

Takes `bytes` of the game's stack, 8-byte aligned and zeroed, for out-parameters of the game functions you call. It stays yours until your callback returns; the stack pointer is put back then. A callback holds at most [`MaxReservedBytes`](#guestcontextmaxreservedbytes), counting the padding each reservation takes to stay aligned.

In a wrapper, run the wrapped function before you reserve, not after: the wrapped function starts with the stack pointer it was called with, so it would overwrite reserved space. Running it while a reservation is active throws `InvalidOperationException`.

| Parameter | Type | Meaning |
|---|---|---|
| `bytes` | `int` | How many bytes of stack to take. |

**Returns:** The guest address of the space.

### `GuestContext.Read8(uint)`

```csharp
public abstract byte Read8(uint address)
```

Reads a byte the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to read. |

**Returns:** The byte.

### `GuestContext.Read16(uint)`

```csharp
public abstract ushort Read16(uint address)
```

Reads a halfword the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to read. |

**Returns:** The halfword.

### `GuestContext.Read32(uint)`

```csharp
public abstract uint Read32(uint address)
```

Reads a word the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to read. |

**Returns:** The word.

### `GuestContext.ReadBytes(uint, Span<byte>)`

```csharp
public abstract void ReadBytes(uint address, Span<byte> destination)
```

Reads `destination`'s length of bytes the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to start reading at. |
| `destination` | `Span<byte>` | Where the bytes go: its length is how many are read. |

### `GuestContext.Write8(uint, byte)`

```csharp
public abstract void Write8(uint address, byte value)
```

Writes a byte the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to write. |
| `value` | `byte` | The value to write. |

### `GuestContext.Write16(uint, ushort)`

```csharp
public abstract void Write16(uint address, ushort value)
```

Writes a halfword the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to write. |
| `value` | `ushort` | The value to write. |

### `GuestContext.Write32(uint, uint)`

```csharp
public abstract void Write32(uint address, uint value)
```

Writes a word the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to write. |
| `value` | `uint` | The value to write. |

### `GuestContext.WriteBytes(uint, ReadOnlySpan<byte>)`

```csharp
public abstract void WriteBytes(uint address, ReadOnlySpan<byte> source)
```

Writes `source` the way the game does.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The guest address to start writing at. |
| `source` | `ReadOnlySpan<byte>` | The bytes to write. |

### `GuestContext.RunNested(Action<GuestContext>)`

```csharp
public abstract void RunNested(Action<GuestContext> callback)
```

Runs `callback` with a context of its own, inside this one.

| Parameter | Type | Meaning |
|---|---|---|
| `callback` | `Action<GuestContext>` | What to run, with the new context. |

### `GuestContext.ThrowIfNotCurrent()`

```csharp
public abstract void ThrowIfNotCurrent()
```

Throws unless [`IsCurrent`](#guestcontextiscurrent).

**Warnings.** Throws `InvalidOperationException`: the context's callback has returned, runs on another thread, or has a callback running inside it.

### `GuestContext()`

```csharp
protected GuestContext()
```

For the host, which makes every context. A mod doesn't make one.

### `GuestContext.IsCurrent`

```csharp
public abstract bool IsCurrent { get; }
```

Whether you can still use it: its callback is running, on this thread, and no callback inside it is.

Read-only.

### `GuestContext.Registers`

```csharp
public abstract GuestRegisters Registers { get; }
```

The game's registers.

Read-only.

### `GuestContext.Result`

```csharp
public abstract uint Result { get; set; }
```

What r0 holds: the first argument when a function starts, its result when it returns. Setting it in a return hook or a replacement changes what the function returns.

Read-write.
