# GuestRegisters

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

The game's registers as a hook sees them, in ADMG101.ModApi.

## `GuestRegisters`

```csharp
public abstract class GuestRegisters
```

The game's general registers r0 to r14 while a hook runs: r13 is the stack pointer and r14 the return address, and the first four arguments of a call arrive in r0-r3. A change here is what the game sees when the hook returns. Recompiled code keeps no program counter, so there is no r15. The host implements it over its own register state.

### `GuestRegisters()`

```csharp
protected GuestRegisters()
```

For the host, which makes the register view a hook receives. A mod doesn't make one.

### `GuestRegisters[int]`

```csharp
public abstract uint this[int index] { get; set; }
```

The value of the register numbered `index`, 0 to 14.

| Parameter | Type | Meaning |
|---|---|---|
| `index` | `int` | The register's number, 0 to 14. |

Read-write.

**Warnings.** Throws `ArgumentOutOfRangeException`: `index` is not 0 to 14.

### `GuestRegisters.R0`

```csharp
public uint R0 { get; set; }
```

Register r0: the first argument, and a function's result.

Read-write.

### `GuestRegisters.R1`

```csharp
public uint R1 { get; set; }
```

Register r1.

Read-write.

### `GuestRegisters.R2`

```csharp
public uint R2 { get; set; }
```

Register r2.

Read-write.

### `GuestRegisters.R3`

```csharp
public uint R3 { get; set; }
```

Register r3.

Read-write.

### `GuestRegisters.R4`

```csharp
public uint R4 { get; set; }
```

Register r4.

Read-write.

### `GuestRegisters.R5`

```csharp
public uint R5 { get; set; }
```

Register r5.

Read-write.

### `GuestRegisters.R6`

```csharp
public uint R6 { get; set; }
```

Register r6.

Read-write.

### `GuestRegisters.R7`

```csharp
public uint R7 { get; set; }
```

Register r7.

Read-write.

### `GuestRegisters.R8`

```csharp
public uint R8 { get; set; }
```

Register r8.

Read-write.

### `GuestRegisters.R9`

```csharp
public uint R9 { get; set; }
```

Register r9.

Read-write.

### `GuestRegisters.R10`

```csharp
public uint R10 { get; set; }
```

Register r10.

Read-write.

### `GuestRegisters.R11`

```csharp
public uint R11 { get; set; }
```

Register r11.

Read-write.

### `GuestRegisters.R12`

```csharp
public uint R12 { get; set; }
```

Register r12.

Read-write.

### `GuestRegisters.R13`

```csharp
public uint R13 { get; set; }
```

Register r13, the stack pointer.

Read-write.

### `GuestRegisters.R14`

```csharp
public uint R14 { get; set; }
```

Register r14, the return address.

Read-write.
