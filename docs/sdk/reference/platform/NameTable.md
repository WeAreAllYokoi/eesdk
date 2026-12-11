# NameTable

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

One of a build's tables of names and numbers, such as its flags or species. Get one from a
[`StateLayout`](StateLayout.md).

## `NameTable`

```csharp
public sealed class NameTable
```

A table of a build's names and their numbers, such as `FLAG_BADGE01_GET` or `SPECIES_PIKACHU`. Names are matched
without regard to case. When several names share a number, the first in ordinal order is that number's name.

**Example:**

```csharp
var species = game.Layout.StateLayout!.Species;
int pikachu = species.Resolve("SPECIES_PIKACHU");
string shown = species.Describe(pikachu);
```

### `NameTable.Resolve(string)`

```csharp
public int Resolve(string nameOrNumber)
```

The number of a name, or of a number written as text, in decimal or with `0x` for hexadecimal. Spaces around it are
ignored.

| Parameter | Type | Meaning |
|---|---|---|
| `nameOrNumber` | `string` | The name or number. |

**Returns:** the number.

**Warnings.** Throws `ArgumentException` if it's neither a name in the table nor a number.

### `NameTable.NameOf(int)`

```csharp
public string? NameOf(int value)
```

The name of a number.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `int` | The number. |

**Returns:** the name, or `null` if no name has the number.

### `NameTable.Describe(int)`

```csharp
public string Describe(int value)
```

A number for a message: its name, or the number in hexadecimal when it has none.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `int` | The number. |

**Returns:** the name, or text such as `0x1F`.

### `NameTable.Contains(int)`

```csharp
public bool Contains(int value)
```

Whether a name has the number.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `int` | The number. |

**Returns:** `true` if one does.

### `NameTable.Count`

```csharp
public int Count { get; }
```

How many names the table has.

Read-only.
