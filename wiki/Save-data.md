Build 46 doesn't save to a cartridge's flash. It saves through a native boundary: when the game saves, the regions of
its state it hands over, every mod's own data, and the platform's records go into one file, `progress.admgsave`, written
in one step. Either the whole save is the new one, or it's the old one. A mod's data therefore always describes the same
moment as the game beside it.

This page is about what your mod can keep in that file, and what happens to it when the save is loaded later, perhaps
by another version of the game, or without your mod. For the list of changes that break a save, see
[versions](Versions#what-breaks-saves).

## Where a mod's data can live

| What | Where it's kept | How it's matched when the save loads |
|---|---|---|
| Your mod's own blocks of bytes, through [`game.SaveData`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.SaveData.md#expansiongamesavedata) | A section of its own, `mods/your-mod-id/name` | By your mod's ID and the block's name |
| Content your mod adds: species, moves, items and the rest | The game's tables hold the rows; the save records which ID each content key was given | By content key, so the same key always gets the same ID |
| Flags and vars your mod [reserves](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md#flagvarstorereserveuint) | The game's own flags and vars | By number only |
| The slots of [feature bindings](Feature-bindings) | The platform's feature-state section, `platform/feature-state` | By the binding's name |

For anything private to your mod, [`ModSaveData`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModSaveData.md) is the place. It has no schema,
belongs only to your mod, and is never seen by the game. A reserved flag or var is for state the game's own scripts must
read, and lives in the game's save space: build 46 sets none of that space aside for mods, so a free flag holds your data
only as long as nothing else writes it.

The runtime also has a store for typed state scripts can see, `ModStateStore`. The Emerald Expansion host saves it with
the game, in one section (`platform/mod-state`), and reads it back when the game loads its save. A new game or an erased
save starts it from the declared defaults. A value whose key no loaded mod declares keeps its saved value, so a mod that
is off for a while gets its state back. Build 46's scripts have no command that reaches the store.

## When your data is written

A block you set is visible to your mod at once, but it reaches the disk only when the game saves. If the player quits,
or loads the save again, without saving, your changes are dropped along with the game's own unsaved progress. That's the
point: a mod's data and the game's state never disagree about what happened.

[`Mod.SaveWritten`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modsavewritten) tells you when a save is on disk.

## How a save is matched when it loads

When the game starts, the host opens the save, and decides what it can use:

- **A damaged save** is passed over for its backup, the save before it, which every write keeps. The damaged copy is
  moved aside at the next save, not thrown away. A save whose last write was interrupted never loads; the save before it
  does.
- **A save of another game** is refused. Nothing is overwritten.
- **A save written by another version of the same game** loads. Each save carries the layout of the state that wrote it,
  field by field, so a later version reads it by field name, not by memory offset. A field the saved version didn't have
  starts at zero. A field the reading version doesn't have is kept in the save, untouched, so a version that has it gets
  it back.
- **Added content** keeps its IDs. Every key the save knows keeps the ID it had; new keys get the next free IDs. A key
  whose mod isn't loaded keeps its ID too: the ID shows a harmless placeholder row and is never given to anything else,
  so if the mod comes back, its content comes back where it was.
- **A mod's own data** stays in the save when the mod isn't loaded, and comes back when it is.
- **Reserved flags and vars** are matched by number alone. Nothing records which mod used which flag, so a mod that
  changes the ID it keeps something in reads another flag's value from an older save.

In practice, what survives everything is what's matched by name or key: your mod's own blocks and its added content.
What's matched by number, your reserved flags and vars, is only as stable as the numbers you choose.

## Server mods

On an ADMG-101 game server, many players' games run in one process, and each mod is loaded once for all of them.
Keep player data in `ModStateStore` or in [`game.SaveData`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.SaveData.md#expansiongamesavedata)
(`ModSaveData`): both are kept for each player separately. Read `game.SaveData` each time you need it rather than
keeping the object it returns, since that object belongs to one player. Never keep player data in a static field or in a
field of your mod's own object, because the whole server shares those. The SDK's own features already keep each player's
requests and state apart.

[`Mod.Quitting`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modquitting) runs each time one player's game stops, as they leave,
while the other players' games go on, so a mod must not treat it as the end of the process.

A game server keeps every player's save in its own store, not in files, so the save's
[`Path`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ModSaveFileEventArgs.md#modsavefileeventargspath) names the player's character there
rather than a file. Keep what your mod saves in `game.SaveData`, never in files beside the save.
