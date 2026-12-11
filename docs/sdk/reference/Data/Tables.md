# Tables.cs

Source: `src/EmeraldExpansion.Sdk/Data/Tables.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

The build's read-only data tables, indexed by ID. [`ExpansionGame`](../ExpansionGame.Data.md#expansiongamespecies) hands
them out as `game.Species`, `game.Moves`, `game.Items` and so on. [Game data](https://github.com/WeAreAllYokoi/eesdk/wiki/Game-data) shows them in
use.

## `DataTable<T>`

```csharp
public sealed class DataTable<T> : IReadOnlyList<T> where T : struct
```

One of the build's read-only data tables, such as `gSpeciesInfo` or `gMovesInfo`, indexed by ID.

The address is the loaded build's, and the length and entry size come from its layout. An ID outside the table throws
rather than reading whatever comes after it. An entry doesn't copy anything: it reads the cartridge in place when you
read one of its members, which costs the game no cycles.

**Example:**

```csharp
var pikachu = game.Species["SPECIES_PIKACHU"];
mod.Log.Info($"{pikachu.Name}: {pikachu.BaseHP} HP, {game.Types[pikachu.Type1].Name}");
```

### `DataTable<T>.Symbol`

```csharp
public string Symbol { get; }
```

The table's symbol, such as `gSpeciesInfo`.

Read-only.

### `DataTable<T>.Address`

```csharp
public uint Address { get; }
```

Where the table starts in the running build. If content composition moved the table, this follows it.

Read-only.

### `DataTable<T>.Count`

```csharp
public int Count { get; }
```

How many entries the table has: its declared length in this build. IDs run from 0 to `Count - 1`. Rows that mods add
aren't counted; [`WithComposedContent`](#datatabletwithcomposedcontent) gives a view that counts them.

Read-only.

### `DataTable<T>.Stride`

```csharp
public int Stride { get; }
```

The size of one entry, in bytes.

Read-only.

### `DataTable<T>.WithComposedContent()`

```csharp
public DataTable<T> WithComposedContent()
```

A view of the table that includes the rows mods added.

The ordinary view keeps the build's declared count. This one has the count the registry composed, and follows the
table to wherever composition moved it. Added rows have no new constant names: reach them by number, or by the ID the
registry gave a content key.

**Returns:** the composed view.

**When it fires:** call it after content has been composed, which happens as the game starts.

**Warnings.** Throws `InvalidOperationException` if content hasn't been composed yet, and `NotSupportedException` if
the table isn't a registry table with one row per ID (trainers, for instance, have one row per difficulty).

**Example:**

```csharp
var species = game.Species.WithComposedContent();
mod.Log.Info($"{species.Count} species, {species.Count - game.Species.Count} of them added by mods.");
```

### `DataTable<T>[int]`

```csharp
public T this[int id] { get; }
```

The entry for an ID.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The ID, from 0 to `Count - 1`. |

Read-only.

**Warnings.** Throws `ArgumentOutOfRangeException` if the table has no entry `id`.

### `DataTable<T>[string]`

```csharp
public T this[string name] { get; }
```

The entry for one of the build's names, such as `game.Species["SPECIES_PIKACHU"]`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name. |

Read-only.

**Warnings.** Throws `ArgumentNullException` if `name` is null, `KeyNotFoundException` if the build has no such name,
and `ArgumentOutOfRangeException` if the name's value is outside the table, as a count such as `MOVES_COUNT` is. Throws `NotSupportedException` if the layout
has no names for this table's IDs; use the number instead.

### `DataTable<T>.Contains(int)`

```csharp
public bool Contains(int id)
```

Whether the table has an entry for an ID.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The ID. |

**Returns:** `true` if `id` is from 0 to `Count - 1`.

### `DataTable<T>.AddressOf(int)`

```csharp
public uint AddressOf(int id)
```

Where the entry for an ID is.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `int` | The ID. |

**Returns:** the entry's address.

**Warnings.** Throws `ArgumentOutOfRangeException` if the table has no entry `id`.

### `DataTable<T>.GetEnumerator()`

```csharp
public IEnumerator<T> GetEnumerator()
```

Goes through every entry, from ID 0 up.

**Returns:** the enumerator.
