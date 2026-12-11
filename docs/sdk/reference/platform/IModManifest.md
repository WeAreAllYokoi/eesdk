# IModManifest

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

A mod's `mod.json` identity: its id, game, name, version and dependencies. A mod gets its own as
[`Mod.Manifest`](Mod.md#modmanifest).

## `IModManifest`

```csharp
public interface IModManifest
```

A mod's identity and what it depends on, as its `mod.json` declares them.

### `IModManifest.Id`

```csharp
string Id { get; }
```

The mod's id, unique among mods (`mod.json``id`).

Read-only.

### `IModManifest.GameId`

```csharp
string GameId { get; }
```

Which game the mod targets, by its mod game id (`game_id`).

Read-only.

### `IModManifest.DisplayName`

```csharp
string DisplayName { get; }
```

The name players see (`display_name`).

Read-only.

### `IModManifest.Version`

```csharp
SemanticVersion Version { get; }
```

The mod's own version (`version`).

Read-only.

### `IModManifest.Dependencies`

```csharp
IReadOnlyList<string> Dependencies { get; }
```

The mods this one needs, each an id, optionally followed by a colon and a minimum version or a version range, such as `emerald-expansion-sdk:^1.0.0`.

Read-only.
