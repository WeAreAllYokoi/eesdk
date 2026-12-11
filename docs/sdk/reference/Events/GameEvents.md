# GameEvents.cs

Source: `src/EmeraldExpansion.Sdk/Events/GameEvents.cs`. Namespace: `EmeraldExpansion.Sdk`.

Moments in the game a mod can listen for: a new game, a continue, loading and saving, entering a map, battles
starting and ending, a Pokémon being created, and flags and vars changing. Get them from
[`ExpansionGame.Events`](../ExpansionGame.Events.md#expansiongameevents). [Events](https://github.com/WeAreAllYokoi/eesdk/wiki/Events) shows them in
use.

## `GameEvents`

```csharp
public sealed class GameEvents
```

The game's events.

**Hooks.** Each event hooks one or more game functions, its anchors, through your mod's own `Mod`. That happens the
first time your mod subscribes to the event, so an event nobody subscribes to costs the game nothing. The hooks belong
to your mod like any other hook. They join the chains of hooks on those functions, they're taken back if your mod
fails to load, and what a handler throws is blamed on your mod. Unsubscribing stops your handler being called. The hook
itself stays until your mod is unloaded, and from then on only checks that nobody is listening.

**Capabilities.** Each event needs an SDK capability ([`Capabilities`](../Capabilities.md#capabilities)). The first
subscription checks it before anything is hooked. If the running build lacks it, or has no API descriptor and the
event needs one, the subscription throws, naming what's missing. Getting `game.Events` never throws; only subscribing
does.

**Handlers** run on the game thread, inside the game function the event comes from. Each gets a
[`GameEventContext`](GameEventArgs.md#gameeventcontext), whose `Guest` is valid only while the handler runs. Call game
functions through it: `GameFunctions.Call`, or [`ExpansionFlags.Get`](../Flags/FlagsAndVars.md#expansionflagsgetguestcontext-uint)
and the like. To change gameplay state at any other moment than the event itself, queue the change with
[`ExpansionGame.RunAtFieldBoundary`](../ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext).

**A handler that throws stops the game.** It isn't caught, skipped or disabled. The exception leaves the game function
the event was raised from, your mod is recorded as the one at fault, along with the function's name, and the host stops
the game, as it does for any other hook of yours that throws. Later handlers, yours or other mods', don't run for that
occurrence. No event isolates handler failures, for a reason: every event is raised in the middle of a game function
whose callers go on to use what it did, and a handler may already have changed game state before it threw. Carrying on
with the handler disabled could leave the game in a state it never reaches by itself. Catch inside your handler
whatever you can recover from.

**What an event sees.** Every call of an anchor reaches its hook. What the game does without calling the anchor isn't
seen, and each event below lists the paths that reach the same state without going through it. No event claims to
see every way the game can get there. Whether a call site was inlined by the compiler is covered in
[Mod lifecycle](https://github.com/WeAreAllYokoi/eesdk/wiki/Mod-lifecycle).

**Example:**

```csharp
var game = ExpansionSdk.Attach(mod);
game.Events.MapEntered += e => mod.Log.Info($"entered {e.MapName ?? e.Map.ToString()}");
game.Events.BattleStarted += e => mod.Log.Info("battle");
game.Events.FlagChanged += e => mod.Log.Info($"{e.Name}: {e.OldValue} -> {e.NewValue}");
```

### `GameEvents.NewGame`

```csharp
public event Action<GameEventContext>? NewGame
```

A new game has just been set up.

The game's `CB2_NewGame` calls `NewGameInitData` once, when the player starts a new game, before the first map loads.
This event is raised when that returns. By then the save blocks, flags, vars, party, bag and PC have been reset and
the warp to the truck is set, so whatever your handler sets becomes part of the new game. [`MapEntered`](#gameeventsmapentered)
for the truck follows.

**When it fires:** when `NewGameInitData` returns.

**Warnings.** `NewGameInitData` clears every flag and var with `memset`, which raises no
[`FlagChanged`](#gameeventsflagchanged). It then runs the script that sets the initial map flags, which raises one for
each. Needs [`Capabilities.EventsNewGame`](../Capabilities.md#capabilitieseventsnewgame).

### `GameEvents.ContinueGame`

```csharp
public event Action<GameEventContext>? ContinueGame
```

The player chose Continue.

The main menu makes `CB2_ContinueSavedGame` the main callback once, and it replaces itself before it returns, so this
is raised once per continue. The save was already read at boot ([`SaveLoaded`](#gameeventssaveloaded)), so saved
flags, vars and the party are the save's. The map hasn't been set up yet.

**When it fires:** when `CB2_ContinueSavedGame` starts.

**Warnings.** It's also raised when the game reloads the save after a wireless link error, without the player choosing
anything, because `ReloadSave` makes `CB2_ContinueSavedGame` the main callback too. An ordinary continue goes straight
back to the saved spot without loading the map through a warp, so no `MapEntered` follows. The exception is a save
with its continue warp set, after the Hall of Fame for example, which does load the map through a warp. Needs
[`Capabilities.EventsContinue`](../Capabilities.md#capabilitieseventscontinue).

### `GameEvents.SaveLoaded`

```csharp
public event Action<GameEventContext>? SaveLoaded
```

The game has read its save into the save blocks, and copied the party and object events out of them.

`LoadGameSave(SAVE_NORMAL)` calls `CopyPartyAndObjectsFromSave`. The game does that once at boot, before the title
screen, and again when it reloads the save after a wireless link error.

**When it fires:** when `CopyPartyAndObjectsFromSave` returns.

**Warnings.** The game calls it whether or not the slot held a save, so on an empty or corrupt save you see the cleared
save blocks. The game records what it found in `gSaveFileStatus` only after this returns. The Hall of Fame reads its
own sectors without it. Needs [`Capabilities.EventsSave`](../Capabilities.md#capabilitieseventssave).

### `GameEvents.Saving`

```csharp
public event Action<GameEventContext>? Saving
```

The game is about to save. This is raised before the party and object events are copied into the save blocks and the
blocks are written, so whatever your handler changes is saved. Every kind of save goes through it: the player's save,
the Hall of Fame, and the partial saves of link play and the Battle Frontier.

**When it fires:** when `CopyPartyAndObjectsToSave` starts.

**Warnings.** This event comes before the write. Once the save is on disk, the host raises
[`Mod.SaveWritten`](../platform/Mod.md#modsavewritten); on build 46 that's after the native save is written. Needs
[`Capabilities.EventsSave`](../Capabilities.md#capabilitieseventssave).

### `GameEvents.MapEntered`

```csharp
public event Action<MapEnteredContext>? MapEntered
```

The player is entering a map.

Both ways the game loads a map call `RunOnTransitionMapScript`. One is `LoadMapFromWarp`, for warps, doors, the new
game's truck, blacking out, the continue warp and the credits. The other is `LoadMapFromCameraTransition`, for walking
across a map's edge into the next. By then the location and map header are the new map's, and its temporary flags and
vars are cleared. The map's own on-transition script runs right after your handler, so it sees what you set. The map
comes from `gSaveBlock1Ptr->location`.

**When it fires:** when `RunOnTransitionMapScript` starts.

**Warnings.** It isn't raised when the game returns to the map it was on without loading it again: after a battle, a
menu or the bag, and on an ordinary continue (see [`ContinueGame`](#gameeventscontinuegame)). Needs
[`Capabilities.EventsMap`](../Capabilities.md#capabilitieseventsmap).

### `GameEvents.BattleStarted`

```csharp
public event Action<GameEventContext>? BattleStarted
```

A battle has started. It's raised once per battle, for every kind of battle: wild, trainer, scripted, link and
recorded.

The event watches `CB2_InitBattleInternal`, and is raised when it returns having set `gMain.inBattle`, which was clear
when it started. That's the battle's commit point: the main callback is now `CB2_HandleStart*`, and the parties and
`gBattleTypeFlags` are the battle's. Read [`CurrentBattle`](#gameeventscurrentbattleguestcontext) for where and what kind
of battle it is.

**When it fires:** when `CB2_InitBattleInternal` returns with `gMain.inBattle` newly set.

**Warnings.** `CB2_InitBattle` isn't used as the anchor, because it can run more than once per battle. When ADMG's
state-access check fails, it returns early, from inside `CB2_InitBattleInternal` too, and runs again the next frame.
Those early returns leave `gMain.inBattle` clear and raise nothing. A battle the game abandons that way for good raises
nothing at all. Needs [`Capabilities.EventsBattle`](../Capabilities.md#capabilitieseventsbattle).

### `GameEvents.BattleEnded`

```csharp
public event Action<GameEventContext>? BattleEnded
```

A battle has ended, and the game is going back to where it came from.

The battle engine's end of battle makes `ReturnFromBattleToOverworld` the main function, which runs every frame until
it clears `gMain.inBattle`. So this is raised once per battle: for wild and trainer battles in the field, whether won,
lost or fled, and for Safari and Battle Frontier battles. When it's raised, `gSpecialVar_Result` holds the battle's
outcome, and the main callback is the one the battle returns to.

**When it fires:** when `ReturnFromBattleToOverworld` returns having cleared `gMain.inBattle`, which was set when it
started.

**Warnings.** Where it isn't raised, a `BattleStarted` has no matching `BattleEnded`. It isn't raised in these cases:

- Link battles. The function returns early while linked players are connected, and the link controllers clear
  `gMain.inBattle` and leave the battle themselves.
- A wireless link error that reloads the save, which clears `gMain.inBattle` directly.
- The FRLG Oak and Old Man tutorial controller, and the Safari controller of a link battle, which end the battle
  themselves.
- Possibly recorded battles played back. They can be ended by their controller or quit with B, both of which clear
  `gMain.inBattle` without this function. Whether the event is raised for them hasn't been verified.

Needs [`Capabilities.EventsBattle`](../Capabilities.md#capabilitieseventsbattle).

### `GameEvents.TrackBattles()`

```csharp
public void TrackBattles()
```

Installs the battle-tracking hooks so [`CurrentBattle`](#gameeventscurrentbattleguestcontext) can report the active
battle without subscribing to `BattleStarted`, `BattleEnded` or `PokemonFainted`. Call during mod load. Needs
[`Capabilities.EventsBattle`](../Capabilities.md#capabilitieseventsbattle).

### `GameEvents.CurrentBattle(GuestContext)`

```csharp
public BattleInfo? CurrentBattle(GuestContext context)
```

The battle this game instance is currently in, captured when `CB2_InitBattleInternal` commits (before any
`BattleStarted` handler runs) and cleared when `ReturnFromBattleToOverworld` clears `gMain.inBattle`, when
`CB2_WhiteOut` runs, or when the next battle starts, whichever comes first.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | Current game-thread context. |

**Returns:** The active [`BattleInfo`](GameEventArgs.md#battleinfo), or `null` outside a battle, or if none of
[`TrackBattles`](#gameeventstrackbattles), [`BattleStarted`](#gameeventsbattlestarted),
[`BattleEnded`](#gameeventsbattleended) or [`PokemonFainted`](#gameeventspokemonfainted) was called or subscribed before
the battle started.

To populate [`BattleInfo.WildSource`](GameEventArgs.md#battleinfowildsource), battle tracking also hooks whichever of the
wild battle setup functions in `src/battle_setup.c` the running build exports (missing ones are skipped rather than
failing the capability):

- `Encounter`: `BattleSetup_StartWildBattle`, `BattleSetup_StartDoubleWildBattle`
- `Scripted`: `BattleSetup_StartScriptedWildBattle`, `BattleSetup_StartScriptedDoubleWildBattle`,
  `BattleSetup_StartLegendaryBattle`, `BattleSetup_StartLatiBattle`, `StartGroudonKyogreBattle`, `StartRegiBattle`,
  `StartMarowakBattle`
- `Roamer`: `BattleSetup_StartRoamerBattle`

Other entry points in `battle_setup.c` (`BattleSetup_StartBattlePikeWildBattle`, `StartWallyTutorialBattle`,
`StartOldManTutorialBattle`, `DoStandardWildBattle_Debug`) and mod-started wild battles leave `WildSource` as `Unknown`.
The per-game marker is read and cleared when `CB2_InitBattleInternal` commits; if a battle setup is abandoned before
reaching battle start, its marker stays pending until the next battle commits and is cleared then.

### `GameEvents.PokemonFainted`

```csharp
public event Action<PokemonFaintedContext>? PokemonFainted
```

A player-party Pokémon's HP reached 0 during a battle. It's raised once for each slot in
[`ExpansionGame.Party`](../ExpansionGame.World.md#expansiongameparty) whose HP goes from above 0 to 0.

Per-game HP tracking resets at battle start (`CB2_InitBattleInternal` setting `gMain.inBattle`), so a Pokémon that enters
battle already at 0 HP raises nothing, while a Pokémon revived above 0 HP and knocked out again in the same battle raises
the event again. `BattleMainCB2` is used instead of `Cmd_tryfaintmon` because `BattleMainCB2` runs every battle frame and
reading `Party` sees the exact frame a player Pokémon's HP drops to 0, whereas `Cmd_tryfaintmon` runs a few frames later
and for both sides.

**When it fires:** when `BattleMainCB2` returns while `gMain.inBattle` is set, for each player-party slot whose HP
went from above 0 to 0 since the previous frame (or since battle start).

**Warnings.** Not seen: HP reaching 0 outside battle, such as field poison. Needs
[`Capabilities.EventsPokemonFainted`](../Capabilities.md#capabilitieseventspokemonfainted).

### `GameEvents.MonCreated`

```csharp
public event Action<MonCreatedContext>? MonCreated
```

A Pokémon has been built. It's raised with the address of the `struct BoxPokemon` that `CreateBoxMon` filled in, and
the species, level and personality it was called with.

`CreateMon` and all its variants call `CreateBoxMon`. `CreateMon` itself is inlined into some callers, but every copy
still calls `CreateBoxMon`. So this is raised for gifts, eggs (when the egg is made, not when it hatches, since hatching
changes the egg in place), in-game trades, roamers, wild Pokémon, and trainer and facility parties, the enemy's
Pokémon included. The debug menu's PC fill raises it too.

**When it fires:** when `CreateBoxMon` returns.

**Warnings.** The callers finish the Pokémon after `CreateBoxMon` returns. `CreateMon` sets its level and mail; others
set its IVs, nature, moves and stats. Many build it in a local on the stack and copy it into the party or a box
afterwards. So read what `CreateBoxMon` wrote here, and find the finished Pokémon later, at `BattleStarted` or a field
boundary. Pokémon that arrive whole, by trade, link, Mystery Gift or the Union Room, are copied, not created, and raise
nothing. Needs [`Capabilities.EventsMonCreated`](../Capabilities.md#capabilitieseventsmoncreated).

### `GameEvents.FlagChanged`

```csharp
public event Action<FlagChangedContext>? FlagChanged
```

A flag changed. Script commands (`setflag`, `clearflag`), trainer defeats and the game's C code all use `FlagSet`,
`FlagClear` and `FlagToggle`, and so do [`ExpansionFlags.Set`](../Flags/FlagsAndVars.md#expansionflagssetguestcontext-uint)
and [`Clear`](../Flags/FlagsAndVars.md#expansionflagsclearguestcontext-uint).

The flag is read before and after the call: a saved flag from `SaveBlock1`, any other with the game's `FlagGet`, which
other mods' hooks on `FlagGet` see. The event is raised only if the value differs, so setting a flag that was already
set raises nothing.

**When it fires:** when `FlagSet`, `FlagClear` or `FlagToggle` returns having changed the flag.

**Warnings.** A call with an ID the game refuses, and flag 0, raise nothing and add no read of their own. Nor does a
saved flag changed before the game has set up its save blocks, since there's nothing to read it from. Flags the game
clears in bulk with `memset` aren't seen:

- the temporary flags on every map load (`ClearTempFieldEventData`; its five `FlagClear` calls on system flags are
  seen)
- the daily flags and the Kanto daily flags when the day changes (`ClearDailyFlags`)
- every flag on a new game (`InitEventData`)

Needs [`Capabilities.EventsFlags`](../Capabilities.md#capabilitieseventsflags).

### `GameEvents.VarChanged`

```csharp
public event Action<VarChangedContext>? VarChanged
```

A var changed through `VarSet`. [`ExpansionVars.Set`](../Flags/FlagsAndVars.md#expansionvarssetguestcontext-uint-uint)
uses `VarSet`, and so does part of the game's C code.

The var is read before and after the call: a saved var from `SaveBlock1`, any other with the game's `VarGet`. The event
is raised only if the value differs.

**When it fires:** when `VarSet` returns having changed the var.

**Warnings.** Much of the game writes vars without `VarSet`, and none of that is seen:

- the script commands `setvar`, `addvar`, `subvar`, `copyvar` and `setorcopyvar`, which write through the var's pointer
- C code that writes through ADMG's var spans or `gSaveBlock1Ptr->vars` directly
- the special vars, which the game mostly sets through their own globals, such as `gSpecialVar_Result`
- the bulk clears of the temporary vars on every map load, and of every var on a new game

To follow a var you care about, read it instead
([`ExpansionVars.ReadSaved`](../Flags/FlagsAndVars.md#expansionvarsreadsaveduint)). A call with an ID the game refuses
raises nothing and adds no read of its own. Needs [`Capabilities.EventsFlags`](../Capabilities.md#capabilitieseventsflags).
