# SpotPatterns.cs

Source: `src/EmeraldExpansion.Sdk/SpotPatterns.cs`. Namespace: `EmeraldExpansion.Sdk`.

Spot patterns that depend on a Pokémon's personality, like Spinda's, for any species. Get them from
[`ExpansionGame.SpotPatterns`](#expansiongamespotpatterns).

### `ExpansionGame.SpotPatterns`

```csharp
public GameSpotPatterns SpotPatterns { get; }
```

Spot patterns. See [`GameSpotPatterns`](#gamespotpatterns).

Read-only.

**Warnings.** Getting it checks [`GameSpotPatterns.Requirements`](#gamespotpatternsrequirements), until a check
passes, and throws `InvalidOperationException` naming whatever the build lacks.

## `GameSpotPatterns`

```csharp
public sealed class GameSpotPatterns
```

Spot patterns for mods. Give any species its own pattern, or none: Spinda, another species, a form or an added
species. The game draws a species' spots on both frames of its front pic each time it unpacks one, for battle, the
summary, the Pokédex and storage alike, but never on an egg.

How the game draws a pattern:

1. Each spot takes one byte of the personality: the first spot the highest byte, the second the next, and so on.
2. The byte's low four bits move the spot right and its high four bits move it down, by half the
   [scale](#spotscale) for each step: 0 to 7.5 pixels at 8-pixel spots, 0 to 15 at 16 and 0 to 30 at 32.
3. Each pixel the spot's shape covers, on the pic, whose palette index is from [`FirstColor`](#spotpatternfirstcolor)
   to [`LastColor`](#spotpatternlastcolor), gets [`ColorAdjust`](#spotpatterncoloradjust) added to its index. Pixels
   off the pic are skipped.
4. The second frame gets the same spots, moved by the frame offsets.

The colours come from the species' palette, so pick indices whose adjusted colours exist in it. Spinda's pattern is four
16-pixel spots, colours 1 to 3, adjusted by 4, with the second frame 4 pixels to the left.

Patterns are kept by species number, and the game asks for them on the game thread. When more than one mod gives a
species a pattern, the mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins.

A pattern is placed in native memory the first time the game draws its species, and it stays there until the game is
closed. A soft reset keeps every pattern, because mods don't load again after a reset.

**Example:**

```csharp
// While the mod loads: one 8-pixel square spot on Zigzagoon, on colours 1 to 2
uint zigzagoon = (uint)game.Ids.Species["SPECIES_ZIGZAGOON"];
var square = new SpotShape(32, 20, [.. Enumerable.Repeat(0xFFu, 8)]);
game.SpotPatterns.Register(zigzagoon, new SpotPattern(SpotScale.Eight, [square], -4, 0, 1, 2, 4));
```

### `GameSpotPatterns.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What spot patterns need from the build: `ADMG_GetSpeciesSpots` and `ShouldDrawSpotsOnSpecies`; the fields of
`MonSpotTemplate` and `MonSpot`; and the constants `SCALE_1`, `SCALE_2` and `SCALE_4`. They're checked when you get
[`ExpansionGame.SpotPatterns`](#expansiongamespotpatterns).

Read-only.

### `GameSpotPatterns.Register(uint, SpotPattern)`

```csharp
public void Register(uint species, SpotPattern pattern)
```

Gives a species a spot pattern. Register it while your mod loads. The pattern is copied, and placed in memory the first
time the game asks for it.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `uint` | The species. |
| `pattern` | `SpotPattern` | The pattern. See [`SpotPattern`](#spotpattern). |

**Warnings.**

- Throws `ArgumentNullException` if `pattern`, its spots, a spot or a spot's rows is null.
- Throws `ArgumentOutOfRangeException` for a scale that isn't a `SpotScale` value, or for colours outside the rules
  in [`SpotPattern`](#spotpattern).
- Throws `ArgumentException` for fewer than 1 or more than 4 spots, a spot with the wrong number of rows, or a row
  wider than the scale.
- Throws `InvalidOperationException` once mods have finished loading.

### `GameSpotPatterns.Remove(uint)`

```csharp
public void Remove(uint species)
```

Gives a species no spots, such as Spinda without its spots. It competes with other mods' patterns as a pattern does.

| Parameter | Type | Meaning |
|---|---|---|
| `species` | `uint` | The species. |

**Warnings.** Throws `InvalidOperationException` once mods have finished loading.

### `GameSpotPatterns.HasSpots(GuestContext, uint)`

```csharp
public bool HasSpots(GuestContext context, uint species)
```

Whether the game draws spots on a species now, with every mod's patterns.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species. |

**Returns:** `true` if it has a pattern the game accepts.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread
or with a context that isn't the current one.

## `SpotPattern`

```csharp
public sealed record SpotPattern
```

A spot pattern, the build's `struct MonSpotTemplate`. [`GameSpotPatterns`](#gamespotpatterns) says how the game draws
it.

### `SpotPattern(SpotScale, IReadOnlyList<SpotShape>, sbyte, sbyte, byte, byte, byte)`

```csharp
public SpotPattern(SpotScale Scale, IReadOnlyList<SpotShape> Spots, sbyte Frame2OffsetX, sbyte Frame2OffsetY, byte FirstColor, byte LastColor, byte ColorAdjust)
```

Describes a pattern.

| Parameter | Type | Meaning |
|---|---|---|
| `Scale` | `SpotScale` | Every spot's size. |
| `Spots` | `IReadOnlyList<SpotShape>` | The spots, 1 to 4. |
| `Frame2OffsetX` | `sbyte` | How far right the spots move on the second frame. |
| `Frame2OffsetY` | `sbyte` | How far down they move on the second frame. |
| `FirstColor` | `byte` | The lowest palette index a spot changes. |
| `LastColor` | `byte` | The highest. |
| `ColorAdjust` | `byte` | What's added to the index. |

### `SpotPattern.Scale`

```csharp
public SpotScale Scale { get; init; }
```

Every spot's size. See [`SpotScale`](#spotscale).

Set when the object is created (`init`), read-only after that.

### `SpotPattern.Spots`

```csharp
public IReadOnlyList<SpotShape> Spots { get; init; }
```

The spots, 1 to 4, each moved by its own personality byte. See [`SpotShape`](#spotshape).

Set when the object is created (`init`), read-only after that.

### `SpotPattern.Frame2OffsetX`

```csharp
public sbyte Frame2OffsetX { get; init; }
```

How many pixels right the spots move on the second frame; negative moves them left.

Set when the object is created (`init`), read-only after that.

### `SpotPattern.Frame2OffsetY`

```csharp
public sbyte Frame2OffsetY { get; init; }
```

How many pixels down the spots move on the second frame; negative moves them up.

Set when the object is created (`init`), read-only after that.

### `SpotPattern.FirstColor`

```csharp
public byte FirstColor { get; init; }
```

The lowest palette index a spot changes, 0 to 15, and no more than [`LastColor`](#spotpatternlastcolor).

Set when the object is created (`init`), read-only after that.

### `SpotPattern.LastColor`

```csharp
public byte LastColor { get; init; }
```

The highest palette index a spot changes, up to 15.

Set when the object is created (`init`), read-only after that.

### `SpotPattern.ColorAdjust`

```csharp
public byte ColorAdjust { get; init; }
```

What's added to a changed pixel's palette index. `LastColor + ColorAdjust` must be 15 or less.

Set when the object is created (`init`), read-only after that.

## `SpotScale`

```csharp
public enum SpotScale
```

A spot's square size, the build's `enum SpotScale`.

| Value | Number | Meaning |
|---|---|---|
| `Eight` | 1 | 8-pixel spots (`SCALE_1`). |
| `Sixteen` | 2 | 16-pixel spots (`SCALE_2`), the size of Spinda's. |
| `ThirtyTwo` | 4 | 32-pixel spots (`SCALE_4`). |

## `SpotShape`

```csharp
public sealed record SpotShape
```

One spot, the build's `struct MonSpot`: where it is and its shape.

### `SpotShape(byte, byte, IReadOnlyList<uint>)`

```csharp
public SpotShape(byte X, byte Y, IReadOnlyList<uint> Rows)
```

Describes a spot.

| Parameter | Type | Meaning |
|---|---|---|
| `X` | `byte` | Its centre across. |
| `Y` | `byte` | Its centre down. |
| `Rows` | `IReadOnlyList<uint>` | Its shape. |

### `SpotShape.X`

```csharp
public byte X { get; init; }
```

The spot's centre, in pixels from the 64×64 front pic's left edge, before the personality moves it.

Set when the object is created (`init`), read-only after that.

### `SpotShape.Y`

```csharp
public byte Y { get; init; }
```

The spot's centre, in pixels from the front pic's top edge, before the personality moves it.

Set when the object is created (`init`), read-only after that.

### `SpotShape.Rows`

```csharp
public IReadOnlyList<uint> Rows { get; init; }
```

The spot's shape, one row per line of pixels from the top: 8, 16 or 32 rows, as the scale says. In each row, bit `j` is
pixel column `j` from the left, and a set bit is part of the spot. This is how gbagfx's `-plain` 1bpp packing reads.

Set when the object is created (`init`), read-only after that.
