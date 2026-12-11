# IModSaveData

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Persistence`.

A mod's private data in the native save, as a game SDK plugin sees it.

## `IModSaveData`

```csharp
public interface IModSaveData
```

A mod's private data in the native save: named byte blocks that commit with the game's next save, in the same file and the same step. What a mod sets is visible to it at once ([`Get`](#imodsavedatagetstring)); it reaches the disk only when the game saves.

The platform's [`ModSaveData`](IModSaveData.md) implements it.

### `IModSaveData.Get(string)`

```csharp
byte[]? Get(string name)
```

A block's bytes as the mod last set them, or as last committed; null if there is none.

**Warnings.** Throws `ArgumentException` for a null name, or a name that isn't one.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The block's name. |

**Returns:** a copy of the bytes, or `null` if there's no such block, or your mod has removed it.

### `IModSaveData.Set(string, ReadOnlySpan<byte>)`

```csharp
void Set(string name, ReadOnlySpan<byte> data)
```

Sets a block, to be committed with the game's next save.

**Warnings.** The same as [`Get`](#imodsavedatagetstring).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The block's name. |
| `data` | `ReadOnlySpan<byte>` | The bytes. |

### `IModSaveData.Remove(string)`

```csharp
void Remove(string name)
```

Removes a block at the game's next save.

**Warnings.** The same as [`Get`](#imodsavedatagetstring).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The block's name. |

### `IModSaveData.DiscardUncommitted()`

```csharp
void DiscardUncommitted()
```

Drops the changes no game save has committed (the game was reset or reloaded).

### `IModSaveData.ModId`

```csharp
string ModId { get; }
```

The mod's id.

Read-only.

### `IModSaveData.Names`

```csharp
IReadOnlyList<string> Names { get; }
```

The names of the blocks the mod has, committed or set since.

Read-only.
