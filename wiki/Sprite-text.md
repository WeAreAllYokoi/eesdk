Some of the game's sprites carry text drawn into their tiles, such as a battler's level or a menu's label. A mod can
print text of its own into a sprite the game already shows, with the game's own sprite text printer, through
[`game.SpriteText`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpriteText.md#gamespritetext).

## Print into a sprite

From a hook on the game function that sets the sprite up, with the sprite's ID:

```csharp
bool Label(GuestContext ctx, uint spriteId) =>
    game.SpriteText.Print(ctx, spriteId, fontId: 1, "LV. 100", x: 2, y: 1);
```

[`Print`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpriteText.md#gamespritetextprintguestcontext-uint-uint-string-uint-uint) writes the text into
the sprite's tiles in the game's font and text encoding, with the same control codes as script messages. Text the game
can't show throws.

This is for text inside a sprite the game is already showing. It doesn't make a sprite. To put something new on the
screen, change the game's own graphics ([graphics](Graphics)), or draw it yourself from what the field shows
([presentation](Presentation)).

Put [`Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/SpriteText.md#gamespritetextrequirements) in your manifest's `requires`.
