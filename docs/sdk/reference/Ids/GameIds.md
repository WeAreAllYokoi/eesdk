# GameIds.cs

Source: `src/EmeraldExpansion.Sdk/Ids/GameIds.cs`. Namespace: `EmeraldExpansion.Sdk`.

The running build's own names for its IDs, such as `SPECIES_PIKACHU` and `MAP_LITTLEROOT_TOWN`, and map identities.
Get them from [`ExpansionGame.Ids`](../ExpansionGame.md#expansiongameids). [Game data](https://github.com/WeAreAllYokoi/eesdk/wiki/Game-data) shows
them in use.

## `GameIds`

```csharp
public sealed class GameIds
```

The build's own names for its IDs, with the values its compiler gave them: `SPECIES_PIKACHU`, `MOVE_TACKLE`,
`FLAG_SYS_POKEDEX_GET`, `MAP_LITTLEROOT_TOWN` and so on. They're read from the running build's layout, so a mod never
compiles a number in. When a build renumbers something, the name still finds it.

**Warnings.** These are base-game names only. Content that mods add has no entry here, and its ID is known only once
the registry has composed it (see [`ExpansionGame.ContentId`](../ExpansionGame.Content.md#expansiongamecontentidstring-contentref)).

**Example:**

```csharp
int pikachu = game.Ids.Species["SPECIES_PIKACHU"];
MapId route = game.Ids.Maps["MAP_ROUTE101"];
string? name = game.Ids.Moves.NameOf(33);   // "MOVE_TACKLE" on a build where Tackle is 33
```

### `GameIds.Species`

```csharp
public IdTable Species { get; }
```

The `SPECIES_` enumerators of `enum Species`.

Read-only.

### `GameIds.Moves`

```csharp
public IdTable Moves { get; }
```

The `MOVE_` enumerators of `enum Move`.

Read-only.

### `GameIds.Items`

```csharp
public IdTable Items { get; }
```

The `ITEM_` enumerators of `enum Item`.

Read-only.

### `GameIds.Abilities`

```csharp
public IdTable Abilities { get; }
```

The `ABILITY_` enumerators of `enum Ability`.

Read-only.

### `GameIds.Types`

```csharp
public IdTable Types { get; }
```

The `TYPE_` enumerators of `enum Type`.

Read-only.

### `GameIds.Natures`

```csharp
public IdTable Natures { get; }
```

The `NATURE_` macros below `NUM_NATURES`.

Read-only.

### `GameIds.Trainers`

```csharp
public IdTable Trainers { get; }
```

The Hoenn `TRAINER_` macros of `constants/opponents.h`, below `TRAINERS_COUNT`.

Read-only.

### `GameIds.Flags`

```csharp
public IdTable Flags { get; }
```

Every `FLAG_` macro, including lower-case ones such as `FLAG_UNUSED_0x020`.

Read-only.

### `GameIds.Vars`

```csharp
public IdTable Vars { get; }
```

Every `VAR_` macro, including lower-case ones such as `VAR_UNUSED_0x404E`.

Read-only.

### `GameIds.MovementTypes`

```csharp
public IdTable MovementTypes { get; }
```

The `MOVEMENT_TYPE_` macros, for how an object event moves.

Read-only.

### `GameIds.MapTypes`

```csharp
public IdTable MapTypes { get; }
```

The `MAP_TYPE_` enumerators of `enum MapType`.

Read-only.

### `GameIds.ObjectEventIds`

```csharp
public IdTable ObjectEventIds { get; }
```

The `OBJ_EVENT_ID_` macros, such as `OBJ_EVENT_ID_PLAYER` and `OBJ_EVENT_ID_FOLLOWER`.

Read-only.

### `GameIds.Maps`

```csharp
public MapIdTable Maps { get; }
```

The `MAP_` names, as map identities.

Read-only.

### `GameIds.Tables`

```csharp
public IReadOnlyDictionary<string, IdTable> Tables { get; }
```

Every name table the layout has, by its layout name: `species`, `flags`, `maps` and so on, including any the
properties above don't cover. The `maps` table's values are `group << 8 | num`.

Read-only.

## `IdTable`

```csharp
public sealed class IdTable : IReadOnlyCollection<KeyValuePair<string, int>>
```

The names and values of one kind of ID, in the order the build's source defines them. Enumerating it gives every name
with its value. Several names can share a value (an alias such as `ITEM_BLACK_GLASSES` beside `ITEM_BLACKGLASSES`).

### `IdTable.Name`

```csharp
public string Name { get; }
```

The table's name in the layout, such as `species`.

Read-only.

### `IdTable.Count`

```csharp
public int Count { get; }
```

How many names the table has, aliases included.

Read-only.

### `IdTable[string]`

```csharp
public int this[string name] { get; }
```

The value of a name, such as `game.Ids.Species["SPECIES_PIKACHU"]`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name, exactly as the source spells it. |

Read-only.

**Warnings.** Throws `KeyNotFoundException` if the build has no such name.

### `IdTable.TryGetValue(string, int)`

```csharp
public bool TryGetValue(string name, out int value)
```

The value of a name, if the build has it.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name. |
| `value` | `int` | Its value, or 0 when there's none. |

**Returns:** `true` if the build has the name.

### `IdTable.Contains(string)`

```csharp
public bool Contains(string name)
```

Whether the build has a name.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name. |

**Returns:** `true` if it does.

### `IdTable.NameOf(int)`

```csharp
public string? NameOf(int value)
```

The name of a value. When several names share it, this is the first in source order; aliases come after it.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `int` | The value. |

**Returns:** the name, or `null` if no name has that value.

### `IdTable.NamesOf(int)`

```csharp
public IEnumerable<string> NamesOf(int value)
```

Every name with a value, aliases included.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `int` | The value. |

**Returns:** the names, in source order. It's empty if no name has the value.

### `IdTable.GetEnumerator()`

```csharp
public IEnumerator<KeyValuePair<string, int>> GetEnumerator()
```

Goes through every name and its value, in source order.

**Returns:** the enumerator.

## `MapId`

```csharp
public readonly record struct MapId
```

A map's identity: one 32-bit value, as the game's `MapId` holds it.

The build's own maps keep their source values, `MAP_GROUP(map) << 8 | MAP_NUM(map)`. Maps added at run time start at
[`FirstAdded`](#mapidfirstadded) and have no group or number. Printed with `ToString`, a base map is `map 0.9` (group
and number) and an added one `map 0x10000`.

### `MapId(uint)`

```csharp
public MapId(uint Value)
```

A map from its 32-bit value.

| Parameter | Type | Meaning |
|---|---|---|
| `Value` | `uint` | The value. |

### `MapId.Value`

```csharp
public uint Value { get; init; }
```

The map's 32-bit value.

Set when the object is created (`init`), read-only after that.

### `MapId.FirstAdded`

```csharp
public const uint FirstAdded = 65536
```

The first value of a map added at run time, `0x10000` (`FIRST_ADDED_MAP`).

Read-only.

### `MapId(int, int)`

```csharp
public MapId(int group, int num)
```

One of the build's own maps, by its group and its number in the group.

| Parameter | Type | Meaning |
|---|---|---|
| `group` | `int` | The map group, 0 to 255. |
| `num` | `int` | The map's number in the group, 0 to 255. |

**Warnings.** Throws `ArgumentOutOfRangeException` if either is outside 0 to 255.

### `MapId.IsAdded`

```csharp
public bool IsAdded { get; }
```

Whether this is a map added at run time, rather than one of the build's own.

Read-only.

### `MapId.Group`

```csharp
public int Group { get; }
```

The map group of one of the build's own maps, `MAP_GROUP(map)`.

Read-only.

**Warnings.** Throws `InvalidOperationException` for a map added at run time, which has no group.

### `MapId.Num`

```csharp
public int Num { get; }
```

The number in its group of one of the build's own maps, `MAP_NUM(map)`.

Read-only.

**Warnings.** Throws `InvalidOperationException` for a map added at run time, which has no number.

### `MapId.FromValue(int)`

```csharp
public static MapId FromValue(int value)
```

The map with a source value, as the `maps` name table holds it.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `int` | The value. |

**Returns:** the map.

### `MapId.implicit operator Gen3MapId(MapId)`

```csharp
public static implicit operator Gen3MapId(MapId map)
```

The same map as the Gen III field readers (`ADMG101.Gen3Field`) name it. The value doesn't change.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. |

**Returns:** the map as a `Gen3MapId`.

### `MapId.explicit operator MapId(Gen3MapId)`

```csharp
public static explicit operator MapId(Gen3MapId map)
```

A map the Gen III field readers report, as the SDK names it. The value doesn't change.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `Gen3MapId` | The map. |

**Returns:** the map as a `MapId`.

### `MapId.ToString()`

```csharp
public override string ToString()
```

The map in a readable form, for logs.

**Returns:** `map <group>.<num>` for one of the build's maps, or `map 0x<value>` for a map added at run time.

## `MapIdTable`

```csharp
public sealed class MapIdTable : IReadOnlyCollection<KeyValuePair<string, MapId>>
```

The build's `MAP_` names, with each map's identity. Enumerating it gives every name with its map.

### `MapIdTable.Count`

```csharp
public int Count { get; }
```

How many map names the build has.

Read-only.

### `MapIdTable[string]`

```csharp
public MapId this[string name] { get; }
```

A map by name, such as `game.Ids.Maps["MAP_ROUTE101"]`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The map's `MAP_` name. |

Read-only.

**Warnings.** Throws `KeyNotFoundException` if the build has no such map.

### `MapIdTable.TryGetValue(string, MapId)`

```csharp
public bool TryGetValue(string name, out MapId map)
```

A map by name, if the build has it.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The map's `MAP_` name. |
| `map` | `MapId` | The map, or the default `MapId` when there's none. |

**Returns:** `true` if the build has the map.

### `MapIdTable.NameOf(MapId)`

```csharp
public string? NameOf(MapId map)
```

The name of a map.

| Parameter | Type | Meaning |
|---|---|---|
| `map` | `MapId` | The map. |

**Returns:** its `MAP_` name, or `null` when no name has that value, as for a map added at run time.

### `MapIdTable.NameOf(int, int)`

```csharp
public string? NameOf(int group, int num)
```

The name of one of the build's maps, by group and number.

| Parameter | Type | Meaning |
|---|---|---|
| `group` | `int` | The map group, 0 to 255. |
| `num` | `int` | The map's number in the group, 0 to 255. |

**Returns:** its `MAP_` name, or `null` when no name has that group and number.

**Warnings.** Throws `ArgumentOutOfRangeException` if either is outside 0 to 255.

### `MapIdTable.GetEnumerator()`

```csharp
public IEnumerator<KeyValuePair<string, MapId>> GetEnumerator()
```

Goes through every map name and its map, in source order.

**Returns:** the enumerator.
