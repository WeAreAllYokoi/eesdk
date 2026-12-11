# Gen3MapId

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

A map's identity, as the field readers report it.

## `Gen3MapId`

```csharp
public readonly record struct Gen3MapId
```

A map's identity as the field readers report it: one 32-bit value, the map's group shifted up 8 bits and its number,
for every Gen III build. Retail builds, and Expansion builds before 37, store a group and a number; Expansion
from build 37 stores the value itself, and its maps added while the game runs start at
[`FirstAdded`](#gen3mapidfirstadded) and have neither.

### `Gen3MapId.FirstAdded`

```csharp
public const uint FirstAdded = 65536
```

The first value of a map added while the game runs, Expansion's `FIRST_ADDED_MAP`. No retail build has one.

Read-only.

### `Gen3MapId(uint)`

```csharp
public Gen3MapId(uint Value)
```

A map by its value.

| Parameter | Type | Meaning |
|---|---|---|
| `Value` | `uint` | The map's value. |

### `Gen3MapId(int, int)`

```csharp
public Gen3MapId(int group, int num)
```

One of the build's own maps, by its group and its number in the group.

| Parameter | Type | Meaning |
|---|---|---|
| `group` | `int` | The group, 0 to 255. |
| `num` | `int` | The number in the group, 0 to 255. |

**Warnings.** Throws `ArgumentOutOfRangeException` if the group or the number isn't 0 to 255.

### `Gen3MapId.ToString()`

```csharp
public override string ToString()
```

The map for a log line.

**Returns:** `map group.number`, or `map 0x…` for an added map.

### `Gen3MapId.Value`

```csharp
public uint Value { get; init; }
```

The map's value.

Set when the object is created (`init`), read-only after that.

### `Gen3MapId.IsAdded`

```csharp
public bool IsAdded { get; }
```

Whether it's a map added while the game runs, rather than one of the build's own.

Read-only.

### `Gen3MapId.Group`

```csharp
public int Group { get; }
```

The map's group, as `MAP_GROUP` gives it.

Read-only.

**Warnings.** Throws `InvalidOperationException` for an added map, which has no group.

### `Gen3MapId.Num`

```csharp
public int Num { get; }
```

The map's number in its group, as `MAP_NUM` gives it.

Read-only.

**Warnings.** Throws `InvalidOperationException` for an added map, which has no number.
