# ContentRef

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

A way to name content that doesn't depend on the numbers it gets.

## `ContentRef`

```csharp
public readonly record struct ContentRef
```

A content ID in a form that doesn't depend on the numbers content is given: one of the build's names, such as
`SPECIES_PIKACHU`; an added key, such as `my-mod:sylveon-alola`; or a number. It's resolved when the content registry
composes every mod's content. Exactly one of [`Id`](#contentrefid), [`BaseName`](#contentrefbasename) and
[`Key`](#contentrefkey) is set, except in `default(ContentRef)`, which names nothing: none is set, and its `ToString()`
throws `InvalidOperationException`.

A string converts to one implicitly, so SDK calls that take a `ContentRef` take `"SPECIES_PIKACHU"` or
`"my-mod:sylveon-alola"` as they are.

**Example:**

```csharp
ContentRef pikachu = "SPECIES_PIKACHU";
ContentRef mine = ContentRef.Added(new ContentKey(mod.Manifest.Id, "sylveon-alola"));
```

### `ContentRef.Of(uint)`

```csharp
public static ContentRef Of(uint id)
```

A content ID by number.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The number. |

**Returns:** the reference.

### `ContentRef.Base(string)`

```csharp
public static ContentRef Base(string name)
```

A content ID by one of the build's names, such as `SPECIES_PIKACHU`. The name is looked up when content is composed.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name. |

**Returns:** the reference.

**Warnings.** Throws `ArgumentNullException` if `name` is null.

### `ContentRef.Added(ContentKey)`

```csharp
public static ContentRef Added(ContentKey key)
```

Content a mod adds, by its key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ContentKey` | The key. See [`ContentKey`](ContentKey.md). |

**Returns:** the reference.

**Warnings.** Throws `FormatException` if the key isn't valid.

### `ContentRef.Parse(string)`

```csharp
public static ContentRef Parse(string text)
```

Reads a reference: a number if it's one, a content key if it has a `:`, and one of the build's names otherwise.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the reference.

**Warnings.** Throws `ArgumentNullException` if `text` is null, and `FormatException` for text with a `:` that isn't a
content key.

### `ContentRef.ToString()`

```csharp
public override string ToString()
```

The reference as text.

**Returns:** the number, the name or the key.

### `ContentRef.implicit operator ContentRef(string)`

```csharp
public static implicit operator ContentRef(string text)
```

A reference from a string, as [`Parse`](#contentrefparsestring) reads it.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the reference.

**Warnings.** The same as [`Parse`](#contentrefparsestring).

### `ContentRef.Id`

```csharp
public uint? Id { get; }
```

The number, for a reference by number; otherwise `null`.

Read-only.

### `ContentRef.BaseName`

```csharp
public string? BaseName { get; }
```

The build's name, for a reference by name; otherwise `null`.

Read-only.

### `ContentRef.Key`

```csharp
public ContentKey? Key { get; }
```

The key, for content a mod adds; otherwise `null`.

Read-only.
