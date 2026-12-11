# Terminator

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

Where a list or table ends.

## `Terminator`

```csharp
public sealed record Terminator
```

Where a list or table ends: at the first element whose [`Field`](#terminatorfield), or the element itself when that's
`null`, equals [`Value`](#terminatorvalue).

### `Terminator(string?, long)`

```csharp
public Terminator(string? Field, long Value)
```

Describes an end. The descriptor makes these when it's read.

| Parameter | Type | Meaning |
|---|---|---|
| `Field` | `string?` | The member that holds the end value. |
| `Value` | `long` | The end value. |

### `Terminator.Field`

```csharp
public string? Field { get; init; }
```

The member that holds the end value, or `null` when the elements are plain numbers.

Set when the object is created (`init`), read-only after that.

### `Terminator.Value`

```csharp
public long Value { get; init; }
```

The value that ends the list.

Set when the object is created (`init`), read-only after that.
