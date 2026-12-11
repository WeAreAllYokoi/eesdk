# ExpansionGame.Maps.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Maps.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod gets the game's maps.

### `ExpansionGame.Maps`

```csharp
public GameMaps Maps { get; }
```

The game's maps. It lists every map with its header and layout facts, teleports the player through the game's own
warp, and takes maps, tilesets, object-event graphics, region map sections and heal locations as mod content. See
[`GameMaps`](Maps/GameMaps.md#gamemaps).

Getting it checks nothing; each part checks what it needs when you use it.

Read-only.
