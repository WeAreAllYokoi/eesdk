# IDescriptorCatalog

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

The game API descriptors the host carries, one per described build, and which builds passed their SDK
verification. A game SDK reads it through `IPluginContext.Descriptors`.

## `IDescriptorCatalog`

```csharp
public interface IDescriptorCatalog
```

The game API descriptors the host carries: one per described build, measured from the build's own compiler, with the builds whose SDK verification passed.

### `IDescriptorCatalog.ForRom(string)`

```csharp
GameApiDescriptor? ForRom(string romSha1)
```

The descriptor of the build whose ROM has `romSha1`, or null when none is carried.

**Warnings.** Throws `InvalidDataException` if the carried descriptor is malformed.

| Parameter | Type | Meaning |
|---|---|---|
| `romSha1` | `string` | The ROM's SHA-1, as hex. |

**Returns:** The descriptor, or null.

### `IDescriptorCatalog.Load(string)`

```csharp
GameApiDescriptor Load(string gameId)
```

A carried descriptor by its game id.

**Warnings.** Throws `KeyNotFoundException` if no descriptor is carried for `gameId`, and `InvalidDataException` if the
carried descriptor is malformed.

| Parameter | Type | Meaning |
|---|---|---|
| `gameId` | `string` | The build's game id, such as `emerald-expansion-1.18.0-d3a8882-admg101-r46`. |

**Returns:** The descriptor.

### `IDescriptorCatalog.IsValidated(string)`

```csharp
bool IsValidated(string romSha1)
```

Whether the build with `romSha1` passed the SDK verification.

| Parameter | Type | Meaning |
|---|---|---|
| `romSha1` | `string` | The ROM's SHA-1, as hex. |

**Returns:** `true` if it passed.

### `IDescriptorCatalog.RunningRomSha1()`

```csharp
string RunningRomSha1()
```

The SHA-1 of the running ROM. While the game reads its real-time clock, the cartridge's GPIO port overlays a few bytes of the ROM image with its registers, so when the ROM in memory matches no carried descriptor, the hash the host verified before loading is reported instead.

**Returns:** The SHA-1, as hex.

### `IDescriptorCatalog.Embedded`

```csharp
IReadOnlyList<ApiDescriptorIdentity> Embedded { get; }
```

The identities of every descriptor carried, ordered by game id.

Read-only.
