# IResourceStore

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

The game's and every mod's graphics, palettes and sounds by key, with who claims each. A mod adds and replaces
resources through [`Mod.Resources`](Mod.md#modresources); a game SDK registers the game's own and reads the winners.

## `IResourceStore`

```csharp
public interface IResourceStore
```

The game's and mods' resources (graphics, palettes, sounds) by key. Every mod adds resources in its own namespace and may replace the game's or another mod's; the mod highest in the player's list wins a key, and every key two mods claim is reported.

### `IResourceStore.Add(Mod, ModKey, string, Func<byte[]>)`

```csharp
void Add(Mod owner, ModKey key, string format, Func<byte[]> read)
```

Adds a resource in `owner`'s own namespace.

**Warnings.** Throws `ArgumentException` if `key` is not in your mod's namespace: replace it instead.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | Your mod. |
| `key` | `ModKey` | The resource's key. |
| `format` | `string` | Its format, such as [`GbaFormats.Png`](GbaFormats.md#gbaformatspng). |
| `read` | `Func<byte[]>` | Reads its bytes; called when something first needs them. |

### `IResourceStore.Replace(Mod, ModKey, string, Func<byte[]>)`

```csharp
void Replace(Mod owner, ModKey key, string format, Func<byte[]> read)
```

Replaces a resource of the game's or of another mod's.

**Warnings.** Throws `ArgumentException` if `key` is your mod's own: add it instead.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | Your mod. |
| `key` | `ModKey` | The resource's key. |
| `format` | `string` | Its format, such as [`GbaFormats.Png`](GbaFormats.md#gbaformatspng). |
| `read` | `Func<byte[]>` | Reads its bytes; called when something first needs them. |

### `IResourceStore.AddGame(ModKey, string, Func<byte[]>)`

```csharp
void AddGame(ModKey key, string format, Func<byte[]> read)
```

Registers one of the game's own resources, for a game SDK. Mods replace these with [`Replace`](#iresourcestorereplacemod-modkey-string-funcbyte).

**Warnings.** Throws `ArgumentException` if `key` is not in the `game` namespace.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The resource's key. |
| `format` | `string` | Its format, such as [`GbaFormats.Png`](GbaFormats.md#gbaformatspng). |
| `read` | `Func<byte[]>` | Reads its bytes; called when something first needs them. |

### `IResourceStore.TryGetSource(ModKey, ResourceSource?)`

```csharp
bool TryGetSource(ModKey key, out ResourceSource? source)
```

The source that wins for `key`, if any.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The resource's key. |
| `source` | `ResourceSource?` | The winning source, when there is one. |

**Returns:** `true` if something is registered under `key`.

### `IResourceStore.Resolve(ModKey, string)`

```csharp
ResolvedResource Resolve(ModKey key, string format)
```

The winning source of `key` in `format`: as it is when it is in that format already, otherwise converted by a resource converter a mod or game SDK provides (the first for the pair, in the player's order), or by the runtime's own GBA converters when none does, from the cache when the same source was converted before.

**Warnings.** Throws `KeyNotFoundException` if nothing is registered under `key`, and
`NotSupportedException` if the winning source is in another format and nothing converts it.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The resource's key. |
| `format` | `string` | The format the caller reads. |

**Returns:** The bytes, with the source they came from.

### `IResourceStore.Keys()`

```csharp
IReadOnlyList<ModKey> Keys()
```

Every key something is registered under.

**Returns:** The keys.

### `IResourceStore.Claims(ModKey)`

```csharp
IReadOnlyList<ResourceSource> Claims(ModKey key)
```

Every claim on `key`, the winning one first.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The resource's key. |

**Returns:** The claims, the winner first.

### `IResourceStore.Conflicts()`

```csharp
IReadOnlyList<ModKeyConflict> Conflicts()
```

Keys two or more mods claim, and which one is used.

**Returns:** The contested keys, each with its winner.

### `IResourceStore.ContentKey(ReadOnlySpan<byte>)`

```csharp
ModKey ContentKey(ReadOnlySpan<byte> decoded)
```

The key of a base asset no game SDK names, from its decoded content (for example the decompressed tiles at the game's decompression routine): `game:content/` and the first 16 bytes of the SHA-256, as hex. The same data always gets the same key, wherever the game puts it.

| Parameter | Type | Meaning |
|---|---|---|
| `decoded` | `ReadOnlySpan<byte>` | The asset as the game decoded it. |

**Returns:** The key.
