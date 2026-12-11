# GuestCallingConvention

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

How a game passes arguments to its functions.

## `GuestCallingConvention`

```csharp
public enum GuestCallingConvention
```

The calling convention a game was compiled with. A build's API descriptor names it, and the SDKs pass arguments by it.

| Value | Number | Meaning |
|---|---|---|
| `ApcsGnu` | 0 | `apcs-gnu`, what the GBA decompilations compile with: words in r0 to r3, then on the stack in order. A 64-bit value takes the next two words. |
| `Aapcs` | 1 | `aapcs`: the same, but a 64-bit value takes an even pair of registers or an 8-byte aligned stack slot. |
