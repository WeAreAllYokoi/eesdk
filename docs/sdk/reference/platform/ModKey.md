# ModKey

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

A stable name for something a mod or the game owns.

## `ModKey`

```csharp
public readonly record struct ModKey
```

A stable name for something a mod or the game owns: `namespace:name`, such as `follower:sprites/eevee`,
`game:music/route101` or `minimap:toggle`. The namespace is a mod's ID, or [`Game`](#modkeygame) for what the game
itself has, which a game SDK names. The name can use `/` to group.

Keys name resources, input actions, songs, claims and mod state. They never depend on a number, an address or the order
things loaded in, so they mean the same in every run. Two keys are equal when both parts are, compared exactly.

**Example:**

```csharp
var key = ModKey.Of(mod.Manifest.Id, "sprites/badge");
bool ours = !key.IsGame;
```

### `ModKey.Game`

```csharp
public const string Game = "game"
```

The namespace of what the game itself has.

Read-only.

### `ModKey.Of(string, string)`

```csharp
public static ModKey Of(string ns, string name)
```

A key from its two parts.

| Parameter | Type | Meaning |
|---|---|---|
| `ns` | `string` | The namespace. |
| `name` | `string` | The name. |

**Returns:** the key.

**Warnings.** Throws `FormatException` if a part isn't valid. See [`Parse`](#modkeyparsestring).

### `ModKey.Parse(string)`

```csharp
public static ModKey Parse(string key)
```

Reads `namespace:name`. The namespace is lower-case letters, digits, `.`, `_` and `-`. The name is letters of either
case, digits, `.`, `_`, `-` and `/`, neither starting nor ending with `/`, and with no empty part between two.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `string` | The text. |

**Returns:** the key.

**Warnings.** Throws `FormatException` if it isn't a key.

### `ModKey.TryParse(string?, ModKey)`

```csharp
public static bool TryParse(string? key, out ModKey parsed)
```

Reads `namespace:name`, if it's a key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `string?` | The text, or `null`. |
| `parsed` | `ModKey` | Set to the key, or to the default when it isn't one. |

**Returns:** `true` if it's a key.

### `ModKey.ToString()`

```csharp
public override string ToString()
```

The key as text.

**Returns:** `namespace:name`.

### `ModKey.Namespace`

```csharp
public string Namespace { get; }
```

A mod's ID, or [`Game`](#modkeygame).

Read-only.

### `ModKey.Name`

```csharp
public string Name { get; }
```

The name inside the namespace.

Read-only.

### `ModKey.IsGame`

```csharp
public bool IsGame { get; }
```

Whether the key names something of the game's own.

Read-only.
