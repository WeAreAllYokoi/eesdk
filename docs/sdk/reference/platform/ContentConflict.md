# ContentConflict

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

One clash the content registry settled as the game started: two mods wrote the same member of a row. A
[`CompositionReport`](CompositionReport.md) lists them.

## `ContentConflict`

```csharp
public sealed record ContentConflict
```

A field two mods wrote: the game has the value of the mod higher in the player's list.

### `ContentConflict(string, uint, string, string, string)`

```csharp
public ContentConflict(string Kind, uint Id, string Field, string Kept, string Refused)
```

A field two mods wrote: the game has the value of the mod higher in the player's list.

| Parameter | Type | Meaning |
|---|---|---|
| `Kind` | `string` | The content kind. |
| `Id` | `uint` | The row's ID. |
| `Field` | `string` | The member, or `*` for a whole-row replacement. |
| `Kept` | `string` | The mod whose value the game has: the one higher in the player's list. |
| `Refused` | `string` | The mod whose write was not used. |

### `ContentConflict.Kind`

```csharp
public string Kind { get; init; }
```

The content kind.

Set when the object is created (`init`), read-only after that.

### `ContentConflict.Id`

```csharp
public uint Id { get; init; }
```

The row's ID.

Set when the object is created (`init`), read-only after that.

### `ContentConflict.Field`

```csharp
public string Field { get; init; }
```

The member, or `*` for a whole-row replacement.

Set when the object is created (`init`), read-only after that.

### `ContentConflict.Kept`

```csharp
public string Kept { get; init; }
```

The mod whose value the game has: the one higher in the player's list.

Set when the object is created (`init`), read-only after that.

### `ContentConflict.Refused`

```csharp
public string Refused { get; init; }
```

The mod whose write was not used.

Set when the object is created (`init`), read-only after that.
