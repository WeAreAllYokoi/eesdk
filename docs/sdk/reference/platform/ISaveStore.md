# ISaveStore

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Persistence`.

The native save as a game SDK plugin sees it: where each mod's private data lives.

## `ISaveStore`

```csharp
public interface ISaveStore
```

The game's native save, as far as plugins and mods see it.

The platform's [`NativeSaveStore`](ISaveStore.md) implements it.

### `ISaveStore.ForMod(string)`

```csharp
IModSaveData ForMod(string modId)
```

The private data of the mod with id `modId`.

| Parameter | Type | Meaning |
|---|---|---|
| `modId` | `string` | The mod's ID. |

**Returns:** the mod's data. See [`IModSaveData`](IModSaveData.md).
