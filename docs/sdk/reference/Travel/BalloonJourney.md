# BalloonJourney.cs

Source: `src/EmeraldExpansion.Sdk/Travel/BalloonJourney.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

Built-in hot air balloon journey and its mod-supplied art definition.

## `BalloonArt`

```csharp
public sealed record BalloonArt
```

Balloon art supplied by a mod for [`BalloonJourney`](#balloonjourney). The PNG is a horizontal strip of
[`FrameCount`](#balloonartframecount) 64x96 frames (width `FrameCount * 64`, height 96, at most 16 colours for 4bpp OAM
sprites); the balloon shows its first frame, standing still.

### `BalloonArt(ModKey, ModKey, int, int, ModKey?)`

```csharp
public BalloonArt(ModKey Frames, ModKey Front, int FrameCount = 1, int RiderOffsetX = 0, ModKey? CloudEdge = null)
```

| Parameter | Type | Meaning |
|---|---|---|
| `Frames` | `ModKey` | Mod resource key of the 64x96 horizontal strip PNG. |
| `Front` | `ModKey` | Mod resource key of a 64x96 PNG laid over the first frame: each pixel that isn't fully transparent marks the art pixel under it as drawn in front of the rider (the basket's front and rim). Only rows 64 to 95 can be marked. |
| `FrameCount` | `int` | Number of 64x96 frames in the horizontal strip (at least 1); only the first is shown. |
| `RiderOffsetX` | `int` | Pixels the rider sits right of the frame's centre column (negative: left), from -16 to 16, so the rider can be centred on a basket that isn't centred in the frame. |
| `CloudEdge` | `ModKey?` | Optional image resource key for `PictureCover.Edge`; defaults to [`DefaultCloudEdge`](#balloonartdefaultcloudedge). |

**Default:** `FrameCount = 1`, `RiderOffsetX = 0`, `CloudEdge = null`.

### `BalloonArt.FrameWidth`

```csharp
public const int FrameWidth = 64
```

Width of one balloon frame in pixels.

### `BalloonArt.FrameHeight`

```csharp
public const int FrameHeight = 96
```

Height of one balloon frame in pixels.

### `BalloonArt.MinRiderOffsetX`

```csharp
public const int MinRiderOffsetX = -16
```

Minimum valid [`RiderOffsetX`](#balloonartrideroffsetx).

### `BalloonArt.MaxRiderOffsetX`

```csharp
public const int MaxRiderOffsetX = 16
```

Maximum valid [`RiderOffsetX`](#balloonartrideroffsetx).

### `BalloonArt.DefaultCloudEdge`

```csharp
public static ModKey DefaultCloudEdge { get; }
```

The SDK's built-in 64x24 cloud-edge strip resource key (`emerald-expansion-sdk:travel/cloud-edge`).

Read-only.

### `BalloonArt.Frames`

```csharp
public ModKey Frames { get; init; }
```

Mod resource key of the 64x96 horizontal strip PNG.

Set when the object is created (`init`), read-only after that.

### `BalloonArt.Front`

```csharp
public ModKey Front { get; init; }
```

Mod resource key of a 64x96 PNG laid over the first frame: each pixel that isn't fully transparent marks the art pixel
under it as drawn in front of the rider (the basket's front and rim). Only rows 64 to 95 can be marked.

Set when the object is created (`init`), read-only after that.

### `BalloonArt.FrameCount`

```csharp
public int FrameCount { get; init; }
```

Number of 64x96 frames in the horizontal strip (at least 1); only the first is shown.

Set when the object is created (`init`), read-only after that.

**Default:** `1`.

### `BalloonArt.RiderOffsetX`

```csharp
public int RiderOffsetX { get; init; }
```

Pixels the rider sits right of the frame's centre column (negative: left), from -16 to 16, so the rider can be centred
on a basket that isn't centred in the frame.

Set when the object is created (`init`), read-only after that.

**Default:** `0`.

### `BalloonArt.CloudEdge`

```csharp
public ModKey? CloudEdge { get; init; }
```

Optional image resource key for `PictureCover.Edge`; defaults to [`DefaultCloudEdge`](#balloonartdefaultcloudedge).

Set when the object is created (`init`), read-only after that.

**Default:** `null`.

## `BalloonJourney`

```csharp
public sealed class BalloonJourney : ITravelJourney
```

Hot air balloon fast-travel journey: displays a parked balloon beside the Captain on their map, hops the player
into the basket (layered between the balloon interior and basket front for any character), lifts off while the camera
follows upward and zooms out to 75% behind a 4-sided cloud cover before fading to white, and plays the reverse descent
and hop-out on arrival. If no sprite slot, sprite tiles or palette slot is free, or the art can't be loaded (that is
logged once), the trip falls back to a plain white fade and warp. When the palette table is full on the overworld,
the game's own `LoadSpritePalette` first removes the oldest generated overworld encounter to free a slot.

### `BalloonJourney(BalloonArt, int, int)`

```csharp
public BalloonJourney(BalloonArt art, int basketOffsetTilesX = 2, int basketOffsetTilesY = 0)
```

Creates a balloon journey using one fixed [`BalloonArt`](#balloonart).

| Parameter | Type | Meaning |
|---|---|---|
| `art` | `BalloonArt` | The balloon art to use for parked display, take-off, and arrival. |
| `basketOffsetTilesX` | `int` | Horizontal tile offset from the Captain's tile to the balloon's resting tile. |
| `basketOffsetTilesY` | `int` | Vertical tile offset from the Captain's tile to the balloon's resting tile. |

**Default:** `basketOffsetTilesX = 2`, `basketOffsetTilesY = 0`.

**Warnings.**

- Throws `ArgumentNullException` if `art` is null.
- Throws `ArgumentException` if `art.Frames`, `art.Front` or `art.CloudEdge` is an empty `ModKey`.
- Throws `ArgumentOutOfRangeException` if `art.FrameCount` is less than 1 or `art.RiderOffsetX` is outside -16 to 16.

### `BalloonJourney(Func<BalloonArt>, int, int)`

```csharp
public BalloonJourney(Func<BalloonArt> pickArt, int basketOffsetTilesX = 2, int basketOffsetTilesY = 0)
```

Creates a balloon journey that calls `pickArt` for each balloon a Captain's map shows (for example, to pick a random
design or one from a server setting). The pick holds while the balloon is parked and through the trip, so the player
arrives in the balloon they boarded.

| Parameter | Type | Meaning |
|---|---|---|
| `pickArt` | `Func<BalloonArt>` | Selector returning a valid [`BalloonArt`](#balloonart). |
| `basketOffsetTilesX` | `int` | Horizontal tile offset from the Captain's tile to the balloon's resting tile. |
| `basketOffsetTilesY` | `int` | Vertical tile offset from the Captain's tile to the balloon's resting tile. |

**Default:** `basketOffsetTilesX = 2`, `basketOffsetTilesY = 0`.

**Warnings.** Throws `ArgumentNullException` if `pickArt` is null.

### `BalloonJourney.BasketOffsetTilesX`

```csharp
public int BasketOffsetTilesX { get; }
```

Horizontal tile offset from the Captain's tile to the balloon's resting tile.

Read-only.

### `BalloonJourney.BasketOffsetTilesY`

```csharp
public int BasketOffsetTilesY { get; }
```

Vertical tile offset from the Captain's tile to the balloon's resting tile.

Read-only.

### `BalloonJourney.OnMapReady(TravelJourneyContext)`

```csharp
public void OnMapReady(TravelJourneyContext context)
```

Spawns the parked balloon beside the Captain if not already present.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |

### `BalloonJourney.StepTakeOff(TravelJourneyContext, int)`

```csharp
public bool StepTakeOff(TravelJourneyContext context, int frame)
```

Advances the 60 fps take-off animation (walk, hop into basket, lift off, camera follow, cloud cover, zoom out to 75%,
fade to white).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |
| `frame` | `int` | Zero-based 60 fps frame counter since take-off began. |

**Returns:** `true` while take-off is still running; `false` at full white, ready to warp.

### `BalloonJourney.StepArrival(TravelJourneyContext, int)`

```csharp
public bool StepArrival(TravelJourneyContext context, int frame)
```

Advances the 60 fps arrival animation (fade in from white zoomed out, descend, zoom back, land, hop out facing the
adjacent Captain or south, restore camera and controls).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |
| `frame` | `int` | Zero-based 60 fps frame counter since arrival began. |

**Returns:** `true` while arrival is still running; `false` when complete.

### `BalloonJourney.Cleanup(TravelJourneyContext)`

```csharp
public void Cleanup(TravelJourneyContext context)
```

Restores the camera target and player priority, destroys the balloon sprites, frees their OBJ tiles and palette, and
clears the active `PictureEffect`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `TravelJourneyContext` | The current game-thread journey context. |
