# ContentKind

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

One kind of content mods can add to or change, as a game SDK declares it.

## `ContentKind`

```csharp
public sealed record ContentKind
```

One kind of content of a game that mods can add to or change, such as species, moves or items: the table its rows live
in, where added IDs start, and the member of the game's counts table that says how many there are. A game's SDK declares
its kinds; the Emerald Expansion SDK's are in [`ExpansionContent`](../Content/ExpansionContent.md). A mod reads them;
it doesn't make them.

### `ContentKind()`

```csharp
public ContentKind()
```

Makes an empty kind, for its required properties to be set. A game SDK does this.

### `ContentKind.Name`

```csharp
public required string Name { get; init; }
```

The kind's name, as the descriptor's content tags use it, such as `species`.

Set when the object is created (`init`), read-only after that. Required.

### `ContentKind.CountField`

```csharp
public required string CountField { get; init; }
```

The member of the counts table that holds the kind's count, such as `species`.

Set when the object is created (`init`), read-only after that. Required.

### `ContentKind.FirstAdded`

```csharp
public required uint FirstAdded { get; init; }
```

The first ID added content gets. The IDs below it are the build's own, and its reserved values.

Set when the object is created (`init`), read-only after that. Required.

### `ContentKind.Table`

```csharp
public string? Table { get; init; }
```

The movable table the kind's rows live in, or `null` for a kind that's only numbers, such as Pokédex numbers.

Set when the object is created (`init`), read-only after that.

### `ContentKind.RowStruct`

```csharp
public string? RowStruct { get; init; }
```

The struct one row is.

Set when the object is created (`init`), read-only after that.

### `ContentKind.AddedRowsOnly`

```csharp
public bool AddedRowsOnly { get; init; }
```

Whether the table holds only added rows, from [`FirstAdded`](#contentkindfirstadded), rather than every ID from 0, as
for trainers. The count is then the number of added rows.

Set when the object is created (`init`), read-only after that.

### `ContentKind.Copies`

```csharp
public int Copies { get; init; }
```

How many copies of each row the table has, one after another, such as one per difficulty.

**Default:** 1.

Set when the object is created (`init`), read-only after that.

### `ContentKind.FallbackCopy`

```csharp
public int? FallbackCopy { get; init; }
```

The copy the game uses when a row's own copy is absent, or `null` when every copy stands alone. For trainers it's
`DIFFICULTY_NORMAL`, used when a difficulty's row has no party.

Set when the object is created (`init`), read-only after that.

### `ContentKind.IsAbsentCopy`

```csharp
public Func<StructLayout, byte[], bool>? IsAbsentCopy { get; init; }
```

Whether a copy of a row is absent, so the game uses [`FallbackCopy`](#contentkindfallbackcopy) instead.

Set when the object is created (`init`), read-only after that.

### `ContentKind.Names`

```csharp
public string? Names { get; init; }
```

The descriptor's name table for the build's own IDs, such as `species`, or `null`.

Set when the object is created (`init`), read-only after that.

### `ContentKind.Placeholder`

```csharp
public uint Placeholder { get; init; }
```

A harmless row of the build's that new rows start from, and that quarantined and reserved IDs show. It applies to
kinds that hold every ID; for a kind with [`AddedRowsOnly`](#contentkindaddedrowsonly), new rows start from the added
table's row 0.

Set when the object is created (`init`), read-only after that.

### `ContentKind.BaseTable`

```csharp
public string? BaseTable { get; init; }
```

For a kind with [`AddedRowsOnly`](#contentkindaddedrowsonly), the table that keeps the build's own rows, for replacing
or patching them.

Set when the object is created (`init`), read-only after that.

### `ContentKind.BaseTableRows`

```csharp
public uint BaseTableRows { get; init; }
```

How many rows [`BaseTable`](#contentkindbasetable) has in each copy.

Set when the object is created (`init`), read-only after that.

### `ContentKind.Matrix`

```csharp
public string? Matrix { get; init; }
```

A movable square table indexed by two IDs of the kind, whose rows are as long as the kind's count, such as the type
chart; or `null`. It grows with the kind, and pairs nothing sets hold [`MatrixDefault`](#contentkindmatrixdefault).

Set when the object is created (`init`), read-only after that.

### `ContentKind.MatrixElementSize`

```csharp
public int MatrixElementSize { get; init; }
```

The size of one [`Matrix`](#contentkindmatrix) element, in bytes.

**Default:** 4.

Set when the object is created (`init`), read-only after that.

### `ContentKind.MatrixDefault`

```csharp
public uint MatrixDefault { get; init; }
```

The value of a [`Matrix`](#contentkindmatrix) pair nothing sets.

Set when the object is created (`init`), read-only after that.

### `ContentKind.ValidateRow`

```csharp
public Func<StructLayout, byte[], byte[]?, string?>? ValidateRow { get; init; }
```

What a row of the kind may not hold, checked as each mod's row is composed. It's given the row's layout, the row as the
mod wrote it, and the row before, or `null` for an added one, and returns why the row is refused, or `null`. A refused
row fails composition, naming the mod.

Set when the object is created (`init`), read-only after that.

### `ContentKind.TableSymbol`

```csharp
public string TableSymbol { get; }
```

[`Table`](#contentkindtable), for a registry path that only a kind declaring it reaches.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the kind declares no table.

### `ContentKind.RowStructName`

```csharp
public string RowStructName { get; }
```

[`RowStruct`](#contentkindrowstruct), for a registry path that only a kind declaring it reaches.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the kind declares no row struct.

### `ContentKind.MatrixSymbol`

```csharp
public string MatrixSymbol { get; }
```

[`Matrix`](#contentkindmatrix), for a registry path that only a kind declaring it reaches.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the kind declares no matrix.

### `ContentKind.BaseTableSymbol`

```csharp
public string BaseTableSymbol { get; }
```

[`BaseTable`](#contentkindbasetable), for a registry path that only a kind declaring it reaches.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the kind declares no base table.
