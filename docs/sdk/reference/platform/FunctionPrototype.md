# FunctionPrototype

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

A function's prototype, as the build's compiler saw it. Get one from
[`GameFunctions.Prototype`](IGameFunctions.md#igamefunctionsprototypestring).

## `FunctionPrototype`

```csharp
public sealed class FunctionPrototype
```

The prototype of one function of a build, as the build's compiler saw it. The descriptor tool takes it from gcc's
`-aux-info` over every unit of the build, with each function's type resolved through the debug information. Its
[`Signature`](#functionprototypesignature) is the form a mod pins in its requirements, such as
`SpawnSpecialObjectEventParameterized(u16,u8,u8,s16,s16,u8)->u8`. See [`FunctionRequirement`](Requirements.md).

### `FunctionPrototype.ToString()`

```csharp
public override string ToString()
```

The name and signature, in the form a mod pins.

**Returns:** the text, such as `FlagGet(u16)->u8`, or, for a name with conflicting definitions, the name followed by
`(conflicting definitions)`.

### `FunctionPrototype.Create(string, CType, IEnumerable<CType>, bool, bool, string?)`

```csharp
public static FunctionPrototype Create(string name, CType returnType, IEnumerable<CType> parameters, bool isVariadic = false, bool isPrototyped = true, string? cDeclaration = null)
```

A prototype made in code, for tests and made-up descriptors.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The function's C name. |
| `returnType` | `CType` | The return type. |
| `parameters` | `IEnumerable<CType>` | The parameter types, in order. |
| `isVariadic` | `bool` | Whether it takes `...`. |
| `isPrototyped` | `bool` | Whether its parameters are known. |
| `cDeclaration` | `string?` | The C declaration, or `null`. |

**Returns:** the prototype.

**Default:** `isVariadic` is `false`, `isPrototyped` is `true`, and `cDeclaration` is `null`.

### `FunctionPrototype.Name`

```csharp
public string Name { get; }
```

The function's C name.

Read-only.

### `FunctionPrototype.CDeclaration`

```csharp
public string? CDeclaration { get; }
```

The C declaration with its typedef names, such as `bool8 FlagGet(u16)`; `null` for a name that conflicts.

Read-only.

### `FunctionPrototype.Return`

```csharp
public CType Return { get; }
```

The return type.

Read-only.

### `FunctionPrototype.Parameters`

```csharp
public IReadOnlyList<CType> Parameters { get; }
```

The parameter types, in order.

Read-only.

### `FunctionPrototype.IsVariadic`

```csharp
public bool IsVariadic { get; }
```

Whether it takes `...`. The SDKs don't call such a function.

Read-only.

### `FunctionPrototype.IsPrototyped`

```csharp
public bool IsPrototyped { get; }
```

Whether its parameters are known: a prototype, or an old-style definition with no parameters, such as `void f() { }`.
An old-style declaration, such as `f()`, says nothing about them.

Read-only.

### `FunctionPrototype.IsConflicting`

```csharp
public bool IsConflicting { get; }
```

Whether several files define a static function of this name with different prototypes, so the name doesn't pick out
one prototype.

Read-only.

### `FunctionPrototype.IsDeclaredOnly`

```csharp
public bool IsDeclaredOnly { get; }
```

Whether the build only declares it in C, and defines it in assembly or a library.

Read-only.

### `FunctionPrototype.Files`

```csharp
public IReadOnlyList<string> Files { get; }
```

The files that define it: several for a static function defined in several files.

Read-only.

### `FunctionPrototype.Signature`

```csharp
public string Signature { get; }
```

The parameter and return type codes, such as `(u16,u8)->u8`; empty for a name that conflicts.

Read-only.
