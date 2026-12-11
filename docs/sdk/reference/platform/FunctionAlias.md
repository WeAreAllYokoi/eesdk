# FunctionAlias

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

A second name for one of the recompiler's functions, from the build's API descriptor.

## `FunctionAlias`

```csharp
public sealed record FunctionAlias
```

A name, measured by the compiler and linker from the build's source, bound to one function the recompiler generated. It
lets a mod name a function the recompiler had to name another way, such as a static function that several files define.
It holds no address. The descriptor checks that each alias has one prototype, and points at a generated function that
isn't itself an alias.

### `FunctionAlias(string, string, string, string)`

```csharp
public FunctionAlias(string Name, string GeneratedName, string SourceName, string SourceUnit)
```

Describes an alias. The descriptor makes these; one a mod makes itself binds nothing.

| Parameter | Type | Meaning |
|---|---|---|
| `Name` | `string` | The alias. |
| `GeneratedName` | `string` | The generated function it names. |
| `SourceName` | `string` | The function's name in the source. |
| `SourceUnit` | `string` | The source file that defines it. |

### `FunctionAlias.Name`

```csharp
public string Name { get; init; }
```

The alias: the name a mod can hook and call the function by.

Set when the object is created (`init`), read-only after that.

### `FunctionAlias.GeneratedName`

```csharp
public string GeneratedName { get; init; }
```

The name of the function the recompiler generated, whose patch slot the alias shares.

Set when the object is created (`init`), read-only after that.

### `FunctionAlias.SourceName`

```csharp
public string SourceName { get; init; }
```

The function's name in the build's source.

Set when the object is created (`init`), read-only after that.

### `FunctionAlias.SourceUnit`

```csharp
public string SourceUnit { get; init; }
```

The source file that defines the function.

Set when the object is created (`init`), read-only after that.
