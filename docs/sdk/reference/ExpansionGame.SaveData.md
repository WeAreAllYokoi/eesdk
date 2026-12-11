# ExpansionGame.SaveData.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.SaveData.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod keeps its own data in the game's save. [Mod save data](https://github.com/WeAreAllYokoi/eesdk/wiki/Save-data) explains how it
commits and what keeps a save compatible.

### `ExpansionGame.SaveData`

```csharp
public IModSaveData SaveData { get; }
```

Your mod's own data in the game's native save: named blocks of bytes. See [`ModSaveData`](platform/IModSaveData.md).
They commit with the game's next save, in the
same file and in the same step, so they always describe the same moment as the game state saved beside them. A change
that no save follows is dropped when the game loads its save, as the game's own progress is.

It needs a registry-capable build, which saves natively rather than to cartridge flash.

Read-only.

**Warnings.** Throws `NotSupportedException` if the game saves to cartridge flash, not to a native save.

**Example:**

```csharp
var data = game.SaveData;
int visits = data.Get("visits") is { } bytes ? BitConverter.ToInt32(bytes) : 0;
data.Set("visits", BitConverter.GetBytes(visits + 1));
```
