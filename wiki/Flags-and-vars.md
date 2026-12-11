Flags and vars are the game's switches and counters: whether the player has a badge, which step of a quest they're on,
whether a trainer was beaten. A mod reads and changes them through [`game.Flags` and
`game.Vars`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md), by the build's names. Require `sdk.flags` in your manifest.

## Read and change one

Look up the ID by name once, then read or change it from a game callback:

```csharp
uint badge = game.Flags.IdOf("FLAG_BADGE01_GET");
uint steps = game.Vars.IdOf("VAR_LITTLEROOT_INTRO_STATE");

game.RunAtFieldBoundary(ctx =>
{
    if (!game.Flags.Get(ctx, badge))
        game.Flags.Set(ctx, badge);
    mod.Log.Info($"Intro state: {game.Vars.Get(ctx, steps)}");
});
```

`Get`, `Set` and `Clear` call the game's own `FlagGet`, `FlagSet`, `FlagClear`, `VarGet` and `VarSet`, so they need a
[`GuestContext`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/GuestContext.md#guestcontext): the one an event or a field-boundary callback
gives you. Going through the game's functions means other mods' hooks, and the
[`FlagChanged` and `VarChanged`](Events) events, see your change.

To read a saved flag or var from anywhere, without a callback, use
[`ReadSaved`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md#expansionflagsreadsaveduint). It reads the save block directly, so
from another thread the value may be a frame old.

Every ID is checked before it reaches the game. An ID the game would refuse throws instead. That matters because the
game counts each refused ID, and a refusal while a battle is starting abandons the battle.

## Know what kind of flag it is

Not every flag lasts. [`Kind`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md#flagvarstorekinduint) says what the game does with an
ID ([`FlagVarKind`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md#flagvarkind)):

- **Saved** flags and vars are kept in the save.
- **Temp** ones are cleared every time a map loads.
- **Daily** ones are cleared when the day changes.
- **Special** ones are scratch the game never saves, such as `VAR_RESULT`.
- The extended banks are saved in sections of their own: the Kanto flags and vars, the
  [feature binding](Feature-bindings) slots and the defeat flags of added trainers.

## Keep state of your own in a flag

A flag or var your mod uses for its own state should be one the build leaves free. Reserve it while your mod loads, so
no other mod that reserves takes it too:

```csharp
uint met = game.Flags.Reserve("FLAG_UNUSED_0x020");
```

[`Reserve`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md#flagvarstorereserveuint) only works between mods that reserve. The game,
and a mod that writes the flag without reserving it, know nothing of it. Build 46 sets aside no save space for mods, so
a free flag is the player's save at your own risk.

Prefer a reserved flag or var only when the game's own scripts must read it. For state only your mod reads, keep it in
your mod's [save data](Save-data): it's matched by your mod's ID, so it survives other mods coming
and going, while a flag is matched only by its number.

## Watch for changes

[`FlagChanged` and `VarChanged`](Events) are raised when a flag or var changes through the game's functions. A new
game clears them all at once without raising either, so read the state you care about on `NewGame` and `SaveLoaded` as
well.
