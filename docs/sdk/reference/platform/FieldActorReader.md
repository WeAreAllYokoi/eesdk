# FieldActorReader

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

Reads the overworld's object events and their sprites. Get it from [`FieldPresentation.Actors`](FieldPresentation.md#fieldpresentationactors).

## `FieldActorReader`

```csharp
public sealed class FieldActorReader
```

Reads the object events and their sprites, through the descriptor's `ObjectEvent`, `PlayerAvatar` and `Sprite`, under
the decompilation's member names. A member only some decompilations have is optional, and reads 0 without it. A
sprite's position is `x`, `y`, `x2` and `y2`, or `pos1` and `pos2` in a decompilation that hasn't renamed them.

### `FieldActorReader.TryReadPlayer(string?)`

```csharp
public FieldPlayerAvatar? TryReadPlayer(out string? reason)
```

The player's avatar state.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string?` | Set to why it can't be read, or `null`. |

**Returns:** the state, or `null` when the build has no `gPlayerAvatar` or the descriptor lacks a member.

### `FieldActorReader.Read(FieldCamera?)`

```csharp
public IReadOnlyList<FieldActor> Read(FieldCamera? camera)
```

Every active object event, in slot order. With a camera from the same moment, each actor's sprite is placed on the grid
too. See [`FieldCameraReader.TryRead`](FieldCameraReader.md#fieldcamerareadertryreadstring).

| Parameter | Type | Meaning |
|---|---|---|
| `camera` | `FieldCamera?` | The camera, or `null`. |

**Returns:** the actors; empty when they can't be read, and [`TryRead`](#fieldactorreadertryreadfieldcamera-string)
says why.

### `FieldActorReader.TryRead(FieldCamera?, string?)`

```csharp
public IReadOnlyList<FieldActor>? TryRead(FieldCamera? camera, out string? reason)
```

Every active object event, in slot order.

| Parameter | Type | Meaning |
|---|---|---|
| `camera` | `FieldCamera?` | The camera, or `null`. |
| `reason` | `string?` | Set to why they can't be read, or `null`. |

**Returns:** the actors, or `null` when the build has no `gObjectEvents` or the descriptor lacks a member.

### `FieldActorReader.OtherSprites()`

```csharp
public IReadOnlyList<int> OtherSprites()
```

The sprites in use that no active object event owns, such as field effects, weather and menu arrows.

**Returns:** their sprite IDs.

### `FieldActorReader.Player`

```csharp
public FieldPlayerAvatar Player { get; }
```

The player's avatar state.

Read-only.

**Warnings.** Throws `InvalidOperationException` when the build has no `gPlayerAvatar` or the descriptor lacks a
member. [`TryReadPlayer`](#fieldactorreadertryreadplayerstring) says which.
