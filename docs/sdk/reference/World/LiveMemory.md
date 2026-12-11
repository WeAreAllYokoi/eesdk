# LiveMemory.cs

Source: `src/EmeraldExpansion.Sdk/World/LiveMemory.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

Where the running game keeps its save blocks. Get it from [`ExpansionGame.SaveBlocks`](../ExpansionGame.World.md#expansiongamesaveblocks).
The file also holds the SDK's internal read-only memory view, which isn't public.

## `SaveBlocks`

```csharp
public sealed class SaveBlocks
```

Where the game keeps its save blocks right now.

The game moves SaveBlock1, SaveBlock2 and the PC storage. Its `SetSaveBlocksPointers` points each one at a random
offset inside its own block's padding. It does that when the save blocks are first set up, when a save is reloaded,
and through `MoveSaveBlocks_ResetHeap`, which runs when a battle starts and when the overworld loads a map or returns
to the field; that copies the blocks to the heap and back, so their contents move with the pointers. So each property
reads the game's pointer again when you get it. Don't keep an address for later: read the property each time.

**Example:**

```csharp
var blocks = game.SaveBlocks;
if (blocks.AreSetUp)
    mod.Log.Info($"SaveBlock1 is at 0x{blocks.SaveBlock1:X8} for now");
```

### `SaveBlocks.SaveBlock1`

```csharp
public uint SaveBlock1 { get; }
```

The address in `gSaveBlock1Ptr`: the save block with the player's map and position, the party copy, the bag, and the
flags and vars. It's 0 until the game sets its save blocks up.

Read-only.

### `SaveBlocks.SaveBlock2`

```csharp
public uint SaveBlock2 { get; }
```

The address in `gSaveBlock2Ptr`: the save block with the player's name, gender and trainer ID, the play time, the
options and the save's encryption key. It's 0 until the game sets its save blocks up.

Read-only.

### `SaveBlocks.PokemonStorage`

```csharp
public uint PokemonStorage { get; }
```

The address in `gPokemonStoragePtr`: the PC boxes. It's 0 until the game sets its save blocks up.

Read-only.

### `SaveBlocks.SaveBlock3`

```csharp
public uint SaveBlock3 { get; }
```

The address in `gSaveBlock3Ptr`: Emerald Expansion's extra save block, `struct SaveBlock3`. What it holds depends on
the build's options, such as the NPC follower, DexNav search levels and apricorn trees.

Unlike the other three, the game never moves it. `gSaveBlock3Ptr` points at a fixed block from the start, so it isn't
0 before the save blocks are set up.

Read-only.

### `SaveBlocks.AreSetUp`

```csharp
public bool AreSetUp { get; }
```

Whether the game has set up SaveBlock1, SaveBlock2 and the PC storage: whether all three pointers are non-zero.
`SaveBlock3` isn't checked.

Read-only.
