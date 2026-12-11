# IModProviders

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

The keyed claims every mod makes, ranked by the player's mod order. A mod claims a key with
[`Mod.Provide`](Mod.md); a game SDK reads and calls the claims here, through [`Mod.Providers`](Mod.md#modproviders).

## `IModProviders`

```csharp
public interface IModProviders
```

The keyed claims mods make with [`Provide`](Mod.md#modprovidetmodkey-t), such as one ability's behaviour. A game SDK looks up and calls the winning claim of each key here; the mod highest in the player's list wins.

### `IModProviders.TryGetKeyed<T>(ModKey, T?, string?)`

```csharp
bool TryGetKeyed<T>(ModKey key, out T? provider, out string? owner) where T : class
```

The winning `T` claimed for `key`, and its mod, if any.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The key. |
| `provider` | `T?` | The winning claim, when there is one. |
| `owner` | `string?` | The id of its mod. |

**Returns:** `true` if some mod claims the key.

### `IModProviders.KeyedKeys<T>()`

```csharp
IReadOnlyList<ModKey> KeyedKeys<T>() where T : class
```

Every key some mod claims a `T` for.

**Returns:** The keys.

### `IModProviders.KeyedClaims<T>(ModKey)`

```csharp
IReadOnlyList<string> KeyedClaims<T>(ModKey key) where T : class
```

The mods claiming a key, winner first: the player's order.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The key. |

**Returns:** The mods' ids, the winner first.

### `IModProviders.KeyedConflicts<T>()`

```csharp
IReadOnlyList<ModKeyConflict> KeyedConflicts<T>() where T : class
```

Keys two or more mods claim a `T` for, and which one is used.

**Returns:** The contested keys, each with its winner.

### `IModProviders.TryInvokeKeyed<T, TResult>(ModKey, Func<T, TResult>, TResult)`

```csharp
KeyedOutcome TryInvokeKeyed<T, TResult>(ModKey key, Func<T, TResult> call, out TResult result) where T : class
```

Calls the winning `T` for `key`, for a game SDK's dispatch of gameplay behaviour (an ability's trigger, a damage modifier), which may change game state. Before the call the game's state is copied. When the provider throws:

- If nothing unrestorable changed, the copy is put back exactly, the claim is retired with the fault recorded, and the next claim on the key is called. With none left the outcome is `Retired`, and the caller runs the game's own behaviour on the restored state.
- If it ran game code, touched hardware or changed native allocations, the failure cannot be undone: the exception is rethrown naming the provider's mod, and the game stops as it does for a hook that throws.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The key. |
| `call` | `Func<T, TResult>` | What to do with the winning claim. |
| `result` | `TResult` | What `call` returned, when it ran without throwing. |

**Returns:** Whether a claim answered, none was made, or every claim failed and was retired.
