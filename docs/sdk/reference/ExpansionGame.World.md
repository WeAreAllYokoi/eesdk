# ExpansionGame.World.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.World.cs`. Namespace: `EmeraldExpansion.Sdk`.

The live state of the running game: where the player is, the loaded map, the object events, the parties, the save
blocks and following Pokémon. The types are under [`World/`](World/ObjectEvents.md#objecteventtable).

This state is read straight from game memory, without calling the game, so you can read it from any thread. On the
game thread, in a hook or field boundary work, the values you read together are from the same moment. Elsewhere, the
game may change them between two reads.

The members check a capability when you get them: [`Party`](#expansiongameparty) and
[`EnemyParty`](#expansiongameenemyparty) check [`Capabilities.Party`](Capabilities.md#capabilitiesparty),
[`State`](#expansiongamestate) checks both that and [`Capabilities.World`](Capabilities.md#capabilitiesworld), and the
others, except [`Followers`](#expansiongamefollowers), check `Capabilities.World`. A failed check throws
`InvalidOperationException` if the build lacks a requirement, and `NotSupportedException` if it has no API descriptor.
Once a check passes, it isn't repeated; until then, each get checks again.

### `ExpansionGame.SaveBlocks`

```csharp
public SaveBlocks SaveBlocks { get; }
```

Where the game keeps its save blocks right now. Every read follows the game's pointers again. See
[`SaveBlocks`](World/LiveMemory.md#saveblocks).

Read-only.

### `ExpansionGame.Location`

```csharp
public PlayerLocation Location { get; }
```

Where the player is now: the loaded map, and the position on it, from SaveBlock1. Each get is a new snapshot. See
[`PlayerLocation`](World/Location.md#playerlocation).

Read-only.

**Warnings.** Throws `InvalidOperationException` if the game hasn't set up its save blocks yet.

### `ExpansionGame.Main`

```csharp
public GameMain Main { get; }
```

`gMain`: the frame's callbacks, by address and name, and whether a battle is on. See [`GameMain`](World/Location.md#gamemain).

Read-only.

### `ExpansionGame.ObjectEvents`

```csharp
public ObjectEventTable ObjectEvents { get; }
```

`gObjectEvents`: the player, the people and things on the loaded maps, and followers. See
[`ObjectEventTable`](World/ObjectEvents.md#objecteventtable).

Read-only.

### `ExpansionGame.MapHeader`

```csharp
public MapHeaderInfo MapHeader { get; }
```

`gMapHeader`: the loaded map's type, music, weather and rules. See [`MapHeaderInfo`](World/MapHeader.md#mapheaderinfo).

Read-only.

### `ExpansionGame.Party`

```csharp
public Party Party { get; }
```

The player's live party, `gParties[B_TRAINER_PLAYER]`: the one the game plays with. SaveBlock1 holds only the copy
the game last saved (`CopyPartyAndObjectsToSave`). See [`Party`](World/Party.md#party).

Read-only.

### `ExpansionGame.EnemyParty`

```csharp
public Party EnemyParty { get; }
```

The opponent's party, `gParties[B_TRAINER_OPPONENT_A]`: the first opposing trainer's Pokémon in a trainer battle, the
wild Pokémon in a wild one. See [`Party`](World/Party.md#party).

Read-only.

### `ExpansionGame.State`

```csharp
public GameStateView State { get; }
```

The `ADMG101.GameState` view of the running game: money, the bag, the player's name and ID, saved flags and vars, and
the PC boxes. It reads the save blocks where they are now, and the live party. See
[`GameStateView`](platform/GameStateView.md).

Each get makes a new view, because the game moves its save blocks. Use one view only for reads close together, on the
game thread. The view is read-only: its setters throw `NotSupportedException`.

Read-only.

**Warnings.** Throws `InvalidOperationException` if the game hasn't set up SaveBlock1 or SaveBlock2 yet, and
`NotSupportedException` if the SDK has no state layout for the build. Without the PC storage set up, the view has no
boxes.

**Example:**

```csharp
var state = game.State;
mod.Log.Info($"{state.PlayerName} has {state.Money} money and {state.ItemCount(game.Ids.Items["ITEM_POTION"])} Potions.");
```

### `ExpansionGame.Followers`

```csharp
public GamePokemonFollowers Followers { get; }
```

The game's own following Pokémon, off by default. [`GamePokemonFollowers.Enable`](World/Followers.md#gamepokemonfollowersenable)
turns them on, and the game's own follow, Poké Ball, talk, surf and warp code then runs. Getting it checks nothing;
`Enable` checks what it needs.

Read-only.

### `ExpansionGame.Arrivals`

```csharp
public GameArrivals Arrivals { get; }
```

First arrivals in each map section, raised once per save when the field is idle and no arrival scene is left to run
([`GameArrivals`](World/Arrivals.md#gamearrivals)). Getting it checks nothing; subscribing to
[`GameArrivals.FirstArrival`](World/Arrivals.md#gamearrivalsfirstarrival) checks what it needs.

Read-only.

### `ExpansionGame.BattleRecords`

```csharp
public GameBattleRecords BattleRecords { get; }
```

Battle records for a game server, of the kinds it records or any battle a
[`GameBattleRecords.Request`](Battles/BattleRecords.md#gamebattlerecordsrequest) accepts
([`GameBattleRecords`](Battles/BattleRecords.md#gamebattlerecords)). Getting it checks what records need; nothing is
recorded when no server attached the battle-records service.

Read-only.
