# ResolvedResource

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

A resource's bytes in the format you asked for. [`mod.Resources.Resolve`](IResourceStore.md#iresourcestoreresolvemodkey-string)
returns it.

## `ResolvedResource`

```csharp
public sealed record ResolvedResource
```

A resource resolved to the format its user asked for.

### `ResolvedResource(ModKey, string, string?, byte[], bool)`

```csharp
public ResolvedResource(ModKey Key, string Format, string? Owner, byte[] Bytes, bool FromCache)
```

Describes a resolved resource. The store makes these; a mod doesn't need to.

| Parameter | Type | Meaning |
|---|---|---|
| `Key` | `ModKey` | The resource's key. |
| `Format` | `string` | The format of `Bytes`. |
| `Owner` | `string?` | The ID of the mod whose claim won, or `null` for the game's own. |
| `Bytes` | `byte[]` | The bytes. |
| `FromCache` | `bool` | Whether the conversion was taken from the cache. |

### `ResolvedResource.Key`

```csharp
public ModKey Key { get; init; }
```

The resource's key.

Set when the object is created (`init`), read-only after that.

### `ResolvedResource.Format`

```csharp
public string Format { get; init; }
```

The format of [`Bytes`](#resolvedresourcebytes): the one you asked for.

Set when the object is created (`init`), read-only after that.

### `ResolvedResource.Owner`

```csharp
public string? Owner { get; init; }
```

The ID of the mod whose claim won, or `null` when it's the game's own.

Set when the object is created (`init`), read-only after that.

### `ResolvedResource.Bytes`

```csharp
public byte[] Bytes { get; init; }
```

The bytes, in [`Format`](#resolvedresourceformat).

Set when the object is created (`init`), read-only after that.

### `ResolvedResource.FromCache`

```csharp
public bool FromCache { get; init; }
```

Whether a conversion was taken from the cache rather than run. It's `false` when no conversion was needed.

Set when the object is created (`init`), read-only after that.
