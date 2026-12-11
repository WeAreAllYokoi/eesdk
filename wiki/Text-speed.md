The player chooses a text speed in the options: slow, mid or fast, and Emerald Expansion adds instant. A mod can force a
speed while it likes, without changing the player's saved option, through
[`TextSpeed.Force`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TextSpeed.md#textspeedforceexpansiongame-funcguestcontext-int).

## Force a speed

While your mod loads, give a function that returns the speed to use now, or `null` to leave the player's own:

```csharp
uint cleared = game.Flags.IdOf("FLAG_SYS_GAME_CLEAR");
TextSpeed.Force(game, ctx => game.Flags.Get(ctx, cleared) ? 3 : null);   // instant once the game is beaten
```

The speeds are the game's: 0 slow, 1 mid, 2 fast, 3 instant. The game asks your function every time it reads the text
speed, several times a frame while text prints, so keep it quick.

The player's option is never changed. As soon as your function returns `null`, their own speed is back.

## What still wins

- The game's own `messageautoscroll` forces mid speed, and wins over yours.
- Instant text from the `FLAG_TEXT_SPEED_INSTANT` binding applies only while your function returns `null`. See
  [feature bindings](Feature-bindings).
- When several mods force a speed, they're asked in the [load order](Load-order), the mod highest in it first, and the first that returns
  a speed wins.
