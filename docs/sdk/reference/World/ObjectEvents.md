# ObjectEvents.cs

Source: `src/EmeraldExpansion.Sdk/World/ObjectEvents.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

The game's object events: the player, the people and things on the loaded maps, and followers, read where the game
keeps them. Get the table from [`ExpansionGame.ObjectEvents`](../ExpansionGame.World.md#expansiongameobjectevents).

## `ObjectEvent`

```csharp
public readonly struct ObjectEvent : IEquatable<ObjectEvent>
```

One slot of `gObjectEvents`, a `struct ObjectEvent`, read in place. Every property reads the game when you get it, so
an `ObjectEvent` you keep shows whatever the slot holds later, which may be a different object or none.

Get one from [`ObjectEventTable`](#objecteventtable). The members that mods use most are properties here;
[`View`](#objecteventview) has every member of the C struct. A `default` `ObjectEvent` has no game behind it, so don't
use one.

The SDK only reads object events. To change one, call the game's own functions, with `Functions.Call` from a hook or
field boundary work.

### `ObjectEvent.Slot`

```csharp
public int Slot { get; }
```

Its slot in `gObjectEvents`. That's the object event ID the game's functions take.

Read-only.

### `ObjectEvent.Address`

```csharp
public uint Address { get; }
```

Where the slot is.

Read-only.

### `ObjectEvent.View`

```csharp
public ObjectEventView View { get; }
```

Every member of `struct ObjectEvent`, read from the game when you get each one.

Read-only.

### `ObjectEvent.IsActive`

```csharp
public bool IsActive { get; }
```

Whether the slot holds an object (`active`). When an object is removed, its slot stays in the table, inactive, with
whatever it last held.

Read-only.

### `ObjectEvent.LocalId`

```csharp
public int LocalId { get; }
```

Its local ID: its number in its map's events, or an ID the game reserves. The reserved ones include
`LOCALID_CAMERA` (127), the Berry Blender players (236 to 240), and the IDs from `OBJ_EVENT_ID_DYNAMIC_BASE` (0xF0) up,
such as `OBJ_EVENT_ID_PLAYER` or `OBJ_EVENT_ID_FOLLOWER`.

Read-only.

### `ObjectEvent.Map`

```csharp
public MapId Map { get; }
```

The map whose events the object belongs to. That isn't always the map the player is on: after the player crosses a
connection, the objects of the map they left stay loaded until they're out of view.

Read-only.

### `ObjectEvent.GraphicsId`

```csharp
public int GraphicsId { get; }
```

What it looks like: an `OBJ_EVENT_GFX_` value, or for a Pokémon, its species with the `OBJ_EVENT_MON` bits for shiny
and female.

Read-only.

### `ObjectEvent.MovementType`

```csharp
public int MovementType { get; }
```

How it moves, a `MOVEMENT_TYPE_` value. [`GameIds.MovementTypes`](../Ids/GameIds.md#gameidsmovementtypes) has the
names.

Read-only.

### `ObjectEvent.X`

```csharp
public int X { get; }
```

The x coordinate it stands on, as the game stores it: map coordinates plus `MAP_OFFSET`. [`MapX`](#objecteventmapx)
is the map coordinate.

Read-only.

### `ObjectEvent.Y`

```csharp
public int Y { get; }
```

The y coordinate it stands on, as the game stores it: map coordinates plus `MAP_OFFSET`. [`MapY`](#objecteventmapy)
is the map coordinate.

Read-only.

### `ObjectEvent.MapX`

```csharp
public int MapX { get; }
```

The x coordinate on the map, without `MAP_OFFSET`: the one [`PlayerLocation.X`](Location.md#playerlocationx) and
scripts use.

Read-only.

### `ObjectEvent.MapY`

```csharp
public int MapY { get; }
```

The y coordinate on the map, without `MAP_OFFSET`: the one [`PlayerLocation.Y`](Location.md#playerlocationy) and
scripts use.

Read-only.

### `ObjectEvent.Elevation`

```csharp
public int Elevation { get; }
```

The elevation it stands at (`currentElevation`), 0 to 15.

Read-only.

### `ObjectEvent.FacingDirection`

```csharp
public int FacingDirection { get; }
```

The direction it faces, a `DIR_` value.

Read-only.

### `ObjectEvent.IsInvisible`

```csharp
public bool IsInvisible { get; }
```

Whether it's hidden from view (`invisible`). A hidden object is still active.

Read-only.

### `ObjectEvent.IsPlayer`

```csharp
public bool IsPlayer { get; }
```

Whether it's the player's object (`isPlayer`).

Read-only.

### `ObjectEvent.IsFrozen`

```csharp
public bool IsFrozen { get; }
```

Whether the game has frozen it (`frozen`), as `FreezeObjectEvent` does.

Read-only.

### `ObjectEvent.SpriteId`

```csharp
public int SpriteId { get; }
```

Its sprite: an index into `gSprites`.

Read-only.

### `ObjectEvent.operator ==(ObjectEvent, ObjectEvent)`

```csharp
public static bool operator ==(ObjectEvent left, ObjectEvent right)
```

Whether both are the same slot.

| Parameter | Type | Meaning |
|---|---|---|
| `left` | `ObjectEvent` | One slot. |
| `right` | `ObjectEvent` | The other. |

**Returns:** `true` if they're at the same address. What the slots hold isn't compared.

### `ObjectEvent.operator !=(ObjectEvent, ObjectEvent)`

```csharp
public static bool operator !=(ObjectEvent left, ObjectEvent right)
```

Whether they're different slots.

| Parameter | Type | Meaning |
|---|---|---|
| `left` | `ObjectEvent` | One slot. |
| `right` | `ObjectEvent` | The other. |

**Returns:** `true` if they're at different addresses.

### `ObjectEvent.Equals(ObjectEvent)`

```csharp
public bool Equals(ObjectEvent other)
```

Whether both are the same slot.

| Parameter | Type | Meaning |
|---|---|---|
| `other` | `ObjectEvent` | The other slot. |

**Returns:** `true` if they're at the same address.

### `ObjectEvent.Equals(object?)`

```csharp
public override bool Equals(object? obj)
```

Whether `obj` is an `ObjectEvent` for the same slot.

| Parameter | Type | Meaning |
|---|---|---|
| `obj` | `object?` | The object to compare. |

**Returns:** `true` if it's an `ObjectEvent` at the same address.

### `ObjectEvent.GetHashCode()`

```csharp
public override int GetHashCode()
```

A hash of the slot's address.

**Returns:** the address, as an `int`.

### `ObjectEvent.ToString()`

```csharp
public override string ToString()
```

The object, for logs.

**Returns:** `object event <slot>: local id <id>, graphics 0x<id> at (<x>, <y>)`, with map coordinates, or
`object event <slot>: inactive`.

## `ObjectEventTable`

```csharp
public sealed class ObjectEventTable : IReadOnlyList<ObjectEvent>
```

The game's object events, `gObjectEvents`, by slot: the player, the people and things on the loaded maps, followers
and the like. Every slot is listed, active or not; [`Active`](#objecteventtableactive) skips the empty ones. The
objects read the game when you read them.

**Warnings.** Getting [`ExpansionGame.ObjectEvents`](../ExpansionGame.World.md#expansiongameobjectevents) throws
`InvalidDataException` if the build's layout doesn't describe `gObjectEvents` as a one-dimensional table.

**Example:**

```csharp
if (game.ObjectEvents.PlayerObject is { } player)
    mod.Log.Info($"The player stands at ({player.MapX}, {player.MapY}), elevation {player.Elevation}.");
```

### `ObjectEventTable.Address`

```csharp
public uint Address { get; }
```

Where `gObjectEvents` is. It doesn't move.

Read-only.

### `ObjectEventTable.Count`

```csharp
public int Count { get; }
```

How many slots the table has (`OBJECT_EVENTS_COUNT`).

Read-only.

### `ObjectEventTable[int]`

```csharp
public ObjectEvent this[int slot] { get; }
```

The object event in a slot, active or not.

| Parameter | Type | Meaning |
|---|---|---|
| `slot` | `int` | The slot, 0 to `Count` − 1. |

Read-only.

**Warnings.** Throws `ArgumentOutOfRangeException` for a slot the table doesn't have.

### `ObjectEventTable.Active`

```csharp
public IEnumerable<ObjectEvent> Active { get; }
```

The slots that hold an object, in slot order. Each is checked as you enumerate it.

Read-only.

### `ObjectEventTable.PlayerAvatar`

```csharp
public PlayerAvatarView PlayerAvatar { get; }
```

`gPlayerAvatar`, the player's avatar state. Its `ObjectEventId` is the slot of the player's object.

Read-only.

### `ObjectEventTable.PlayerObject`

```csharp
public ObjectEvent? PlayerObject { get; }
```

The player's object: the slot `gPlayerAvatar.objectEventId` names. It's `null` when that names no slot, or the slot
isn't active, as before the overworld has set the player up.

Read-only.

### `ObjectEventTable.Follower`

```csharp
public ObjectEvent? Follower { get; }
```

The following Pokémon: the first active object whose local ID is `OBJ_EVENT_ID_FOLLOWER`, or `null`. Following
Pokémon are off in build 46 (`OW_FOLLOWERS_ENABLED` defaults to `FALSE`) unless a mod turns them on with
[`GamePokemonFollowers.Enable`](Followers.md#gamepokemonfollowersenable), or spawns one of its own.

Read-only.

### `ObjectEventTable.FindByLocalId(int)`

```csharp
public ObjectEvent? FindByLocalId(int localId)
```

The first active object with a local ID, on any map, in slot order, as the game's `GetObjectEventIdByLocalId` finds
it. The game looks up the IDs from `OBJ_EVENT_ID_DYNAMIC_BASE` (0xF0) up this way, such as the player's and the
followers'.

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The local ID. |

**Returns:** the object, or `null` if no active object has that ID.

### `ObjectEventTable.FindByLocalId(int, MapId)`

```csharp
public ObjectEvent? FindByLocalId(int localId, MapId map)
```

The first active object with a local ID from one map's events. The game looks up a map's own objects this way, the
IDs below `OBJ_EVENT_ID_DYNAMIC_BASE`.

For IDs from `OBJ_EVENT_ID_DYNAMIC_BASE` up, the game's `GetObjectEventIdByLocalIdAndMap` ignores the map. This
overload always matches the map, so use [`FindByLocalId(int)`](#objecteventtablefindbylocalidint) for those IDs.

| Parameter | Type | Meaning |
|---|---|---|
| `localId` | `int` | The local ID. |
| `map` | `MapId` | The map whose events the object belongs to. |

**Returns:** the object, or `null` if no active object from that map has that ID.

### `ObjectEventTable.GetEnumerator()`

```csharp
public IEnumerator<ObjectEvent> GetEnumerator()
```

Goes through every slot, active or not, in slot order.

**Returns:** the enumerator.
