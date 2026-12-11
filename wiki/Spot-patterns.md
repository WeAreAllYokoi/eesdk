Spinda's spots are different on every Spinda: the game draws them from its personality, so no two look alike. A mod can
give any species a pattern like that, or take Spinda's away, through
[`game.SpotPatterns`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpotPatterns.md#gamespotpatterns).

## Give a species spots

While your mod loads, describe the spots and register them for a species:

```csharp
uint zigzagoon = (uint)game.Ids.Species["SPECIES_ZIGZAGOON"];
var square = new SpotShape(32, 20, [.. Enumerable.Repeat(0xFFu, 8)]);
game.SpotPatterns.Register(zigzagoon, new SpotPattern(SpotScale.Eight, [square], -4, 0, 1, 2, 4));
```

A [`SpotPattern`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpotPatterns.md#spotpattern) is a list of spot [shapes](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpotPatterns.md#spotshape),
each at a place on the front picture, with their size, the frame offset for the second frame, the range of colours the
spots change, and how much they change them.

## How the game draws them

Each spot takes one byte of the Pokémon's personality, which moves it right and down from its place. Under each spot,
every pixel whose colour is in the pattern's range gets the pattern's adjustment added to its colour index, so the
spots take colours from the species' own palette. Pick a range and an adjustment whose colours exist in that palette.

The game draws the spots each time it shows the front picture, in battle, the summary, the Pokédex and storage alike,
but never on an egg. [`SpotPatterns`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpotPatterns.md#gamespotpatterns) has the exact rules, with Spinda's
own pattern as an example.

## Remove or check spots

[`Remove`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpotPatterns.md#gamespotpatternsremoveuint) takes a species' spots away, Spinda's included.
[`HasSpots`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpotPatterns.md#gamespotpatternshasspotsguestcontext-uint) says whether a species has a pattern
now. When more than one mod gives a species a pattern, the mod higher in the [load order](Load-order) wins.

Patterns last until the game is closed: a soft reset keeps them, because mods don't load again after a reset.
