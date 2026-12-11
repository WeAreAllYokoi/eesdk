# ModLog

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

Your mod's log. Get it from [`Mod.Log`](Mod.md#modlog).

## `ModLog`

```csharp
public sealed class ModLog
```

Where your mod tells the player, or whoever is looking into a problem, what it's doing. Each line is marked with your
mod's ID and its level. A host shows them as it likes; with no host listening, they go to the console's error output.

**Example:**

```csharp
mod.Log.Info("Loaded 12 new maps");
```

### `ModLog.Info(string)`

```csharp
public void Info(string message)
```

Writes something worth knowing.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | The line. |

### `ModLog.Warn(string)`

```csharp
public void Warn(string message)
```

Writes about something that looks wrong, but that your mod can live with.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | The line. |

### `ModLog.Error(string)`

```csharp
public void Error(string message)
```

Writes about something that went wrong. It only writes: to stop, throw.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | The line. |

### `ModLog(string, Action<ModLogEntry>)`

```csharp
public ModLog(string mod, Action<ModLogEntry> write)
```

A log for the mod with id `mod` whose entries go to `write`. The host makes one for each mod; a mod uses its own,
[`mod.Log`](Mod.md#modlog).

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `string` | The mod's id. |
| `write` | `Action<ModLogEntry>` | Where the entries go. |
