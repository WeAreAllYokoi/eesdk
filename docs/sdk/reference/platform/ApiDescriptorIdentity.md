# ApiDescriptorIdentity

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

Which build an API descriptor was made from. Get it from
[`GameApiDescriptor.Identity`](GameApiDescriptor.md#gameapidescriptoridentity).

## `ApiDescriptorIdentity`

```csharp
public sealed record ApiDescriptorIdentity
```

Which build a descriptor was made from. It's a record of where the facts came from: a descriptor is picked by the
running ROM's SHA-1 because it describes that build, never as a check that a mod may run on it.

### `ApiDescriptorIdentity(string, string, int, string, int, string, string, string, string?)`

```csharp
public ApiDescriptorIdentity(string GameId, string ModGameId, int Recipe, string RomSha1, int RomSize, string ElfSha256, string Compiler, string CompilerFlags, string? PrototypeFlags)
```

Describes a build. The descriptor makes these when it's read.

| Parameter | Type | Meaning |
|---|---|---|
| `GameId` | `string` | The runtime's game ID. |
| `ModGameId` | `string` | The game ID mods name. |
| `Recipe` | `int` | The integration recipe. |
| `RomSha1` | `string` | The ROM's SHA-1. |
| `RomSize` | `int` | The ROM's size. |
| `ElfSha256` | `string` | The ELF's SHA-256. |
| `Compiler` | `string` | The compiler that measured it. |
| `CompilerFlags` | `string` | The struct probes' flags. |
| `PrototypeFlags` | `string?` | How the prototypes were read. |

### `ApiDescriptorIdentity.GameId`

```csharp
public string GameId { get; init; }
```

The runtime's game ID, such as `emerald-expansion-1.18.0-d3a8882-admg101-r46` for build 46.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.ModGameId`

```csharp
public string ModGameId { get; init; }
```

The game ID mods name in their `mod.json`, such as `emerald-expansion`.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.Recipe`

```csharp
public int Recipe { get; init; }
```

The integration recipe the build was prepared with.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.RomSha1`

```csharp
public string RomSha1 { get; init; }
```

The ROM's SHA-1, in lower-case hexadecimal.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.RomSize`

```csharp
public int RomSize { get; init; }
```

The ROM's size, in bytes.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.ElfSha256`

```csharp
public string ElfSha256 { get; init; }
```

The SHA-256 of the ELF the descriptor was measured against, in lower-case hexadecimal.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.Compiler`

```csharp
public string Compiler { get; init; }
```

The compiler that measured it.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.CompilerFlags`

```csharp
public string CompilerFlags { get; init; }
```

The flags the struct probes were compiled with.

Set when the object is created (`init`), read-only after that.

### `ApiDescriptorIdentity.PrototypeFlags`

```csharp
public string? PrototypeFlags { get; init; }
```

How the prototypes were read, or `null` for a descriptor without prototypes.

Set when the object is created (`init`), read-only after that.
