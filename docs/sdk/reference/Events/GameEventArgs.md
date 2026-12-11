# GameEventArgs.cs

Source: `src/EmeraldExpansion.Sdk/Events/GameEventArgs.cs`. Namespace: `EmeraldExpansion.Sdk`.

What an event handler from [`GameEvents`](GameEvents.md#gameevents) receives.

## `BattleInfo`

```csharp
public sealed record BattleInfo
```

Where and what kind of battle the game is in. See [`GameEvents.CurrentBattle`](GameEvents.md#gameeventscurrentbattleguestcontext).

### `BattleInfo.RegionMapSectionId`

```csharp
public int RegionMapSectionId { get; }
```

The region map section the battle happens in (`gMapHeader.regionMapSectionId`, a `MAPSEC_` ID).

Read-only.

### `BattleInfo.Kind`

```csharp
public BattleKind Kind { get; }
```

The kind of battle, from `gBattleTypeFlags`.

Read-only.

### `BattleInfo.WildSource`

```csharp
public WildBattleSource WildSource { get; }
```

How a wild battle was started, from the `BattleSetup_Start*` function that queued it. Always
[`WildBattleSource.NotWild`](#wildbattlesource) when [`Kind`](#battleinfokind) isn't `BattleKind.Wild`.

Read-only.

### `BattleInfo.TypeFlags`

```csharp
public uint TypeFlags { get; }
```

The raw `gBattleTypeFlags` bitmask at the battle's commit point. Resolve the build's `BATTLE_TYPE_*` bits through
[`SdkLayout.Constant`](../Layout/SdkLayout.md#sdklayoutconstantstring) to distinguish Frontier, Trainer Hill, Secret Base,
Safari and other battle modes.

Read-only.

## `BattleKind`

```csharp
public enum BattleKind
```

The kind of battle, from `gBattleTypeFlags`. See [`BattleInfo`](#battleinfo).

| Value | Number | Meaning |
|---|---|---|
| `Unknown` | 0 | A battle whose kind the running build's flags do not let the SDK tell apart. |
| `Wild` | 1 | A wild battle (`BATTLE_TYPE_LINK` and `BATTLE_TYPE_TRAINER` both clear). |
| `Trainer` | 2 | A trainer battle (`BATTLE_TYPE_TRAINER` set, `BATTLE_TYPE_LINK` clear). |
| `Link` | 3 | A link battle (`BATTLE_TYPE_LINK` set). |

## `WildBattleSource`

```csharp
public enum WildBattleSource
```

How a wild battle was started, from the `BattleSetup_Start*` entry point that queued it. See
[`BattleInfo`](#battleinfo).

| Value | Number | Meaning |
|---|---|---|
| `NotWild` | 0 | Not a wild battle (`Kind` isn't `BattleKind.Wild`). |
| `Encounter` | 1 | A wild encounter (grass, water, fishing, rock smash), set up through `BattleSetup_StartWildBattle` or `BattleSetup_StartDoubleWildBattle`. |
| `Scripted` | 2 | A scripted or static wild battle, set up through `BattleSetup_StartScriptedWildBattle`, `BattleSetup_StartScriptedDoubleWildBattle`, `BattleSetup_StartLegendaryBattle`, `BattleSetup_StartLatiBattle`, `StartGroudonKyogreBattle`, `StartRegiBattle` or `StartMarowakBattle`. |
| `Roamer` | 3 | A roaming Pokémon battle, set up through `BattleSetup_StartRoamerBattle`. |
| `Unknown` | 4 | A wild battle not started by any of those entry points (Battle Pike, catch tutorials, debug battles, or a mod's own), or on a build that lacks them. |

## `FlagChangedContext`

```csharp
public sealed class FlagChangedContext : GameEventContext
```

A flag that one of the game's accessors changed. See [`GameEvents.FlagChanged`](GameEvents.md#gameeventsflagchanged).

### `FlagChangedContext.Function`

```csharp
public string Function { get; }
```

The accessor that changed the flag: `FlagSet`, `FlagClear` or `FlagToggle`.

Read-only.

### `FlagChangedContext.Id`

```csharp
public uint Id { get; }
```

The flag's ID, all 32 bits of it. On build 46, an added trainer's defeat flag is `0x10000` or more
([`FlagVarKind.SavedExtended`](../Flags/FlagsAndVars.md#flagvarkind)).

Read-only.

### `FlagChangedContext.Name`

```csharp
public string? Name { get; }
```

The flag's `FLAG_` name, or `null` if the build has none for it. An added trainer's defeat flag has none.

Read-only.

### `FlagChangedContext.OldValue`

```csharp
public bool OldValue { get; }
```

The flag's value before the call.

Read-only.

### `FlagChangedContext.NewValue`

```csharp
public bool NewValue { get; }
```

The flag's value now.

Read-only.

## `GameEventContext`

```csharp
public class GameEventContext
```

What every event handler gets: the game, and the registers of the game function the event was raised from. Like the
`GuestContext` it carries, it's valid only while your handler runs. Don't keep it.

### `GameEventContext.Game`

```csharp
public ExpansionGame Game { get; }
```

The game, as the mod that subscribed sees it.

Read-only.

### `GameEventContext.Guest`

```csharp
public GuestContext Guest { get; }
```

The game's registers inside the function the event was raised from. Pass it to `GameFunctions.Call`,
[`ExpansionFlags.Get`](../Flags/FlagsAndVars.md#expansionflagsgetguestcontext-uint) and the like. Leave the registers
themselves alone.

Read-only.

**Example:**

```csharp
game.Events.MapEntered += e =>
{
    if (!game.Flags.Get(e.Guest, myFlag)) game.Flags.Set(e.Guest, myFlag);
};
```

## `MapEnteredContext`

```csharp
public sealed class MapEnteredContext : GameEventContext
```

The map the player is entering. See [`GameEvents.MapEntered`](GameEvents.md#gameeventsmapentered).

### `MapEnteredContext.Map`

```csharp
public MapId Map { get; }
```

The map, as `gSaveBlock1Ptr->location` holds it. On build 46 that's its `mapId`, and a map added at run time has no
group or number (`MapId.IsAdded`). On a build before 37, it's the map's group and number.

Read-only.

### `MapEnteredContext.MapName`

```csharp
public string? MapName { get; }
```

The map's `MAP_` name, or `null` for a map the build has no name for, such as one added at run time.

Read-only.

## `MonCreatedContext`

```csharp
public sealed class MonCreatedContext : GameEventContext
```

A Pokémon that `CreateBoxMon` has just built. See [`GameEvents.MonCreated`](GameEvents.md#gameeventsmoncreated).

### `MonCreatedContext.BoxMonAddress`

```csharp
public uint BoxMonAddress { get; }
```

Where the game built the `struct BoxPokemon`, from `CreateBoxMon`'s first argument. It's often the start of a
`struct Pokemon` in the party, but it can be a local on the game's stack that the caller copies somewhere afterwards.
So read it in the handler, not later.

Read-only.

### `MonCreatedContext.Species`

```csharp
public int Species { get; }
```

The species the game asked for, as in `game.Ids.Species`.

Read-only.

### `MonCreatedContext.Level`

```csharp
public int Level { get; }
```

The level the game asked for, which sets the Pokémon's experience.

Read-only.

### `MonCreatedContext.Personality`

```csharp
public uint Personality { get; }
```

The personality value it was given.

Read-only.

## `PokemonFaintedContext`

```csharp
public sealed class PokemonFaintedContext : GameEventContext
```

A player-party Pokémon whose HP reached 0 during a battle. See [`GameEvents.PokemonFainted`](GameEvents.md#gameeventspokemonfainted).

### `PokemonFaintedContext.Slot`

```csharp
public int Slot { get; }
```

The party slot (0-5) that held the Pokémon when its HP reached 0.

Read-only.

### `PokemonFaintedContext.Personality`

```csharp
public uint Personality { get; }
```

The Pokémon's 32-bit personality value.

Read-only.

### `PokemonFaintedContext.OriginalTrainerId`

```csharp
public uint OriginalTrainerId { get; }
```

The original trainer's full 32-bit ID; the ID No. the game shows is the low 16 bits.

Read-only.

### `PokemonFaintedContext.Species`

```csharp
public int Species { get; }
```

The Pokémon's species ID, as in `game.Ids.Species`.

Read-only.

### `PokemonFaintedContext.Battle`

```csharp
public BattleInfo? Battle { get; }
```

The battle in which the Pokémon fainted (the same [`BattleInfo`](#battleinfo) returned by
[`GameEvents.CurrentBattle`](GameEvents.md#gameeventscurrentbattleguestcontext)), or `null` if the battle started before
[`GameEvents.PokemonFainted`](GameEvents.md#gameeventspokemonfainted) or battle tracking was installed.

Read-only.

## `VarChangedContext`

```csharp
public sealed class VarChangedContext : GameEventContext
```

A var that `VarSet` changed. See [`GameEvents.VarChanged`](GameEvents.md#gameeventsvarchanged).

### `VarChangedContext.Id`

```csharp
public uint Id { get; }
```

The var's ID. Var IDs are 16 bits in the game (`VarSet(u16, u32)` on build 46); the SDK keeps every ID as a `uint`.

Read-only.

### `VarChangedContext.Name`

```csharp
public string? Name { get; }
```

The var's `VAR_` name, or `null` if the build has none for it.

Read-only.

### `VarChangedContext.OldValue`

```csharp
public uint OldValue { get; }
```

The var's value before the call. Values are 32 bits on a registry-capable build.

Read-only.

### `VarChangedContext.NewValue`

```csharp
public uint NewValue { get; }
```

The var's value now.

Read-only.
