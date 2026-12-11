# ITravelJourney.cs

Source: `src/EmeraldExpansion.Sdk/Travel/ITravelJourney.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

Animated departure and arrival journeys for [`TravelCaptain.Journey`](TravelCaptain.md#travelcaptainjourney) and
[`TravelDestination.Journey`](TravelDestination.md#traveldestinationjourney).

## `TravelJourneyContext`

```csharp
public sealed class TravelJourneyContext
```

Per-frame context passed to an [`ITravelJourney`](#itraveljourney) during parked map updates, take-off, arrival, and
cleanup. Valid only while the callback runs on the game thread.

### `TravelJourneyContext.Game`

```csharp
public ExpansionGame Game { get; }
```

The attached game instance for the mod that owns this Captain.

Read-only.

### `TravelJourneyContext.Guest`

```csharp
public GuestContext Guest { get; }
```

The current game-thread guest context for calling game functions and reading or writing memory.

Read-only.

### `TravelJourneyContext.Captain`

```csharp
public TravelCaptain Captain { get; }
```

The Captain whose trip or parked prop is running. See [`TravelCaptain`](TravelCaptain.md#travelcaptain).

Read-only.

### `TravelJourneyContext.Destination`

```csharp
public TravelDestination? Destination { get; }
```

The chosen destination during take-off and arrival, or `null` during parked map updates. See
[`TravelDestination`](TravelDestination.md#traveldestination).

Read-only.

### `TravelJourneyContext.AdjacentCaptainSpot`

```csharp
public TravelSpot? AdjacentCaptainSpot { get; }
```

During arrival, the tile of a registered fast-travel Captain standing directly adjacent to
[`TravelDestination.LandsAt`](TravelDestination.md#traveldestinationlandsat), or `null` when none stands next to it.

Read-only.

### `TravelJourneyContext.State`

```csharp
public object? State { get; set; }
```

This journey's own scratch state for the current game instance: each journey object has its own slot, kept until
the game resets.

### `TravelJourneyContext.SetPictureEffect(PictureEffect)`

```csharp
public void SetPictureEffect(PictureEffect effect)
```

Sets the active `PictureEffect` for this player's game. One picture effect is shown at a time.

| Parameter | Type | Meaning |
|---|---|---|
| `effect` | `PictureEffect` | The zoom, cover and fade effect to display for the current game instance. |

### `TravelJourneyContext.ClearPictureEffect()`

```csharp
public void ClearPictureEffect()
```

Clears the active `PictureEffect` for this player's game back to `PictureEffect.None`.

## `ITravelJourney`

```csharp
public interface ITravelJourney
```

Visual journey played on departure and arrival for a [`TravelCaptain`](TravelCaptain.md#travelcaptain) or
[`TravelDestination`](TravelDestination.md#traveldestination), replacing the default plain warp. All methods run
synchronously on the game thread with no blocking waits.

### `ITravelJourney.OnMapReady(TravelJourneyContext)`

```csharp
void OnMapReady(TravelJourneyContext context)
```

Optional prop and idle update while the player is on the Captain's map (for example, spawning a parked hot air
balloon). Called on overworld frames while the player is on the Captain's map. The default implementation does
nothing.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |

### `ITravelJourney.StepTakeOff(TravelJourneyContext, int)`

```csharp
bool StepTakeOff(TravelJourneyContext context, int frame)
```

Advances the take-off animation by one game frame (60 fps). Return `true` to keep advancing on the next frame, or
`false` once finished (typically at full white fade, ready to warp).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |
| `frame` | `int` | Zero-based 60 fps frame counter since take-off began. |

**Returns:** `true` to continue take-off; `false` when ready to warp.

### `ITravelJourney.StepArrival(TravelJourneyContext, int)`

```csharp
bool StepArrival(TravelJourneyContext context, int frame)
```

Advances the arrival animation by one game frame (60 fps) on the destination map. Return `true` to keep advancing on the
next frame, or `false` once finished and field controls can unlock.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |
| `frame` | `int` | Zero-based 60 fps frame counter since arrival began. |

**Returns:** `true` to continue arrival; `false` when complete.

### `ITravelJourney.Cleanup(TravelJourneyContext)`

```csharp
void Cleanup(TravelJourneyContext context)
```

Cleans up any sprites, palettes, camera overrides, or `PictureEffect` owned by this journey. Called when the player
leaves the Captain's map, and before another journey takes off from it. A journey cleans up after its own arrival in
[`StepArrival`](#itraveljourneysteparrivaltraveljourneycontext-int); a reset clears the game's sprites by itself.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |
