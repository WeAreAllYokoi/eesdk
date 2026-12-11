# TextSpeed.cs

Source: `src/EmeraldExpansion.Sdk/TextSpeed.cs`. Namespace: `EmeraldExpansion.Sdk`.

A text speed a mod decides, without changing the player's saved option.

## `TextSpeed`

```csharp
public static class TextSpeed
```

A dialogue text speed decided by a mod. It needs no service: call [`Force`](#textspeedforceexpansiongame-funcguestcontext-int)
with your mod's game.

**Example:**

```csharp
// While the mod loads: instant text once the player has beaten the game
uint cleared = game.Flags.IdOf("FLAG_SYS_GAME_CLEAR");
TextSpeed.Force(game, ctx => game.Flags.Get(ctx, cleared) ? 3 : null);
```

### `TextSpeed.Force(ExpansionGame, Func<GuestContext, int?>)`

```csharp
public static void Force(ExpansionGame game, Func<GuestContext, int?> speed)
```

Forces a text speed while `speed` returns one; `null` leaves the player's own. The speeds are the game's options: 0
slow, 1 mid, 2 fast and 3 instant.

It wraps the part of `GetPlayerTextSpeed` that reads the player's option. In build 46 that's the compiler's split copy,
`GetPlayerTextSpeed.part.0`, which every text printer reaches. The frame delay, the speed modifier, the scroll speed
and the instant-text check all come from the game's own tables for the forced speed.

The game asks `speed` each time it reads the text speed, several times a frame while text prints, on the game thread.

- The game's own forced mid speed, for `messageautoscroll`, still wins over yours.
- The `FLAG_TEXT_SPEED_INSTANT` binding and `TEXT_SPEED_INSTANT` apply only while `speed` returns `null`.
- When more than one mod forces a speed, they're asked in [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order), the mod highest
  in it first, and the first one that returns a speed wins.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | Your mod's game. |
| `speed` | `Func<GuestContext, int?>` | The speed to force now, 0 to 3, or `null` for the player's. |

**Warnings.**

- Throws `ArgumentNullException` if `game` or `speed` is null, and `ArgumentException` if the build has no
  `GetPlayerTextSpeed.part.0`.
- A speed outside 0 to 3 throws `ArgumentOutOfRangeException` when the game reads it, which is blamed on your mod.
- The build's compiler can inline a function into its callers. See
  [mod lifecycle](https://github.com/WeAreAllYokoi/eesdk/wiki/Mod-lifecycle) for the hooks it affects.
