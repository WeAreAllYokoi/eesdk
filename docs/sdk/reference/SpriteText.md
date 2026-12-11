# SpriteText.cs

Source: `src/EmeraldExpansion.Sdk/SpriteText.cs`. Namespace: `EmeraldExpansion.Sdk`.

Text printed into a game sprite's tiles by the game's own sprite text printer. Get it from
[`ExpansionGame.SpriteText`](#expansiongamespritetext).

### `ExpansionGame.SpriteText`

```csharp
public GameSpriteText SpriteText { get; }
```

Text printed into game sprites. See [`GameSpriteText`](#gamespritetext).

Read-only.

**Warnings.** Getting it checks [`GameSpriteText.Requirements`](#gamespritetextrequirements), until a check passes,
and throws `InvalidOperationException` naming whatever the build lacks.

## `GameSpriteText`

```csharp
public sealed class GameSpriteText
```

Text printed into game sprites with `AddSpriteTextPrinterParameterized`, the routine the game's battle and menu sprites
print with. The text is written in the game's text encoding, with the same control codes as script messages. See
[`ScriptEncoding.EncodeText`](Scripts/ScriptEncoding.md#scriptencodingencodetextstring).

It's for text inside a sprite the game already shows. New text on screen that isn't part of a game sprite belongs in a
host UI layer instead.

**Example:**

```csharp
// Called from a hook, with a sprite the game has made and shows
bool Label(GuestContext ctx, uint spriteId) =>
    game.SpriteText.Print(ctx, spriteId, fontId: 1, "LV. 100", x: 2, y: 1);
```

### `GameSpriteText.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What sprite text needs from the build: `AddSpriteTextPrinterParameterized`. It's checked when you get
[`ExpansionGame.SpriteText`](#expansiongamespritetext).

Read-only.

### `GameSpriteText.Print(GuestContext, uint, uint, string, uint, uint)`

```csharp
public bool Print(GuestContext context, uint spriteId, uint fontId, string text, uint x = 0, uint y = 0)
```

Prints text into a sprite's tiles, in video memory, with a font's own colours and spacing. It prints at once: the
printer finishes before it returns, so the text needs nothing kept after the call.

The printer writes into the tiles the sprite uses now. Text that runs past the sprite's right edge is cut off; past its
bottom edge, it goes on in the sprite the game linked below it, as its own multi-sprite text does. Anything that
reloads the sprite's tiles removes the text.

Placeholders such as `{PLAYER}` print nothing here, because this printer skips them. Very long text stops after 1,024
of the printer's steps.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `spriteId` | `uint` | The sprite, 0 to 255. |
| `fontId` | `uint` | The font, as the build numbers them: 0 is `FONT_SMALL`, 1 `FONT_NORMAL`, up to 13, `FONT_SHORT_NARROWER`. |
| `text` | `string` | The text. |
| `x` | `uint` | Where it starts, in pixels from the sprite's left edge, 0 to 255. |
| `y` | `uint` | Where it starts, in pixels from the sprite's top edge, 0 to 255. |

**Returns:** what the game's printer returns: `true` once it has printed, `false` if the game has no fonts loaded.

**Default:** `x` and `y` are 0.

**Warnings.**

- Throws `ArgumentNullException` if `context` or `text` is null, and `ArgumentOutOfRangeException` if the sprite, font
  or either position is over 255.
- Throws `ArgumentException` for text the encoding can't write, and `NotSupportedException` if the build has no text
  encoding.
- Throws `InvalidOperationException` off the game thread or with a context that isn't the current one.
- The game checks neither the sprite nor the font. A sprite the game isn't showing, or a font number past the last one,
  writes wherever that entry points.
