# Requirements

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Capabilities`.

What a game SDK feature, or a mod's `requires` block, needs from the running build, as ModApi carries it.

## `Requirements`

```csharp
public sealed record Requirements
```

What something needs from the running build, written as text: the `requires` block of a mod's `mod.json`, or what a game SDK feature needs before it hooks anything. The host parses and checks each item (`IRequirementChecker`), so a malformed one is reported when it is checked.

The runtime's [`Requirements`](Requirements.md) parses it (`Requirements.From`); a checker the host makes reads it.

### `Requirements(IReadOnlyList<string>, IReadOnlyList<string>, IReadOnlyList<string>, IReadOnlyList<string>, IReadOnlyList<string>)`

```csharp
public Requirements(IReadOnlyList<string> Functions, IReadOnlyList<string> Symbols, IReadOnlyList<string> Fields, IReadOnlyList<string> Constants, IReadOnlyList<string> Capabilities)
```

What something needs from the running build, written as text: the `requires` block of a mod's `mod.json`, or what a game SDK feature needs before it hooks anything. The host parses and checks each item (`IRequirementChecker`), so a malformed one is reported when it is checked.

| Parameter | Type | Meaning |
|---|---|---|
| `Functions` | `IReadOnlyList<string>` | Functions, each hookable and callable, as `Name` or with a pinned prototype, `Name(types)->type`. |
| `Symbols` | `IReadOnlyList<string>` | Data symbols (or functions) whose address is read. |
| `Fields` | `IReadOnlyList<string>` | Struct members, as `Struct.field` or with the API type they're read as, `Struct.field:u8`. |
| `Constants` | `IReadOnlyList<string>` | Constants or names of the build's name tables. |
| `Capabilities` | `IReadOnlyList<string>` | Capability expressions (`sdk.events.battle`, `a\|b`, `recomp:^0.1.0`), each standing for what it needs. |

### `Requirements.Create(IEnumerable<string>?, IEnumerable<string>?, IEnumerable<string>?, IEnumerable<string>?, IEnumerable<string>?)`

```csharp
public static Requirements Create(IEnumerable<string>? functions = null, IEnumerable<string>? symbols = null, IEnumerable<string>? fields = null, IEnumerable<string>? constants = null, IEnumerable<string>? capabilities = null)
```

Requirements made in code, each list optional.

| Parameter | Type | Meaning |
|---|---|---|
| `functions` | `IEnumerable<string>?` | Functions, as for `Functions`; none by default. |
| `symbols` | `IEnumerable<string>?` | Data symbols; none by default. |
| `fields` | `IEnumerable<string>?` | Struct members, as for `Fields`; none by default. |
| `constants` | `IEnumerable<string>?` | Constants; none by default. |
| `capabilities` | `IEnumerable<string>?` | Capability expressions; none by default. |

**Returns:** the requirements.

### `Requirements.Functions`

```csharp
public IReadOnlyList<string> Functions { get; init; }
```

Functions, each hookable and callable, as `Name` or with a pinned prototype, `Name(types)->type`.

Set when the object is created (`init`), read-only after that.

### `Requirements.Symbols`

```csharp
public IReadOnlyList<string> Symbols { get; init; }
```

Data symbols (or functions) whose address is read.

Set when the object is created (`init`), read-only after that.

### `Requirements.Fields`

```csharp
public IReadOnlyList<string> Fields { get; init; }
```

Struct members, as `Struct.field` or with the API type they're read as, `Struct.field:u8`.

Set when the object is created (`init`), read-only after that.

### `Requirements.Constants`

```csharp
public IReadOnlyList<string> Constants { get; init; }
```

Constants or names of the build's name tables.

Set when the object is created (`init`), read-only after that.

### `Requirements.Capabilities`

```csharp
public IReadOnlyList<string> Capabilities { get; init; }
```

Capability expressions (`sdk.events.battle`, `a|b`, `recomp:^0.1.0`), each standing for what it needs.

Set when the object is created (`init`), read-only after that.

### `Requirements.Empty`

```csharp
public static Requirements Empty { get; }
```

No requirement.

Read-only.

### `Requirements.IsEmpty`

```csharp
public bool IsEmpty { get; }
```

Whether nothing is required.

Read-only.
