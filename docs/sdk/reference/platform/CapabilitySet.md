# CapabilitySet

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Capabilities`.

The capabilities a game SDK plugin registers with the host.

## `CapabilitySet`

```csharp
public sealed record CapabilitySet
```

The capabilities a game SDK offers for one mod game id, and the API types its accessors read struct members as. A plugin registers them (`RegisterCapabilities`) so the host checks mods' requirements against them before any mod loads. A mod that subscribes to an SDK feature inherits the feature's requirements, so declaring the capability lets the host check them before launch.

The runtime's [`GameCapabilities`](CapabilitySet.md) is made from it (`GameCapabilities.From`), with the same checks.

### `CapabilitySet(string, string, IReadOnlyList<CapabilityDeclaration>, IReadOnlyList<(string Field, string ApiType)>)`

```csharp
public CapabilitySet(string ModGameId, string SdkModId, IReadOnlyList<CapabilityDeclaration> Capabilities, IReadOnlyList<(string Field, string ApiType)> FieldApiTypes)
```

The capabilities a game SDK offers for one mod game id, and the API types its accessors read struct members as. A plugin registers them (`RegisterCapabilities`) so the host checks mods' requirements against them before any mod loads. A mod that subscribes to an SDK feature inherits the feature's requirements, so declaring the capability lets the host check them before launch.

| Parameter | Type | Meaning |
|---|---|---|
| `ModGameId` | `string` | The mod game id the SDK serves. |
| `SdkModId` | `string` | The id of the SDK's own mod, which mods that use it depend on. |
| `Capabilities` | `IReadOnlyList<CapabilityDeclaration>` | Its capabilities. The host refuses two with one id, a malformed id, or one it offers itself. |
| `FieldApiTypes` | `IReadOnlyList<(string Field, string ApiType)>` | Every struct member its accessors read (`Struct.field`) with the API type they read it as. |

### `CapabilitySet.ModGameId`

```csharp
public string ModGameId { get; init; }
```

The mod game id the SDK serves.

Set when the object is created (`init`), read-only after that.

### `CapabilitySet.SdkModId`

```csharp
public string SdkModId { get; init; }
```

The id of the SDK's own mod, which mods that use it depend on.

Set when the object is created (`init`), read-only after that.

### `CapabilitySet.Capabilities`

```csharp
public IReadOnlyList<CapabilityDeclaration> Capabilities { get; init; }
```

Its capabilities. The host refuses two with one id, a malformed id, or one it offers itself.

Set when the object is created (`init`), read-only after that.

### `CapabilitySet.FieldApiTypes`

```csharp
public IReadOnlyList<(string Field, string ApiType)> FieldApiTypes { get; init; }
```

Every struct member its accessors read (`Struct.field`) with the API type they read it as.

Set when the object is created (`init`), read-only after that.
