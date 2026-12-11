# CallResult

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

What a game function returned. [`GameFunctions.Call`](IGameFunctions.md#igamefunctionscallguestcontext-string-uint)
gives one back.

## `CallResult`

```csharp
public readonly struct CallResult
```

What a game function returned, read as its prototype's return type. A `u8` or `bool8` result is masked to 8 bits and an
`s16` one sign-extended, so the bits a function leaves above its result's width never leak into your value.

[`Value`](#callresultvalue), and the implicit conversion to `uint`, is the result extended to 32 bits. The typed
readers check that the result fits the type you ask for: every value of the return type must be one of yours. So a `u8`
result reads as `byte`, `ushort` or `short`, an `s8` as `sbyte` or `short`, and a pointer only as `uint`.

**Example:**

```csharp
uint flag = game.Flags.IdOf("FLAG_SYS_GAME_CLEAR");
bool set = game.Functions.Call(ctx, "FlagGet", flag).AsBool();
uint follower = game.Functions.Call(ctx, "GetFollowerObject").AsUInt32();
```

### `CallResult(string, CType, uint, uint)`

```csharp
public CallResult(string function, CType returnType, uint r0, uint r1)
```

Describes a result. [`GameFunctions`](IGameFunctions.md) makes these; one a mod makes itself describes no call.

| Parameter | Type | Meaning |
|---|---|---|
| `function` | `string` | The function's name. |
| `returnType` | `CType` | Its return type. |
| `r0` | `uint` | Register r0 as the function left it. |
| `r1` | `uint` | Register r1 as the function left it. |

### `CallResult.AsBool()`

```csharp
public bool AsBool()
```

Whether the result is nonzero, for a `bool8`, `bool32` or any integer.

**Returns:** `true` if it's nonzero.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or anything but an integer.

### `CallResult.AsByte()`

```csharp
public byte AsByte()
```

The result as a `byte`.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit.

### `CallResult.AsSByte()`

```csharp
public sbyte AsSByte()
```

The result as an `sbyte`.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit.

### `CallResult.AsUInt16()`

```csharp
public ushort AsUInt16()
```

The result as a `ushort`.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit.

### `CallResult.AsInt16()`

```csharp
public short AsInt16()
```

The result as a `short`.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit.

### `CallResult.AsUInt32()`

```csharp
public uint AsUInt32()
```

The result as a `uint`. A pointer is an address in the game's memory.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit, such as a
signed one.

### `CallResult.AsInt32()`

```csharp
public int AsInt32()
```

The result as an `int`.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit, such as a
pointer or a `u32`.

### `CallResult.AsUInt64()`

```csharp
public ulong AsUInt64()
```

A 64-bit result, from r1 and r0, or any narrower unsigned one, extended.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit.

### `CallResult.AsInt64()`

```csharp
public long AsInt64()
```

A 64-bit result, from r1 and r0, or any narrower one, extended by its sign.

**Returns:** the result.

**Warnings.** Throws `InvalidOperationException` if the function returns `void` or a type that doesn't fit.

### `CallResult.implicit operator UInt32(CallResult)`

```csharp
public static implicit operator uint(CallResult result)
```

The result extended to 32 bits by its type: the same as [`Value`](#callresultvalue).

| Parameter | Type | Meaning |
|---|---|---|
| `result` | `CallResult` | The result. |

**Returns:** the value.

### `CallResult.ToString()`

```csharp
public override string ToString()
```

The result for a log line.

**Returns:** the function, its return type and the value in hexadecimal, such as `FlagGet -> u8 0x1`.

### `CallResult.Function`

```csharp
public string Function { get; }
```

The function that returned it.

Read-only.

### `CallResult.ReturnType`

```csharp
public CType ReturnType { get; }
```

The prototype's return type; `u32` for an unvalidated call, which knows none.

Read-only.

### `CallResult.Raw`

```csharp
public uint Raw { get; }
```

Register r0 as the function left it, all 32 bits.

Read-only.

### `CallResult.RawHigh`

```csharp
public uint RawHigh { get; }
```

Register r1 as the function left it: the high word of a 64-bit result.

Read-only.

### `CallResult.Value`

```csharp
public uint Value { get; }
```

The result extended to 32 bits by its type: 0 for `void`, and the low word of a 64-bit result.

Read-only.
