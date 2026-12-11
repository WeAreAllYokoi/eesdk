# TravelDestination.cs

Source: `src/EmeraldExpansion.Sdk/Travel/TravelDestination.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

One destination in a [`TravelCaptain`](TravelCaptain.md#travelcaptain)'s menu.

## `TravelDestination`

```csharp
public sealed record TravelDestination
```

One destination offered by a [`TravelCaptain`](TravelCaptain.md#travelcaptain): its menu label, where the player lands,
and the gate that decides when it is open.

### `TravelDestination.Name`

```csharp
public required string Name { get; init; }
```

The destination's name, unique within its Captain, using only lowercase ASCII letters, digits and hyphens (`[a-z0-9-]`).

Set when the object is created (`init`), read-only after that. Required.

### `TravelDestination.MenuName`

```csharp
public required string MenuName { get; init; }
```

The label shown in the Captain's destination menu, at most 16 characters.

Set when the object is created (`init`), read-only after that. Required.

### `TravelDestination.LandsAt`

```csharp
public required TravelSpot LandsAt { get; init; }
```

Where the player stands after the trip. See [`TravelSpot`](TravelCaptain.md#travelspot).

Set when the object is created (`init`), read-only after that. Required.

### `TravelDestination.Opens`

```csharp
public TravelGate Opens { get; init; }
```

When this destination is open to the player. See [`TravelGate`](TravelGate.md#travelgate).

Set when the object is created (`init`), read-only after that.

**Default:** [`TravelGate.Champion`](TravelGate.md#travelgatechampion).

### `TravelDestination.Journey`

```csharp
public ITravelJourney? Journey { get; init; }
```

Optional journey override for this destination; defaults to the Captain's
[`TravelCaptain.Journey`](TravelCaptain.md#travelcaptainjourney). See [`ITravelJourney`](ITravelJourney.md#itraveljourney).

Set when the object is created (`init`), read-only after that.

**Default:** `null`.

### `TravelDestination.Server`

```csharp
public string? Server { get; init; }
```

The id of the cluster's game server the player travels to, or `null` to stay on this server. On a game server the trip
saves, hands the character over through the server's travel service, and the destination plays the arrival; when the
server refuses, the Captain says [`TravelLines.Unavailable`](TravelLines.md#travellinesunavailable) and gives the ticket
back. In single player the trip is a warp, since the game has every map. On a game server whose cluster has no such
server, the server refuses the trip and the Captain says Unavailable.

The save carries the landing spot as the game's continue warp, which the cluster reads to send the player to the server
hosting that map. While the trip waits for its save and the server's answer, the picture stays white and the
player's field input does nothing.

Set when the object is created (`init`), read-only after that.

**Default:** `null`.
