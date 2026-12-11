# IModContent

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

One mod's content declarations, as a game SDK plugin sees them.

## `IModContent`

```csharp
public interface IModContent
```

One mod's content declarations.

The platform's [`ModContent`](IModContent.md) implements it. Get one from
[`IContentRegistry.For`](IContentRegistry.md#icontentregistryforstring-ienumerablestring).

### `IModContent.Add(string, string, Action<IRowWriter>?)`

```csharp
ContentKey Add(string kind, string name, Action<IRowWriter>? write = null)
```

Adds content: a new row of `kind`, keyed `mod-id:name`. Its numeric ID is given when the registry composes (the same one in every session of a save). Returns the key, for references from other content.

**Default:** `write` is `null`.

**Warnings.** Throws `FormatException` if the key isn't valid, `KeyNotFoundException` if the game has no such kind, and
`InvalidOperationException` if your mod already adds this name to the kind or content is composed already.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The kind, such as `species`. |
| `name` | `string` | The name in its key. |
| `write` | `Action<IRowWriter>?` | Writes the row, or `null` to keep the placeholder's. See [`IRowWriter`](IRowWriter.md). |

**Returns:** the key, for references from other content.

### `IModContent.Replace(string, ContentRef, Action<IRowWriter>, IReadOnlyList<int>?)`

```csharp
void Replace(string kind, ContentRef target, Action<IRowWriter> write, IReadOnlyList<int>? copies = null)
```

Replaces every member of an existing row. Where another mod writes a member too, the mod higher in the player's list wins, and the clash is reported.

**Default:** `copies` is `null`.

**Warnings.** Throws `KeyNotFoundException` if the game has no such kind, and `InvalidOperationException` if content is
composed already.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The kind. |
| `target` | `ContentRef` | The row. |
| `write` | `Action<IRowWriter>` | Writes the row. |
| `copies` | `IReadOnlyList<int>?` | The copies to write, such as one difficulty's, or `null` for every copy. |

### `IModContent.Patch(string, ContentRef, Action<IRowWriter>, IReadOnlyList<int>?)`

```csharp
void Patch(string kind, ContentRef target, Action<IRowWriter> write, IReadOnlyList<int>? copies = null)
```

Changes the members `write` sets of an existing row. Where another mod writes a member too, the mod higher in the player's list wins, and the clash is reported.

**Default:** `copies` is `null`.

**Warnings.** Throws `KeyNotFoundException` if the game has no such kind, and `InvalidOperationException` if content is
composed already.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The kind. |
| `target` | `ContentRef` | The row. |
| `write` | `Action<IRowWriter>` | Sets the members to change. |
| `copies` | `IReadOnlyList<int>?` | The copies to write, or `null` for every copy. |

### `IModContent.SetPair(string, ContentRef, ContentRef, uint)`

```csharp
void SetPair(string kind, ContentRef row, ContentRef column, uint value)
```

Sets one pair of a kind's square table (the type chart: how effective `row` is against `column`). Where two mods set one pair, the mod higher in the player's list wins, and the clash is reported.

**Warnings.** Throws `KeyNotFoundException` if the game has no such kind, and `InvalidOperationException` if the kind
has no square table or content is composed already.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The kind whose square table it is. |
| `row` | `ContentRef` | The row's content. |
| `column` | `ContentRef` | The column's content. |
| `value` | `uint` | The pair's value. |

### `IModContent.ModId`

```csharp
string ModId { get; }
```

The mod the declarations belong to.

Read-only.
