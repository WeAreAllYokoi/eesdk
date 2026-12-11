# CompositionReport

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

What composing every mod's content did. Get it from [`ContentRegistry.Report`](IContentRegistry.md#icontentregistryreport)
once the game has started.

## `CompositionReport`

```csharp
public sealed class CompositionReport
```

What composing every mod's content did: the order, the IDs added content got, the keys kept out, the refused writes, and
each kind's count.

### `CompositionReport()`

```csharp
public CompositionReport()
```

Makes an empty report, for its required properties to be set. The content registry makes the real one.

### `CompositionReport.Order`

```csharp
public required IReadOnlyList<string> Order { get; init; }
```

The IDs of the mods, in the order their content was composed. See [`ModContent`](IModContent.md).

Set when the object is created (`init`), read-only after that. Required.

### `CompositionReport.Added`

```csharp
public required IReadOnlyDictionary<string, IReadOnlyDictionary<ContentKey, uint>> Added { get; init; }
```

Every added key and the ID it has, by kind.

Set when the object is created (`init`), read-only after that. Required.

### `CompositionReport.Quarantined`

```csharp
public required IReadOnlyDictionary<string, IReadOnlyList<ContentKey>> Quarantined { get; init; }
```

By kind, the keys the save knows that no mod added this session. Their IDs keep placeholder rows, and are never given
to other content.

Set when the object is created (`init`), read-only after that. Required.

### `CompositionReport.Conflicts`

```csharp
public required IReadOnlyList<ContentConflict> Conflicts { get; init; }
```

The writes refused because another mod wrote the same member first.

Set when the object is created (`init`), read-only after that. Required.

### `CompositionReport.Counts`

```csharp
public required IReadOnlyDictionary<string, uint> Counts { get; init; }
```

Each kind's count, as the game's counts table has it now.

Set when the object is created (`init`), read-only after that. Required.
