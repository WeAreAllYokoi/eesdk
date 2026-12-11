# ModSaveFileEventArgs

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

What the runtime tells you about the game's save when it's read or written.

## `ModSaveFileEventArgs`

```csharp
public sealed record ModSaveFileEventArgs
```

What [`Mod.SaveLoaded`](Mod.md#modsaveloaded) and [`Mod.SaveWritten`](Mod.md#modsavewritten) tell you about the save.

### `ModSaveFileEventArgs(string, bool)`

```csharp
public ModSaveFileEventArgs(string Path, bool Existed)
```

Describes a save. The runtime makes these; one a mod makes itself describes nothing.

| Parameter | Type | Meaning |
|---|---|---|
| `Path` | `string` | Where the save file is. On a game server the save isn't a file: it names the player's character in the server's save store (`save store <account>/<slot>`). |
| `Existed` | `bool` | Whether there was a save. |

### `ModSaveFileEventArgs.Path`

```csharp
public string Path { get; init; }
```

Where the save file is. On a game server the save isn't a file: it names the player's character in the server's save store (`save store <account>/<slot>`).

Set when the object is created (`init`), read-only after that.

### `ModSaveFileEventArgs.Existed`

```csharp
public bool Existed { get; init; }
```

For [`SaveLoaded`](Mod.md#modsaveloaded), whether there was a save to read, which there isn't on a new game. For
[`SaveWritten`](Mod.md#modsavewritten), whether there was a save file before this write.

Set when the object is created (`init`), read-only after that.
