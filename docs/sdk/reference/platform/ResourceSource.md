# ResourceSource

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

One claim on a resource key. Get them from [`mod.Resources.TryGetSource`](IResourceStore.md#iresourcestoretrygetsourcemodkey-resourcesource)
and [`mod.Resources.Claims`](IResourceStore.md#iresourcestoreclaimsmodkey).

## `ResourceSource`

```csharp
public sealed record ResourceSource
```

A resource as a mod or the game registered it: where its bytes come from, and the format they're in. The store makes
these when something registers a resource; a mod doesn't need to.

### `ResourceSource(ModKey, string, string?, Func<byte[]>)`

```csharp
public ResourceSource(ModKey Key, string Format, string? Owner, Func<byte[]> Read)
```

Describes a claim.

| Parameter | Type | Meaning |
|---|---|---|
| `Key` | `ModKey` | The key it's registered under. |
| `Format` | `string` | The format of its bytes, in lower case. |
| `Owner` | `string?` | The ID of the mod that registered it, or `null` for the game's own. |
| `Read` | `Func<byte[]>` | Reads its bytes. |

### `ResourceSource.Key`

```csharp
public ModKey Key { get; init; }
```

The key it's registered under.

Set when the object is created (`init`), read-only after that.

### `ResourceSource.Format`

```csharp
public string Format { get; init; }
```

The format of its bytes, in lower case: `png`, a GBA format such as `gba-4bpp` ([`GbaFormats`](GbaFormats.md#gbaformats)),
or another format a mod or the game's SDK names.

Set when the object is created (`init`), read-only after that.

### `ResourceSource.Owner`

```csharp
public string? Owner { get; init; }
```

The ID of the mod that registered it, or `null` for the game's own.

Set when the object is created (`init`), read-only after that.

### `ResourceSource.Read`

```csharp
public Func<byte[]> Read { get; init; }
```

Reads its bytes, as the mod registered them. It's called each time they're needed: the store keeps converted results,
not the sources.

Set when the object is created (`init`), read-only after that.
