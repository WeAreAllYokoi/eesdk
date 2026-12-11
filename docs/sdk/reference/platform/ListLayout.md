# ListLayout

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

What a pointer member points at. Get one from [`GameApiDescriptor.Lists`](GameApiDescriptor.md#gameapidescriptorlists).

## `ListLayout`

```csharp
public sealed class ListLayout
```

What a pointer member points at: the element, and how the list's length is known. A content row's lists are written
with [`IRowWriter.SetList`](IRowWriter.md#irowwritersetliststring-ienumerableactionirowwriter) and
[`IRowWriter.SetScalarList`](IRowWriter.md#irowwritersetscalarliststring-ienumerablelong).

### `ListLayout.Field`

```csharp
public string Field { get; }
```

The pointer member, as `Struct.field`.

Read-only.

### `ListLayout.Element`

```csharp
public string Element { get; }
```

The element: a struct tag or a scalar type.

Read-only.

### `ListLayout.CountField`

```csharp
public string? CountField { get; }
```

The member of the same struct that holds the element count, such as `Trainer.partySize`, or `null` if none does.

Read-only.

### `ListLayout.Until`

```csharp
public Terminator? Until { get; }
```

The element that ends the list, or `null` if none does. See [`Terminator`](Terminator.md).

Read-only.

### `ListLayout.Dimensions`

```csharp
public IReadOnlyList<int> Dimensions { get; }
```

A fixed element count, if the list has one; otherwise empty.

Read-only.
