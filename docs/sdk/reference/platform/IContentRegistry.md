# IContentRegistry

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Content`.

The content registry as a game SDK plugin sees it: the build's content kinds, and each mod's declarations.

## `IContentRegistry`

```csharp
public interface IContentRegistry
```

The build's content tables, which mods add rows to and change while they load. The registry composes every mod's declarations when the relocations freeze, in the player's order, and gives added content the same numeric ID in every session of a save.

The platform's [`ContentRegistry`](IContentRegistry.md) implements it. A plugin gets one from
`IPluginContext.CreateContentRegistry`, which installs it.

### `IContentRegistry.Install(ISaveStore?)`

```csharp
void Install(ISaveStore? store)
```

Makes this the running game's registry: it composes when the relocations freeze, and keeps its ID map in `store` (when there is one), committed with the game state.

**Warnings.** The platform's registry throws `ArgumentException` if `store` isn't the platform's [`NativeSaveStore`](ISaveStore.md).

| Parameter | Type | Meaning |
|---|---|---|
| `store` | `ISaveStore?` | The native save, or `null` for none. See [`ISaveStore`](ISaveStore.md). |

### `IContentRegistry.For(string, IEnumerable<string>?)`

```csharp
IModContent For(string modId, IEnumerable<string>? dependencies = null)
```

The content declarations of one mod. A mod depends on the mods in `dependencies`, which compose before it.

**Default:** `dependencies` is `null`.

**Warnings.** Throws `ArgumentNullException` if `modId` is null, `ArgumentException` if it's empty or white space, and
`InvalidOperationException` once the registry has composed.

| Parameter | Type | Meaning |
|---|---|---|
| `modId` | `string` | The mod's ID. |
| `dependencies` | `IEnumerable<string>?` | The IDs of the mods it depends on, or `null`. |

**Returns:** the mod's declarations. See [`IModContent`](IModContent.md).

### `IContentRegistry.RankOf(string)`

```csharp
int RankOf(string modId)
```

Where a mod ranks in the player's list (lower ranks win), which orders content the registry composes.

| Parameter | Type | Meaning |
|---|---|---|
| `modId` | `string` | The mod's id. |

**Returns:** its rank.

### `IContentRegistry.EncodeText(string)`

```csharp
byte[] EncodeText(string text)
```

A string in the game's text encoding, as the registry writes text members.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The text. |

**Returns:** the encoded bytes, as the encoder the registry was made with returns them.

### `IContentRegistry.Resolve(string, ContentRef)`

```csharp
uint Resolve(string kind, ContentRef reference)
```

The numeric ID of a row of `kind`: a number as it is (unchecked), a base row's by its name, or the ID an added row was
given. Added rows have IDs once the registry has composed.

**Warnings.** Throws `KeyNotFoundException` if no mod added the row or it is asked for before the registry has composed,
and, for a base name, if the kind is unknown, has no names, or the build has no row of that name.

| Parameter | Type | Meaning |
|---|---|---|
| `kind` | `string` | The content kind. |
| `reference` | `ContentRef` | The row. See [`ContentRef`](ContentRef.md). |

**Returns:** the row's ID.

### `IContentRegistry.CreateWriter(StructLayout, byte[], string)`

```csharp
IRowWriter CreateWriter(StructLayout layout, byte[] row, string modId)
```

A writer of one struct a mod builds outside the registry's tables, such as a map's header, events or layout: references
resolve through the registry, text is encoded as the registry encodes it, and data is placed in native memory the mod
owns. It has no rows to copy from: its `ReadRowOf` throws `NotSupportedException`.

**Warnings.** Throws `ArgumentNullException` if `layout` or `row` is null, and `ArgumentException` if `row` is not the
layout's size or `modId` is blank.

| Parameter | Type | Meaning |
|---|---|---|
| `layout` | `StructLayout` | The struct's layout, from the build's descriptor. See [`StructLayout`](StructLayout.md). |
| `row` | `byte[]` | The struct's bytes, exactly the layout's size, which the writer changes in place. |
| `modId` | `string` | The mod the struct and the data it places belong to. |

**Returns:** the writer. See [`IRowWriter`](IRowWriter.md).

### `IContentRegistry.Kinds`

```csharp
IReadOnlyDictionary<string, ContentKind> Kinds { get; }
```

The game's content kinds, by name.

Read-only.

### `IContentRegistry.Report`

```csharp
CompositionReport? Report { get; }
```

What the last composition did, or null before it.

Read-only.

### `IContentRegistry.Composing`

```csharp
event Action? Composing
```

Runs when the registry composes, before it reads any original table: for writes the base data must hold before mods build on it (a configuration option's measured cells of the type chart, which a mod's own pairs then override).

### `IContentRegistry.Descriptor`

```csharp
GameApiDescriptor Descriptor { get; }
```

The build's descriptor the registry was made for. See [`GameApiDescriptor`](GameApiDescriptor.md).

Read-only.

### `IContentRegistry.ModIds`

```csharp
IEnumerable<string> ModIds { get; }
```

The mods the registry holds declarations for, by id: every mod that asked for its declarations ([`For`](#icontentregistryforstring-ienumerablestring)).

Read-only.
