# ContentKey

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

The lasting name of content a mod adds.

## `ContentKey`

```csharp
public readonly record struct ContentKey
```

The lasting name of content a mod adds: the mod's ID and a name the mod chooses, `mod-id:name`. It never depends on the
number the content gets: each save records which number each key was given, and the key keeps it. Scripts, shops and
other things a mod defines are keyed the same way.

Two keys are equal when both parts are, compared exactly.

### `ContentKey(string, string)`

```csharp
public ContentKey(string ModId, string Name)
```

A key from its parts. It isn't checked: see [`Validate`](#contentkeyvalidate).

| Parameter | Type | Meaning |
|---|---|---|
| `ModId` | `string` | The mod's ID. |
| `Name` | `string` | The name. |

### `ContentKey.Parse(string)`

```csharp
public static ContentKey Parse(string text)
```

Reads `mod-id:name`, with exactly one `:`, and checks both parts.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the key.

**Warnings.** Throws `ArgumentNullException` if `text` is null, and `FormatException` if it isn't a content key.

### `ContentKey.Validate()`

```csharp
public void Validate()
```

Checks both parts are 1 to 96 letters, digits, `-`, `_` and `.`.

**Warnings.** Throws `FormatException` if a part is empty, too long, or has another character.

### `ContentKey.ToString()`

```csharp
public override string ToString()
```

The key as text.

**Returns:** `mod-id:name`.

### `ContentKey.ModId`

```csharp
public string ModId { get; init; }
```

The ID of the mod that owns the content.

Set when the object is created (`init`), read-only after that.

### `ContentKey.Name`

```csharp
public string Name { get; init; }
```

The name the mod chose.

Set when the object is created (`init`), read-only after that.
