# TravelCaptain.cs

Source: `src/EmeraldExpansion.Sdk/Travel/TravelCaptain.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

Captain definitions, map coordinates and facing directions for
[`FastTravel.AddCaptain`](FastTravel.md#fasttraveladdcaptaintravelcaptain).

## `TravelCaptain`

```csharp
public sealed record TravelCaptain
```

A fast-travel Captain NPC: where they stand, how they look, the ticket and dialogue they use, and the 1 to 8
destinations their menu offers.

### `TravelCaptain.Name`

```csharp
public required string Name { get; init; }
```

The Captain's name, unique in your mod, using only lowercase ASCII letters, digits and hyphens (`[a-z0-9-]`).

Set when the object is created (`init`), read-only after that. Required.

### `TravelCaptain.Spot`

```csharp
public required TravelSpot Spot { get; init; }
```

Where the Captain NPC stands. See [`TravelSpot`](#travelspot).

Set when the object is created (`init`), read-only after that. Required.

### `TravelCaptain.Facing`

```csharp
public TravelFacing Facing { get; init; }
```

Which way the Captain faces before being spoken to. See [`TravelFacing`](#travelfacing).

Set when the object is created (`init`), read-only after that.

**Default:** `TravelFacing.Down`.

### `TravelCaptain.Graphics`

```csharp
public ContentRef Graphics { get; init; }
```

The Captain's object-event graphics: a base `OBJ_EVENT_GFX_` name or graphics a mod added.

Set when the object is created (`init`), read-only after that.

**Default:** `ContentRef.Base("OBJ_EVENT_GFX_CAPTAIN")`.

### `TravelCaptain.LocalId`

```csharp
public int LocalId { get; init; }
```

The Captain's local ID on [`Spot`](#travelcaptainspot)'s map (1 to 239, excluding 127 / `LOCALID_CAMERA`), or 0 to let
the SDK pick an ID from 220 down that none of this mod's other Captains on that map uses.

Set when the object is created (`init`), read-only after that.

**Default:** `0`.

### `TravelCaptain.Price`

```csharp
public uint Price { get; init; }
```

How much a ticket costs, or 0 for free travel that needs no ticket.

Set when the object is created (`init`), read-only after that.

**Default:** `0`.

### `TravelCaptain.Ticket`

```csharp
public ContentRef? Ticket { get; init; }
```

The ticket item required and sold when [`Price`](#travelcaptainprice) is above 0; ignored when `Price` is 0.

Set when the object is created (`init`), read-only after that.

**Default:** `null`.

### `TravelCaptain.Lines`

```csharp
public TravelLines Lines { get; init; }
```

What the Captain says at each step. See [`TravelLines`](TravelLines.md#travellines).

Set when the object is created (`init`), read-only after that.

**Default:** [`TravelLines.Default`](TravelLines.md#travellinesdefault).

### `TravelCaptain.Destinations`

```csharp
public required IReadOnlyList<TravelDestination> Destinations { get; init; }
```

The destinations this Captain offers (1 to 8). See [`TravelDestination`](TravelDestination.md#traveldestination).

Set when the object is created (`init`), read-only after that. Required.

### `TravelCaptain.Journey`

```csharp
public ITravelJourney? Journey { get; init; }
```

Animated journey replacing the plain warp, or `null` for a plain warp. See
[`ITravelJourney`](ITravelJourney.md#itraveljourney) and [`BalloonJourney`](BalloonJourney.md#balloonjourney).

Set when the object is created (`init`), read-only after that.

**Default:** `null`.

## `TravelFacing`

```csharp
public enum TravelFacing
```

Which way a fast-travel Captain faces before the player talks to them.

| Value | Number | Meaning |
|---|---|---|
| `Down` | 0 | Facing south (`MOVEMENT_TYPE_FACE_DOWN`). |
| `Up` | 1 | Facing north (`MOVEMENT_TYPE_FACE_UP`). |
| `Left` | 2 | Facing west (`MOVEMENT_TYPE_FACE_LEFT`). |
| `Right` | 3 | Facing east (`MOVEMENT_TYPE_FACE_RIGHT`). |

## `TravelSpot`

```csharp
public readonly record struct TravelSpot
```

A tile on a map where a fast-travel Captain stands or where the player lands after a trip.

### `TravelSpot(ContentRef, int, int)`

```csharp
public TravelSpot(ContentRef Map, int X, int Y)
```

| Parameter | Type | Meaning |
|---|---|---|
| `Map` | `ContentRef` | The map: a base map (`MAP_`) or one a mod added (`mod-id:name`). |
| `X` | `int` | The x coordinate on `Map`. |
| `Y` | `int` | The y coordinate on `Map`. |

### `TravelSpot.Map`

```csharp
public ContentRef Map { get; init; }
```

The map: a base map (`MAP_`) or one a mod added (`mod-id:name`).

Set when the object is created (`init`), read-only after that.

### `TravelSpot.X`

```csharp
public int X { get; init; }
```

The x coordinate on [`Map`](#travelspotmap).

Set when the object is created (`init`), read-only after that.

### `TravelSpot.Y`

```csharp
public int Y { get; init; }
```

The y coordinate on [`Map`](#travelspotmap).

Set when the object is created (`init`), read-only after that.
