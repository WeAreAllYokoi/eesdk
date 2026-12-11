# StructLayout

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Descriptors`.

The layout of one of the build's structs. Get one from
[`GameApiDescriptor.Struct`](GameApiDescriptor.md#gameapidescriptorstructstring).

## `StructLayout`

```csharp
public sealed class StructLayout
```

The layout of one struct of the build, as its compiler laid it out.

**Example:**

```csharp
var mons = game.Layout.Descriptor.Struct("BattlePokemon");
int hpOffset = mons["hp"].Offset;
```

### `StructLayout.TryGetField(string, FieldLayout?)`

```csharp
public bool TryGetField(string name, out FieldLayout? field)
```

A member by its C name or path, if the struct has it.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The member's name or path. |
| `field` | `FieldLayout?` | Set to the member, or `null`. See [`FieldLayout`](FieldLayout.md). |

**Returns:** `true` if the struct has it.

### `StructLayout.Access(string)`

```csharp
public FieldAccess Access(string name)
```

The ready-made reader for a member.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The member's name or path. |

**Returns:** the reader. See [`FieldAccess`](FieldAccess.md).

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member.

### `StructLayout.Name`

```csharp
public string Name { get; }
```

The C struct tag.

Read-only.

### `StructLayout.Size`

```csharp
public int Size { get; }
```

Its size in this build, as `sizeof` gives it.

Read-only.

### `StructLayout.Alignment`

```csharp
public int Alignment { get; }
```

Its alignment in this build, as `_Alignof` gives it.

Read-only.

### `StructLayout.Fields`

```csharp
public IReadOnlyList<FieldLayout> Fields { get; }
```

The members, in declaration order. The members of anonymous structs and unions are listed by path, such as
`zMove.effect`.

Read-only.

### `StructLayout[string]`

```csharp
public FieldLayout this[string name] { get; }
```

A member by its C name or path.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The member's name or path. |

Read-only.

**Warnings.** Throws `KeyNotFoundException` if the struct has no such member.
