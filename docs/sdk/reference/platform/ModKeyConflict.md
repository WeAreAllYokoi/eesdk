# ModKeyConflict

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

Two or more mods claiming the same key, and which one's claim is used.

## `ModKeyConflict`

```csharp
public sealed record ModKeyConflict
```

Two or more mods claiming the same key, through any keyed claim:
[`Mod.Provide<T>(ModKey, T)`](Mod.md#modprovidetmodkey-t), a resource source
([`mod.Resources.Conflicts`](IResourceStore.md#iresourcestoreconflicts)) or a sound route
([`AudioRouting.Conflicts`](IAudioRouting.md#iaudioroutingconflicts)). The claim of the one named
[`Winner`](#modkeyconflictwinner), the mod highest in the player's list, is used. A game SDK reports them too, such as
`GameTimeEncounters.Conflicts`.

### `ModKeyConflict(ModKey, string, IReadOnlyList<string>)`

```csharp
public ModKeyConflict(ModKey Key, string Winner, IReadOnlyList<string> Others)
```

Describes a clash. The runtime makes these; one a mod makes itself describes nothing.

| Parameter | Type | Meaning |
|---|---|---|
| `Key` | `ModKey` | The key. |
| `Winner` | `string` | The mod whose claim is used. |
| `Others` | `IReadOnlyList<string>` | The other mods with a claim, in the player's order. |

### `ModKeyConflict.Key`

```csharp
public ModKey Key { get; init; }
```

The key. See [`ModKey`](ModKey.md).

Set when the object is created (`init`), read-only after that.

### `ModKeyConflict.Winner`

```csharp
public string Winner { get; init; }
```

The ID of the mod whose claim is used: the one highest in the player's list.

Set when the object is created (`init`), read-only after that.

### `ModKeyConflict.Others`

```csharp
public IReadOnlyList<string> Others { get; init; }
```

The IDs of the other mods with a claim, in the player's order.

Set when the object is created (`init`), read-only after that.
