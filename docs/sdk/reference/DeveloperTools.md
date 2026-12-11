# DeveloperTools.cs

Source: `src/EmeraldExpansion.Sdk/DeveloperTools.cs`. Namespace: `EmeraldExpansion.Sdk`.

Expansion's developer screens (the field debug menu, the battle debug menu, the Pokémon sprite visualizer and
quickstart), switched on for a development session, plus the actions those screens run. Get it from
[`ExpansionGame.DeveloperTools`](#expansiongamedevelopertools).

## `BattleDebug`

```csharp
public sealed class BattleDebug
```

The battle debug menu of a development battle, from [`DeveloperSession.Battle`](#developersessionbattle).

[`Open`](#battledebugopenguestcontext) asks for the menu, and it opens at the player's next action choice, as pressing
SELECT does. While it's open, [`Apply`](#battledebugapplyguestcontext-int-battledebugfield-int-int) changes a
battler's values and [`ForceResult`](#battledebugforceresultguestcontext-battledebugoutcome) ends the battle. When the
menu closes, it copies each changed battler's held item, status, HP, max HP and moves back to its party Pokémon, as the
menu does after its own edits. Link and recorded battles are refused.

The menu needs the session's [`BattleMenu`](#developertool) and the build's `DEBUG_BATTLE_MENU`, which is off in a
release build.

### `BattleDebug.State(GuestContext)`

```csharp
public BattleDebugState State(GuestContext context)
```

Where the battle debug menu is right now. It answers whether or not a session is running.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the menu's state. See [`BattleDebugState`](#battledebugstate).

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one. The other methods of
this class that call the game throw these too.

### `BattleDebug.SelectedBattler(GuestContext)`

```csharp
public int? SelectedBattler(GuestContext context)
```

The battler the open menu is showing.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the battler, or `null` when the menu isn't open.

**Warnings.** Throws `NotSupportedException` if the build's descriptor lacks `MAX_BATTLERS_COUNT`.

### `BattleDebug.Query(GuestContext)`

```csharp
public IReadOnlyList<BattlerInspection> Query(GuestContext context)
```

Every battler of the running battle, read from `gBattleMons` as the menu shows them. It doesn't need the menu to be
open.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** one [`BattlerInspection`](#battlerinspection) per battler, `gBattlersCount` of them.

**Warnings.** Throws `InvalidOperationException` if the session has ended, doesn't enable `BattleMenu`, or no battle is
running.

### `BattleDebug.Open(GuestContext)`

```csharp
public DeveloperToolsResult Open(GuestContext context)
```

Asks for the menu. It opens at the player's next action choice, if the menu is still allowed then.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `Done` when the request is queued; `SessionEnded` or `ToolDisabled`; or `WrongState` when the menu isn't
allowed now: no battle is running, the battle's main callback isn't running, it's a link or recorded battle, or the
build has no battle debug menu.

### `BattleDebug.CancelOpen(GuestContext)`

```csharp
public bool CancelOpen(GuestContext context)
```

Withdraws a request that hasn't opened the menu yet. It works whether or not a session is running.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if a request was waiting.

### `BattleDebug.Apply(GuestContext, int, BattleDebugField, int, int)`

```csharp
public DeveloperToolsResult Apply(GuestContext context, int battler, BattleDebugField field, int value, int index = 0)
```

Changes one value of a battler while the menu is open, and marks the battler changed, so the menu copies it back when
it closes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `battler` | `int` | The battler. |
| `field` | `BattleDebugField` | The value to change. See [`BattleDebugField`](#battledebugfield) for each one's range. |
| `value` | `int` | The new value. |
| `index` | `int` | For `Move` and `Pp`, the move slot; for `StatStage`, the stat. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the menu isn't open; or `Refused` for a
negative argument, a battler outside the battle, or a value or index outside the field's range.

**Default:** `index` is 0.

**Warnings.** Throws `ArgumentOutOfRangeException` for a `field` that isn't a `BattleDebugField`.

### `BattleDebug.ForceResult(GuestContext, BattleDebugOutcome)`

```csharp
public DeveloperToolsResult ForceResult(GuestContext context, BattleDebugOutcome outcome)
```

Ends the battle with an outcome while the menu is open, as the menu's Instant Win does, and closes the menu.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `outcome` | `BattleDebugOutcome` | How the battle ends. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the menu isn't open; or `Refused` for `Ran` in
a trainer battle.

**Warnings.** Throws `ArgumentOutOfRangeException` for an `outcome` that isn't a `BattleDebugOutcome`.

### `BattleDebug.Close(GuestContext)`

```csharp
public DeveloperToolsResult Close(GuestContext context)
```

Closes the menu, as SELECT does. The menu copies the changed battlers back to their party Pokémon as it closes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `Done`; `SessionEnded`; or `WrongState` if the menu isn't open. It doesn't check that the session enables
`BattleMenu`.

## `BattleDebugField`

```csharp
public enum BattleDebugField
```

A value [`BattleDebug.Apply`](#battledebugapplyguestcontext-int-battledebugfield-int-int) changes on a battler, the
build's `ADMG_BATTLE_DEBUG_*`.

| Value | Number | Meaning |
|---|---|---|
| `Hp` | 0 | Current HP, no more than the battler's max HP. |
| `MaxHp` | 1 | Max HP, from 1 to 65535, and no less than the battler's current HP. |
| `Status1` | 2 | The status condition word, `status1`. It goes in exactly as given; nothing checks it. |
| `HeldItem` | 3 | The held item: any item ID below `ITEMS_COUNT`. |
| `Ability` | 4 | The ability: any ability ID below `ABILITIES_COUNT`. |
| `Move` | 5 | A move: `index` is the move slot, below `MAX_MON_MOVES`, and the value any move ID below `MOVES_COUNT`. |
| `Pp` | 6 | A move's PP: `index` is the move slot, and the value 0 to 255. |
| `StatStage` | 7 | A stat stage: `index` is the stat, a `STAT_*` value below `NUM_BATTLE_STATS`, and the value is the stored stage, 0 to `MAX_STAT_STAGE` (12), with 6 as neutral. The menu shows it as −6 to +6, so 8 shows as +2. |

## `BattleDebugOutcome`

```csharp
public enum BattleDebugOutcome
```

How [`BattleDebug.ForceResult`](#battledebugforceresultguestcontext-battledebugoutcome) ends a battle. Every outcome
ends it the way the menu's Instant Win does.

| Value | Number | Meaning |
|---|---|---|
| `Won` | 0 | The player wins (`B_OUTCOME_WON`). |
| `Lost` | 1 | The player loses (`B_OUTCOME_LOST`). |
| `Drew` | 2 | A draw (`B_OUTCOME_DREW`). |
| `Ran` | 3 | The player runs away (`B_OUTCOME_RAN`). Refused in a trainer battle. |

## `BattleDebugState`

```csharp
public enum BattleDebugState
```

Where the battle debug menu is.

| Value | Number | Meaning |
|---|---|---|
| `Closed` | 0 | The menu isn't open, and no request to open it is waiting. |
| `Queued` | 1 | [`Open`](#battledebugopenguestcontext) asked for the menu. It opens at the player's next action choice, if it's still allowed then. |
| `Opening` | 2 | The menu screen is starting up or fading in. |
| `Open` | 3 | The menu is up and taking input. Only now can values be changed or the battle ended. |
| `Closing` | 4 | The menu is fading out, back to the battle. |

## `BattlerInspection`

```csharp
public sealed record BattlerInspection
```

A battler as the battle debug menu shows it, as [`BattleDebug.Query`](#battledebugqueryguestcontext) returns it.

### `BattlerInspection(int, int, int, int, int, uint, int, int, IReadOnlyList<int>, IReadOnlyList<int>, IReadOnlyList<int>, bool)`

```csharp
public BattlerInspection(int Battler, int Species, int Level, int Hp, int MaxHp, uint Status1, int Ability, int HeldItem, IReadOnlyList<int> Moves, IReadOnlyList<int> Pp, IReadOnlyList<int> StatStages, bool Absent)
```

Describes a battler. The SDK makes these from `gBattleMons`; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Battler` | `int` | The battler. |
| `Species` | `int` | Its species. |
| `Level` | `int` | Its level. |
| `Hp` | `int` | Its current HP. |
| `MaxHp` | `int` | Its max HP. |
| `Status1` | `uint` | Its status condition word. |
| `Ability` | `int` | Its ability. |
| `HeldItem` | `int` | Its held item. |
| `Moves` | `IReadOnlyList<int>` | Its moves. |
| `Pp` | `IReadOnlyList<int>` | Each move's PP. |
| `StatStages` | `IReadOnlyList<int>` | Its stat stages, as stored. |
| `Absent` | `bool` | Whether its position is empty. |

### `BattlerInspection.Battler`

```csharp
public int Battler { get; init; }
```

The battler, from 0 to `gBattlersCount` − 1.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Species`

```csharp
public int Species { get; init; }
```

The battler's species.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Level`

```csharp
public int Level { get; init; }
```

The battler's level.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Hp`

```csharp
public int Hp { get; init; }
```

The battler's current HP.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.MaxHp`

```csharp
public int MaxHp { get; init; }
```

The battler's max HP.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Status1`

```csharp
public uint Status1 { get; init; }
```

The battler's status condition word, `status1`, with the build's `STATUS1_*` bits.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Ability`

```csharp
public int Ability { get; init; }
```

The battler's ability.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.HeldItem`

```csharp
public int HeldItem { get; init; }
```

The battler's held item, or 0.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Moves`

```csharp
public IReadOnlyList<int> Moves { get; init; }
```

The battler's moves, `MAX_MON_MOVES` of them, 0 for an empty slot.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Pp`

```csharp
public IReadOnlyList<int> Pp { get; init; }
```

The PP of each move, in the same order as [`Moves`](#battlerinspectionmoves).

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.StatStages`

```csharp
public IReadOnlyList<int> StatStages { get; init; }
```

The battler's stat stages, `NUM_BATTLE_STATS` of them in `STAT_*` order, as stored: 0 to 12, with 6 as neutral.

Set when the object is created (`init`), read-only after that.

### `BattlerInspection.Absent`

```csharp
public bool Absent { get; init; }
```

Whether the battler's position is empty (`gAbsentBattlerFlags`). The other values are then whatever is left there.

Set when the object is created (`init`), read-only after that.

## `DebugTimeOfDay`

```csharp
public enum DebugTimeOfDay
```

The four times of day that [`DeveloperField.SetTimeOfDay`](#developerfieldsettimeofdayguestcontext-debugtimeofday)
moves the clock to, as the debug menu's "Set time of day" does. The hour each begins at depends on the build's
times-of-day setting; the game looks it up.

| Value | Number | Meaning |
|---|---|---|
| `Morning` | 0 | The hour morning begins (`ADMG_MORNING_HOUR_BEGIN`). |
| `Day` | 1 | The hour day begins (`ADMG_DAY_HOUR_BEGIN`). |
| `Evening` | 2 | The hour evening begins (`ADMG_EVENING_HOUR_BEGIN`). |
| `Night` | 3 | The hour night begins (`ADMG_NIGHT_HOUR_BEGIN`). |

## `DeveloperField`

```csharp
public sealed class DeveloperField
```

The field debug menu and the actions it offers, from [`DeveloperSession.Field`](#developersessionfield). Each action
runs the game's own operation, the one the debug menu runs.

Run them from [field boundary work](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext). The menu,
warps, time changes and daily events check for an idle field themselves and return `WrongState` without one; the
other actions don't check.

Every action needs the session's [`FieldMenu`](#developertool), except [`IsMenuOpen`](#developerfieldismenuopenguestcontext),
`InspectFlag` and `InspectVar`, which need no session at all. Opening the menu also needs the build's
`DEBUG_OVERWORLD_MENU`, which is off in a release build; the actions don't.

The methods that call the game throw `ArgumentNullException` if `context` is null, and `InvalidOperationException` off
the game thread or with a context that isn't the current one.

### `DeveloperField.OpenMenu(GuestContext)`

```csharp
public DeveloperToolsResult OpenMenu(GuestContext context)
```

Opens the field debug menu, as R+START does.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; or `WrongState` if the field isn't idle, the menu is already
open, the player's controls are locked, a fade is running, or the build has no field debug menu.

### `DeveloperField.IsMenuOpen(GuestContext)`

```csharp
public bool IsMenuOpen(GuestContext context)
```

Whether the field debug menu is open, however it was opened. It answers whether or not a session is running.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if the menu is open.

### `DeveloperField.Warp(GuestContext, MapId, int)`

```csharp
public DeveloperToolsResult Warp(GuestContext context, MapId map, int warpId)
```

Warps to one of a map's warps, as the menu's "Warp to map warp" does (`SetWarpDestinationToMapWarp`, `DoWarp`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `map` | `MapId` | The map. See [`MapId`](Ids/GameIds.md#mapid). |
| `warpId` | `int` | The warp, from 0. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the field isn't idle; or `Refused` if the build
has no name for the map, or the map has no warp of that number.

### `DeveloperField.WarpTo(GuestContext, MapId, int, int)`

```csharp
public DeveloperToolsResult WarpTo(GuestContext context, MapId map, int x, int y)
```

Warps to a tile of a map, the way a warp with no warp ID places the player.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `map` | `MapId` | The map. |
| `x` | `int` | The tile's column, 0 to 32767. |
| `y` | `int` | The tile's row, 0 to 32767. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the field isn't idle; or `Refused` if the build
has no name for the map, or a coordinate is out of range. The tile isn't checked against the map's size.

### `DeveloperField.InspectFlag(GuestContext, uint)`

```csharp
public EventStateInspection InspectFlag(GuestContext context, uint id)
```

A flag as the menu's "Set flag" shows it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `id` | `uint` | The flag. |

**Returns:** the flag. See [`EventStateInspection`](#eventstateinspection).

**Warnings.** Throws `ArgumentOutOfRangeException` if `id` isn't a flag of this build, and the exceptions of
[`ExpansionFlags.Get`](Flags/FlagsAndVars.md#expansionflagsgetguestcontext-uint).

### `DeveloperField.InspectVar(GuestContext, uint)`

```csharp
public EventStateInspection InspectVar(GuestContext context, uint id)
```

A variable as the menu's "Set var" shows it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `id` | `uint` | The variable. |

**Returns:** the variable.

**Warnings.** Throws `ArgumentOutOfRangeException` if `id` isn't a variable of this build, and the exceptions of
[`ExpansionVars.Get`](Flags/FlagsAndVars.md#expansionvarsgetguestcontext-uint).

### `DeveloperField.SetFlag(GuestContext, uint, bool)`

```csharp
public DeveloperToolsResult SetFlag(GuestContext context, uint id, bool value)
```

Sets or clears a flag through the game's own rules, with
[`ExpansionFlags`](Flags/FlagsAndVars.md#expansionflags).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `id` | `uint` | The flag. |
| `value` | `bool` | `true` to set it, `false` to clear it. |

**Returns:** `Done`, or `SessionEnded` or `ToolDisabled`.

**Warnings.** Throws the exceptions of [`ExpansionFlags.Set`](Flags/FlagsAndVars.md#expansionflagssetguestcontext-uint)
and `Clear`.

### `DeveloperField.SetVar(GuestContext, uint, uint)`

```csharp
public DeveloperToolsResult SetVar(GuestContext context, uint id, uint value)
```

Sets a variable through the game's own rules, with [`ExpansionVars`](Flags/FlagsAndVars.md#expansionvars).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `id` | `uint` | The variable. |
| `value` | `uint` | The new value. |

**Returns:** `Done`, or `SessionEnded` or `ToolDisabled`.

**Warnings.** Throws the exceptions of
[`ExpansionVars.Set`](Flags/FlagsAndVars.md#expansionvarssetguestcontext-uint-uint).

### `DeveloperField.GiveItem(GuestContext, int, int)`

```csharp
public DeveloperToolsResult GiveItem(GuestContext context, int item, int count)
```

Puts items in the bag, as "Give item XYZ" does (`AddBagItem`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `item` | `int` | The item, 1 to `ITEMS_COUNT` − 1. |
| `count` | `int` | How many, 1 to 999. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; or `Refused` for an item or count out of range, or when the bag
has no room.

### `DeveloperField.GivePokemon(GuestContext, PokemonCreation)`

```csharp
public GiveResult GivePokemon(GuestContext context, PokemonCreation creation)
```

Gives a Pokémon made by the game's own factory, as "Pokémon (Complex)" does, through
[`GamePokemonFactory.Give`](PokemonFactory.md#gamepokemonfactorygiveguestcontext-pokemoncreation-bool).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `creation` | `PokemonCreation` | What to make. See [`PokemonCreation`](PokemonFactory.md#pokemoncreation). |

**Returns:** where it went. See [`GiveResult`](PokemonFactory.md#giveresult).

**Warnings.** Throws `InvalidOperationException` if the session has ended or doesn't enable `FieldMenu`, instead of
returning a status. Throws the exceptions of `GamePokemonFactory.Give` too.

### `DeveloperField.GiveEgg(GuestContext, uint)`

```csharp
public GiveResult GiveEgg(GuestContext context, uint species)
```

Gives an egg of a species, as "Give Egg" does, through the factory's `GiveEgg`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `species` | `uint` | The species to hatch. |

**Returns:** where it went.

**Warnings.** The same as [`GivePokemon`](#developerfieldgivepokemonguestcontext-pokemoncreation), with the exceptions
of [`GamePokemonFactory.GiveEgg`](PokemonFactory.md#gamepokemonfactorygiveeggguestcontext-uint-bool-bool).

### `DeveloperField.GiveDaycareEgg(GuestContext)`

```csharp
public DeveloperToolsResult GiveDaycareEgg(GuestContext context)
```

Makes the daycare's egg ready to collect, as "Daycare Egg" does (`TriggerPendingDaycareEgg`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; or `Refused` when the daycare holds fewer than two Pokémon, or
they aren't compatible.

### `DeveloperField.InspectTrainer(GuestContext, int)`

```csharp
public TrainerInspection InspectTrainer(GuestContext context, int trainerId)
```

A trainer as the menu's trainer page shows it, with whether the player has beaten it (`HasTrainerBeenFought`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `trainerId` | `int` | The trainer. |

**Returns:** the trainer. See [`TrainerInspection`](#trainerinspection).

**Warnings.** Throws `InvalidOperationException` if the session has ended or doesn't enable `FieldMenu`. Throws what
`game.Trainers[trainerId]` throws for a trainer the build doesn't have.

### `DeveloperField.SampleSpecies(GuestContext, RandomRuleset, int)`

```csharp
public IReadOnlyList<RandomResult> SampleSpecies(GuestContext context, RandomRuleset ruleset, int count = 27)
```

Draws species from a ruleset, as "Test Species Randomizer" lists 27. Each draw uses the game's random numbers, so it
moves the game's generator on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `ruleset` | `RandomRuleset` | The rules. See [`RandomRuleset`](RandomGeneration.md#randomruleset). |
| `count` | `int` | How many to draw, 1 to 1000. |

**Returns:** one [`RandomResult`](RandomGeneration.md#randomresult) per draw.

**Default:** `count` is 27.

**Warnings.** Throws `InvalidOperationException` if the session has ended or doesn't enable `FieldMenu`, and
`ArgumentOutOfRangeException` for a `count` out of range. Throws what
[`GameRandomGeneration.GenerateSpecies`](RandomGeneration.md#gamerandomgenerationgeneratespeciesguestcontext-randomruleset-uint-uint)
throws.

### `DeveloperField.SampleItems(GuestContext, RandomRuleset, int)`

```csharp
public IReadOnlyList<RandomResult> SampleItems(GuestContext context, RandomRuleset ruleset, int count = 27)
```

Draws items from a ruleset, as "Test Item Randomizer" does. Like
[`SampleSpecies`](#developerfieldsamplespeciesguestcontext-randomruleset-int), it moves the game's generator on.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `ruleset` | `RandomRuleset` | The rules. |
| `count` | `int` | How many to draw, 1 to 1000. |

**Returns:** one result per draw.

**Default:** `count` is 27.

**Warnings.** The same as `SampleSpecies`, with what the item generator throws.

### `DeveloperField.SetTimeOfDay(GuestContext, DebugTimeOfDay)`

```csharp
public DeveloperToolsResult SetTimeOfDay(GuestContext context, DebugTimeOfDay time)
```

Moves the clock forward to the start of a time of day, then reloads the map where the player stands, as "Set time of
day" does.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `time` | `DebugTimeOfDay` | The time of day. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the field isn't idle; `ClockInactive` if the
in-game clock isn't running; or `Refused` if the clock refused the change.

**Warnings.** Throws `ArgumentOutOfRangeException` for a `time` that isn't a `DebugTimeOfDay`.

### `DeveloperField.SetWeekday(GuestContext, int)`

```csharp
public DeveloperToolsResult SetWeekday(GuestContext context, int weekday)
```

Moves the clock forward to a weekday, then reloads the map, as "Set weekday" does. The clock moves forward by whole
days, so the time of day stays the same.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `weekday` | `int` | `WEEKDAY_SUN` (0) to `WEEKDAY_SAT` (6). |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the field isn't idle; `ClockInactive`; or
`Refused` for a weekday out of range, or when the clock refused the change.

### `DeveloperField.RedoDailyEvents(GuestContext)`

```csharp
public DeveloperToolsResult RedoDailyEvents(GuestContext context)
```

Runs the game's daily events again (`DoDailyEvents(1)`), then reloads the map, as "Redo daily events" does.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; or `WrongState` if the field isn't idle.

## `DeveloperSession`

```csharp
public sealed class DeveloperSession
```

One development session: the developer screens it switches on, and the actions it may run. There's one session at a
time, across every mod, and the mod that began it owns it. After [`End`](#developersessionend), requests return
`SessionEnded`.

### `DeveloperSession.Owner`

```csharp
public string Owner { get; }
```

The ID of the mod that began the session.

Read-only.

### `DeveloperSession.Tools`

```csharp
public DeveloperTool Tools { get; }
```

The developer screens this session switches on. A screen's own input opens it only when it's in this set and the
build's own debug setting for it is on too. Those settings (`DEBUG_OVERWORLD_MENU`, `DEBUG_BATTLE_MENU`,
`DEBUG_POKEMON_SPRITE_VISUALIZER` and quickstart's) are on unless the build was made as a release build.

Read-only.

### `DeveloperSession.Quickstart`

```csharp
public QuickstartDefinition? Quickstart { get; }
```

How a quickstart game begins, or `null` to leave quickstart's own setup alone. It takes effect only when
[`Tools`](#developersessiontools) includes `Quickstart`.

Read-only.

### `DeveloperSession.IsActive`

```csharp
public bool IsActive { get; }
```

Whether the session is still running. It's `false` from the moment [`End`](#developersessionend) is called.

Read-only.

### `DeveloperSession.Field`

```csharp
public DeveloperField Field { get; }
```

The field debug menu and its actions. See [`DeveloperField`](#developerfield).

Read-only.

### `DeveloperSession.Battle`

```csharp
public BattleDebug Battle { get; }
```

The battle debug menu. See [`BattleDebug`](#battledebug).

Read-only.

### `DeveloperSession.Visualizer`

```csharp
public SpriteVisualizer Visualizer { get; }
```

The Pokémon sprite visualizer. See [`SpriteVisualizer`](#spritevisualizer).

Read-only.

### `DeveloperSession.End()`

```csharp
public void End()
```

Ends the session. Every screen's input stops opening it, and later requests return `SessionEnded`. A screen that's
already open stays open until the player closes it. Another mod can then begin a session.

### `DeveloperSession.StartQuickstart(GuestContext)`

```csharp
public DeveloperToolsResult StartQuickstart(GuestContext context)
```

Starts a quickstart game from the title screen once it waits for input, as SELECT does there.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; or `WrongState` if the title screen isn't waiting for input, a
fade is running, or the build has no quickstart.

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one.

### `DeveloperSession.IsQuickstartGame(GuestContext)`

```csharp
public bool IsQuickstartGame(GuestContext context)
```

Whether the running game began as a quickstart game. It answers after the session has ended too.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` for a game started by quickstart.

**Warnings.** The same exceptions as [`StartQuickstart`](#developersessionstartquickstartguestcontext).

## `DeveloperTool`

```csharp
public enum DeveloperTool
```

The developer screens a session can switch on. It's a set of flags (`[Flags]`). Each screen is also opened by its own
input once switched on.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | No screens. |
| `FieldMenu` | 1 | The field debug menu: R+START in the field (`Debug_ShowMainMenu`). |
| `BattleMenu` | 2 | The battle debug menu: SELECT while choosing an action (`CB2_BattleDebugMenu`). |
| `SpriteVisualizer` | 4 | The Pokémon sprite visualizer: SELECT in the summary screen (`CB2_Pokemon_Sprite_Visualizer`). |
| `Quickstart` | 8 | Quickstart: SELECT on the title screen. |
| `QuickstartHud` | 16 | The quickstart sprite on the title screen. |
| `All` | 31 | Every screen above. |

## `DeveloperToolsResult`

```csharp
public sealed record DeveloperToolsResult
```

What a developer request did, and why when it didn't.

### `DeveloperToolsResult(DeveloperToolsStatus, string?)`

```csharp
public DeveloperToolsResult(DeveloperToolsStatus Status, string? Detail = null)
```

Describes a result. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Status` | `DeveloperToolsStatus` | What happened. |
| `Detail` | `string?` | Why, in words, or `null`. |

**Default:** `Detail` is `null`.

### `DeveloperToolsResult.Status`

```csharp
public DeveloperToolsStatus Status { get; init; }
```

What happened. See [`DeveloperToolsStatus`](#developertoolsstatus).

Set when the object is created (`init`), read-only after that.

### `DeveloperToolsResult.Detail`

```csharp
public string? Detail { get; init; }
```

Why the request didn't go through, in words for a log, such as `The field is not idle.`. It's `null` for `Done`,
`SessionEnded` and `ClockInactive`.

Set when the object is created (`init`), read-only after that.

### `DeveloperToolsResult.Succeeded`

```csharp
public bool Succeeded { get; }
```

Whether the game did what was asked: [`Status`](#developertoolsresultstatus) is `Done`.

Read-only.

## `DeveloperToolsStatus`

```csharp
public enum DeveloperToolsStatus
```

Why a developer request did what it did.

| Value | Number | Meaning |
|---|---|---|
| `Done` | 0 | The game did it. |
| `SessionEnded` | 1 | The session has ended. |
| `ToolDisabled` | 2 | The session doesn't switch on the screen the request needs. |
| `WrongState` | 3 | The game isn't at the moment the request needs, such as an idle field, the waiting title screen, or an open battle debug menu. |
| `Refused` | 4 | A value outside the build's range, or one the game refuses, such as a full bag or no daycare parents. |
| `ClockInactive` | 5 | The in-game clock isn't running, so the time can't change. |

## `EventStateInspection`

```csharp
public sealed record EventStateInspection
```

A flag or variable as the field debug menu shows it, as
[`DeveloperField.InspectFlag`](#developerfieldinspectflagguestcontext-uint) and `InspectVar` return it.

### `EventStateInspection(uint, string?, FlagVarKind, bool, uint)`

```csharp
public EventStateInspection(uint Id, string? Name, FlagVarKind Kind, bool Saved, uint Value)
```

Describes a flag or variable. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Id` | `uint` | Its ID. |
| `Name` | `string?` | Its constant's name, or `null`. |
| `Kind` | `FlagVarKind` | Which region of IDs it's in. |
| `Saved` | `bool` | Whether it's kept in the save. |
| `Value` | `uint` | Its value. |

### `EventStateInspection.Id`

```csharp
public uint Id { get; init; }
```

The flag's or variable's ID.

Set when the object is created (`init`), read-only after that.

### `EventStateInspection.Name`

```csharp
public string? Name { get; init; }
```

The build's constant for the ID, such as `FLAG_SYS_POKEMON_GET`, or `null` if it has none.

Set when the object is created (`init`), read-only after that.

### `EventStateInspection.Kind`

```csharp
public FlagVarKind Kind { get; init; }
```

Which region of IDs it's in. See [`FlagVarKind`](Flags/FlagsAndVars.md#flagvarkind).

Set when the object is created (`init`), read-only after that.

### `EventStateInspection.Saved`

```csharp
public bool Saved { get; init; }
```

Whether the flag or variable is kept in the save.

Set when the object is created (`init`), read-only after that.

### `EventStateInspection.Value`

```csharp
public uint Value { get; init; }
```

The value: 1 or 0 for a flag, the variable's value for a variable.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.DeveloperTools`

```csharp
public GameDeveloperTools DeveloperTools { get; }
```

Expansion's developer screens and actions. See [`GameDeveloperTools`](#gamedevelopertools).

Read-only.

**Warnings.** Getting it checks [`GameDeveloperTools.Requirements`](#gamedevelopertoolsrequirements), until a check
passes, and throws `InvalidOperationException` naming whatever the build lacks. It throws `NotSupportedException` if
the build's developer tools aren't version 1.

## `GameDeveloperTools`

```csharp
public sealed class GameDeveloperTools
```

Expansion's developer screens and actions, for development sessions only.

Nothing opens in ordinary play. The screens' own inputs (R+START in the field, SELECT in battle, in the summary screen
and on the title screen) do nothing until a [`DeveloperSession`](#developersession) switches them on: by default, the
build switches none on. The field actions run the game's own operations, the ones the debug menu runs. Battle edits
and outcomes apply only while the battle debug menu is open, when the menu itself makes its edits.

**Example:**

```csharp
// While the mod loads: the field debug menu and quickstart, starting in Oldale Town with a level 5 Mudkip
var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu | DeveloperTool.Quickstart, new QuickstartDefinition
{
    PlayerName = "DEV",
    Map = game.Ids.Maps["MAP_OLDALE_TOWN"],
    X = 10,
    Y = 10,
    Party = [new PokemonCreation { Species = (uint)game.Ids.Species["SPECIES_MUDKIP"], Level = 5 }],
});
```

### `GameDeveloperTools.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the developer tools need from the build: the native functions that this page names, such as
`ADMG_GetDeveloperTools`, `ADMG_RequestBattleDebugMenu` and `ADMG_OpenSpriteVisualizer`, and the constants
`ADMG_DEVELOPER_TOOLS_VERSION`, the `ADMG_DEVTOOL_*` bits, `ADMG_BATTLE_DEBUG_OPEN`, `B_OUTCOME_WON`,
`WARP_ID_NONE` and the `ADMG_VISUALIZER_*` values the sprite visualizer's query reads.

Read-only.

### `GameDeveloperTools.Current`

```csharp
public static DeveloperSession? Current { get; }
```

The running session, whichever mod owns it, or `null`.

Read-only.

### `GameDeveloperTools.BeginSession(DeveloperTool, QuickstartDefinition?)`

```csharp
public DeveloperSession BeginSession(DeveloperTool tools, QuickstartDefinition? quickstart = null)
```

Begins the one development session, owned by your mod.

It can begin before the game starts, because the title screen reads it. The first session your mod begins also
installs the SDK's hooks on `ADMG_GetDeveloperTools` and `ADMG_QuickstartPrepare`. A quickstart definition is applied inside the game's
`CB2_NewGame` of a quickstart game, after `NewGameInitData`, so it never changes an existing save or an ordinary new
game.

| Parameter | Type | Meaning |
|---|---|---|
| `tools` | `DeveloperTool` | The screens to switch on. |
| `quickstart` | `QuickstartDefinition?` | How a quickstart game begins, or `null` for quickstart's own setup. |

**Returns:** the session. See [`DeveloperSession`](#developersession).

**Default:** `quickstart` is `null`.

**Warnings.** Throws `ArgumentOutOfRangeException` for a `tools` bit that isn't a `DeveloperTool`, or a quickstart
definition [`QuickstartDefinition`](#quickstartdefinition) refuses. Throws `InvalidOperationException` if another
session is running, and `NotSupportedException` if the descriptor lacks `PARTY_SIZE`, `PLAYER_NAME_LENGTH` or an
`ADMG_DEVTOOL_*` constant it reads.

## `QuickstartDefinition`

```csharp
public sealed record QuickstartDefinition
```

How a quickstart game begins: who the player is, where the game starts, and the party. It's used only by a session
whose tools include `Quickstart`. Every property is optional.

When the game applies it, the party is given first, then the player is warped. If a party member can't be put in the
party, that throws `InvalidOperationException` inside the game's new-game setup, and the game stops, naming your mod.

### `QuickstartDefinition.Gender`

```csharp
public int? Gender { get; init; }
```

The player's gender, `MALE` (0) or `FEMALE` (1), or `null` to keep quickstart's own choice.

**Warnings.** [`BeginSession`](#gamedevelopertoolsbeginsessiondevelopertool-quickstartdefinition) throws
`ArgumentOutOfRangeException` for any other value.

Set when the object is created (`init`), read-only after that.

### `QuickstartDefinition.PlayerName`

```csharp
public string? PlayerName { get; init; }
```

The player's name, or `null` to keep quickstart's.

**Warnings.** `BeginSession` throws `ArgumentOutOfRangeException` for an empty name or one longer than
`PLAYER_NAME_LENGTH`.

Set when the object is created (`init`), read-only after that.

### `QuickstartDefinition.Map`

```csharp
public MapId? Map { get; init; }
```

The map the game starts on instead of the moving truck, or `null` to keep the truck.

**Warnings.** `BeginSession` throws `ArgumentOutOfRangeException` for a map the build has no name for.

Set when the object is created (`init`), read-only after that.

### `QuickstartDefinition.X`

```csharp
public int X { get; init; }
```

The column of the tile the player starts on in [`Map`](#quickstartdefinitionmap), 0 to 32767. It's ignored without a
`Map`.

**Default:** 0.

**Warnings.** With a `Map`, `BeginSession` throws `ArgumentOutOfRangeException` for a value out of range.

Set when the object is created (`init`), read-only after that.

### `QuickstartDefinition.Y`

```csharp
public int Y { get; init; }
```

The row of the tile the player starts on in `Map`, 0 to 32767. It's ignored without a `Map`.

**Default:** 0.

**Warnings.** With a `Map`, `BeginSession` throws `ArgumentOutOfRangeException` for a value out of range.

Set when the object is created (`init`), read-only after that.

### `QuickstartDefinition.Party`

```csharp
public IReadOnlyList<PokemonCreation> Party { get; init; }
```

The party, each made by the game's own [`GamePokemonFactory`](PokemonFactory.md#gamepokemonfactory), at most
`PARTY_SIZE` of them. Each goes into the party, never into storage.

**Default:** empty.

**Warnings.** `BeginSession` throws `ArgumentOutOfRangeException` for more than `PARTY_SIZE`.

Set when the object is created (`init`), read-only after that.

## `SpriteVisualizer`

```csharp
public sealed class SpriteVisualizer
```

The Pokémon sprite visualizer, from [`DeveloperSession.Visualizer`](#developersessionvisualizer). It opens from an
idle field as a screen of its own, and goes back to the field when the player closes it with B.

It needs the session's `SpriteVisualizer` and the build's `DEBUG_POKEMON_SPRITE_VISUALIZER`, which is off in a
release build.

### `SpriteVisualizer.Open(GuestContext, uint, bool, bool)`

```csharp
public DeveloperToolsResult Open(GuestContext context, uint species, bool shiny = false, bool female = false)
```

Opens the visualizer on a species.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The field boundary's context. |
| `species` | `uint` | The species. |
| `shiny` | `bool` | Whether to show its shiny colours. |
| `female` | `bool` | Whether to show its female look, where it has one. |

**Returns:** `Done`; `SessionEnded` or `ToolDisabled`; `WrongState` if the field isn't idle; or `Refused` if the
species is `SPECIES_NONE`, out of range or not enabled in this build, the player's controls are locked, a fade is
running, or the build has no visualizer.

**Default:** `shiny` and `female` are `false`.

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one.

### `SpriteVisualizer.Query(GuestContext)`

```csharp
public SpriteVisualizerState? Query(GuestContext context)
```

What the visualizer is showing. It answers whether or not a session is running.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** the visualizer's state, or `null` when it isn't taking input. See
[`SpriteVisualizerState`](#spritevisualizerstate).

**Warnings.** The same exceptions as [`Open`](#spritevisualizeropenguestcontext-uint-bool-bool). Throws
`NotSupportedException` if the descriptor lacks an `ADMG_VISUALIZER_*` constant it reads.

## `SpriteVisualizerState`

```csharp
public sealed record SpriteVisualizerState
```

What the sprite visualizer is showing, as [`SpriteVisualizer.Query`](#spritevisualizerqueryguestcontext) returns it.

### `SpriteVisualizerState(int, bool, bool, int, int, int, int, int, int, bool, bool, uint, int, int, int)`

```csharp
public SpriteVisualizerState(int Species, bool Shiny, bool Female, int FrontAnim, int BackAnim, int BattleEnvironment, int MoveBackground, int Submenu, int OptionRow, bool FrontAnimating, bool BackAnimating, uint IconImage, int FrontSprite, int BackSprite, int IconSprite)
```

Describes the visualizer. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Species` | `int` | The species shown. |
| `Shiny` | `bool` | Whether its shiny colours are shown. |
| `Female` | `bool` | Whether its female look is shown. |
| `FrontAnim` | `int` | The front sprite's animation. |
| `BackAnim` | `int` | The back sprite's animation. |
| `BattleEnvironment` | `int` | The battle background. |
| `MoveBackground` | `int` | The move background. |
| `Submenu` | `int` | The submenu open. |
| `OptionRow` | `int` | The cursor row in the animations and backgrounds submenu. |
| `FrontAnimating` | `bool` | Whether the front sprite is animating. |
| `BackAnimating` | `bool` | Whether the back sprite is animating. |
| `IconImage` | `uint` | The icon sprite's image data address. |
| `FrontSprite` | `int` | The front sprite's ID. |
| `BackSprite` | `int` | The back sprite's ID. |
| `IconSprite` | `int` | The icon sprite's ID. |

### `SpriteVisualizerState.Species`

```csharp
public int Species { get; init; }
```

The species shown.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.Shiny`

```csharp
public bool Shiny { get; init; }
```

Whether the species' shiny colours are shown.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.Female`

```csharp
public bool Female { get; init; }
```

Whether the species' female look is shown.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.FrontAnim`

```csharp
public int FrontAnim { get; init; }
```

The animation chosen for the front sprite.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.BackAnim`

```csharp
public int BackAnim { get; init; }
```

The animation chosen for the back sprite.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.BattleEnvironment`

```csharp
public int BattleEnvironment { get; init; }
```

The battle background shown behind the sprites.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.MoveBackground`

```csharp
public int MoveBackground { get; init; }
```

The move background shown.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.Submenu`

```csharp
public int Submenu { get; init; }
```

Which of the visualizer's submenus is open.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.OptionRow`

```csharp
public int OptionRow { get; init; }
```

The cursor's row in the animations and backgrounds submenu.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.FrontAnimating`

```csharp
public bool FrontAnimating { get; init; }
```

Whether the front sprite is playing an animation now.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.BackAnimating`

```csharp
public bool BackAnimating { get; init; }
```

Whether the back sprite is playing an animation now.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.IconImage`

```csharp
public uint IconImage { get; init; }
```

The address of the icon sprite's image data.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.FrontSprite`

```csharp
public int FrontSprite { get; init; }
```

The front sprite's ID in `gSprites`.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.BackSprite`

```csharp
public int BackSprite { get; init; }
```

The back sprite's ID in `gSprites`.

Set when the object is created (`init`), read-only after that.

### `SpriteVisualizerState.IconSprite`

```csharp
public int IconSprite { get; init; }
```

The icon sprite's ID in `gSprites`.

Set when the object is created (`init`), read-only after that.

## `TrainerInspection`

```csharp
public sealed record TrainerInspection
```

A trainer as the debug menu's trainer page shows it, as
[`DeveloperField.InspectTrainer`](#developerfieldinspecttrainerguestcontext-int) returns it.

### `TrainerInspection(int, string?, string, int, bool, bool, IReadOnlyList<(int Species, int Level, int HeldItem)>)`

```csharp
public TrainerInspection(int Id, string? ConstantName, string Name, int TrainerClass, bool Defeated, bool DoubleBattle, IReadOnlyList<(int Species, int Level, int HeldItem)> Party)
```

Describes a trainer. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Id` | `int` | The trainer's ID. |
| `ConstantName` | `string?` | Its `TRAINER_*` constant, or `null`. |
| `Name` | `string` | Its name. |
| `TrainerClass` | `int` | Its trainer class. |
| `Defeated` | `bool` | Whether the player has beaten it. |
| `DoubleBattle` | `bool` | Whether it battles in doubles. |
| `Party` | `IReadOnlyList<(int Species, int Level, int HeldItem)>` | Its party. |

### `TrainerInspection.Id`

```csharp
public int Id { get; init; }
```

The trainer's ID.

Set when the object is created (`init`), read-only after that.

### `TrainerInspection.ConstantName`

```csharp
public string? ConstantName { get; init; }
```

The trainer's `TRAINER_*` constant, or `null` if the build has none for it.

Set when the object is created (`init`), read-only after that.

### `TrainerInspection.Name`

```csharp
public string Name { get; init; }
```

The trainer's name, as the game shows it.

Set when the object is created (`init`), read-only after that.

### `TrainerInspection.TrainerClass`

```csharp
public int TrainerClass { get; init; }
```

The trainer's class, a `TRAINER_CLASS_*` value.

Set when the object is created (`init`), read-only after that.

### `TrainerInspection.Defeated`

```csharp
public bool Defeated { get; init; }
```

Whether the player has beaten the trainer (`HasTrainerBeenFought`).

Set when the object is created (`init`), read-only after that.

### `TrainerInspection.DoubleBattle`

```csharp
public bool DoubleBattle { get; init; }
```

Whether the trainer battles in doubles: its battle type isn't singles.

Set when the object is created (`init`), read-only after that.

### `TrainerInspection.Party`

```csharp
public IReadOnlyList<(int Species, int Level, int HeldItem)> Party { get; init; }
```

The trainer's party, in order: each member's species, level and held item.

Set when the object is created (`init`), read-only after that.
