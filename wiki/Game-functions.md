Every function of the game is reachable by its decomp name: `FlagSet`, `CreateBoxMon`, `UpdateFollowingPokemon`. A mod
can run code before or after one, wrap it, replace it, or call it, through
[`game.Functions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IGameFunctions.md#igamefunctions). This is the lowest level the SDK offers; the
other guides are built on it. Reach for it when no feature does what you need.

## Hook, wrap or replace a function

Do these while your mod loads:

```csharp
// Before the function runs
game.Functions.Hook("HealPlayerParty", ctx => mod.Log.Info("The party is being healed."));

// When it returns; ctx.Result is its return value
game.Functions.HookReturn("GetMonData2", ctx => { /* read or change ctx.Result */ });

// In its place, deciding when it runs
game.Functions.Wrap("DoWhiteOut", (ctx, next) =>
{
    mod.Log.Info("Whited out.");
    next();
});

// Instead of it; only one mod may replace a function
game.Functions.Replace("UpdateFollowingPokemon", ctx => { /* your body */ });
```

- A hook's [`GuestContext`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/GuestContext.md#guestcontext) has the function's arguments,
  `ctx.Argument(0)` onwards, and the game's memory. It's valid only while your callback runs.
- Wrappers nest in the [load order](Load-order), the mod highest in it outermost; one mod's wrappers in the order it added them. A wrapper that doesn't call `next` skips the function and every
  wrapper inside it.
- Prefer a wrapper to a replacement: a second mod's replacement of the same function is refused, and the game can't
  start.

Every hook belongs to your mod: it's taken back if your mod fails to load, and what it throws stops the game, naming your
mod and the function. [Mod lifecycle](Mod-lifecycle#who-wins-when-mods-meet) has the full order.

## Where a hook isn't reached

A hook is on the function itself. Where the compiler inlined the function into its caller, that call doesn't reach the
hook, and state the game writes directly, without calling a function, raises nothing.
[Mod lifecycle](Mod-lifecycle#how-hooks-reach-the-game) lists the functions this affects on build 46.

## Call a function

From inside one of your callbacks, call any game function by name:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    uint roll = game.Functions.Call(ctx, "Random32").AsUInt32();
});
```

[`Call`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IGameFunctions.md#igamefunctionscallguestcontext-string-uint) checks the arguments against
the build's prototype before any game code runs, then reads the result as the prototype's return type
([`CallResult`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/CallResult.md#callresult)). The call goes through the function's hooks, other mods'
included. For a function's out-parameters, reserve stack space with
[`ctx.Reserve`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/GuestContext.md#guestcontextreserveint).

A few names belong to more than one function: two source files can each have a private function of the same name. The
SDK refuses such a name rather than guess. Use the descriptor's source-qualified alias for the one you mean: build 46
has three static functions named `CreateBerrySprite`, and its descriptor has aliases for two of them,
`src_berry_blender_c__CreateBerrySprite` and `src_item_menu_icons_c__CreateBerrySprite`.

Name the functions you hook and call in your manifest's `requires`, with their prototypes if they matter, so a build that
changed them refuses your mod before it starts. See [versions](Versions#how-compatibility-is-decided).

## Find a symbol

[`game.Symbols.Address`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IGameSymbols.md#igamesymbolsaddressstring) gives the address of a variable or
table in the running build, such as `gSaveBlock1Ptr`. Never write an address into your mod: it changes from build to
build.
