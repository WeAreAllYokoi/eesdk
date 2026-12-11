# NativeBody

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

The C# body of a function the game calls through a pointer.

## `NativeBody`

```csharp
public delegate ulong NativeBody(NativeCall call)
```

What a native function does when the game calls it. The call holds the context, as `call.Context`, and the arguments
the signature gives: `call[i]` for argument `i`, or `call.Long(i)` for a 64-bit one. Return the result; it's ignored for
a `void` function. See [`Mod.RegisterNativeFunction`](Mod.md#modregisternativefunctionstring-string-nativebody-guestcallingconvention).

| Parameter | Type | Meaning |
|---|---|---|
| `call` | `NativeCall` | The call: its context and arguments. |

**Returns:** the function's result.

**Example:**

```csharp
uint address = mod.RegisterNativeFunction("DoubledLevel", "u8(u8)", call => call[0] * 2);
```
