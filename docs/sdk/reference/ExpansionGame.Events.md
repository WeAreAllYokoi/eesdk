# ExpansionGame.Events.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Events.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod gets the game's events and link play.

### `ExpansionGame.Events`

```csharp
public GameEvents Events { get; }
```

Moments of the game your mod can listen for: starting a new game, continuing, the save being read and written,
entering a map, battles starting and ending, Pokémon being created, and flags and vars changing. See
[`GameEvents`](Events/GameEvents.md#gameevents).

Each event hooks the game only once your mod first subscribes to it, and the hook belongs to your mod. Getting
`Events` itself checks nothing.

Read-only.

### `ExpansionGame.Link`

```csharp
public ExpansionLink Link { get; }
```

Link play: the host's link session and a way to end it, and the moments the game's link trades and battles complete
or fail. See [`ExpansionLink`](Link.md#expansionlink).

Getting it never throws. Subscribing to `TradeCompleted`, `BattleEnded` or `LinkError` checks
[`Capabilities.Link`](Capabilities.md#capabilitieslink); `SessionChanged` checks nothing.

Read-only.
