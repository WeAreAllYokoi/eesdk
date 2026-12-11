# Apricorns.cs

Source: `src/EmeraldExpansion.Sdk/Apricorns.cs`. Namespace: `EmeraldExpansion.Sdk`.

Apricorn trees that mods define: trees on maps that the player picks once a day for items. Get them from
[`ExpansionGame.Apricorns`](#expansiongameapricorns).

## `ApricornPickResult`

```csharp
public sealed record ApricornPickResult
```

What [`GameApricorns.Pick`](#gameapricornspickguestcontext-int) did.

### `ApricornPickResult(ApricornPickStatus, uint, int)`

```csharp
public ApricornPickResult(ApricornPickStatus Status, uint Item, int Count)
```

Describes a pick. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Status` | `ApricornPickStatus` | What happened. |
| `Item` | `uint` | The tree's item, or 0. |
| `Count` | `int` | How many items the pick gave, or would have given. |

### `ApricornPickResult.Status`

```csharp
public ApricornPickStatus Status { get; init; }
```

What happened. See [`ApricornPickStatus`](#apricornpickstatus).

Set when the object is created (`init`), read-only after that.

### `ApricornPickResult.Item`

```csharp
public uint Item { get; init; }
```

The tree's item as it's defined, or 0 when no tree is defined for the ID.

Set when the object is created (`init`), read-only after that.

### `ApricornPickResult.Count`

```csharp
public int Count { get; init; }
```

How many items the pick gave, or, when the bag was full, would have given. That's the yield the tree last showed the
player when they talked to it, if they did; otherwise a new roll. It's 0 when the pick stopped before the count was
worked out: an unknown tree, no saved record, or a tree already picked.

Set when the object is created (`init`), read-only after that.

## `ApricornPickStatus`

```csharp
public enum ApricornPickStatus
```

The game's answer to picking an apricorn tree, the build's `enum ADMG_ApricornPickResult`.

| Value | Number | Meaning |
|---|---|---|
| `Picked` | 0 | The items went into the bag, and the tree is now marked picked. |
| `InvalidTree` | 1 | No tree has this ID: it's outside 1 to 255, or no tree with a valid item and yield is defined for it. |
| `AlreadyPicked` | 2 | The tree has already been picked since the last daily update. |
| `BagFull` | 3 | The bag had no room for the items, so nothing was added, and the tree stays unpicked. |
| `StateUnavailable` | 4 | The saved record of picked trees isn't attached, so the tree can't be picked. |

## `ApricornTreeDefinition`

```csharp
public sealed record ApricornTreeDefinition
```

An apricorn tree: the item it bears, and how many it gives a day.

### `ApricornTreeDefinition(uint, int, int)`

```csharp
public ApricornTreeDefinition(uint Item, int Minimum, int Maximum)
```

Describes a tree, for [`GameApricorns.Define`](#gameapricornsdefinestring-apricorntreedefinition).

| Parameter | Type | Meaning |
|---|---|---|
| `Item` | `uint` | The item it bears. |
| `Minimum` | `int` | The fewest it gives, 1 to 255. |
| `Maximum` | `int` | The most it gives, `Minimum` to 255. |

### `ApricornTreeDefinition.Item`

```csharp
public uint Item { get; init; }
```

The item the tree bears: any item of the build, by its full-width ID, not only an apricorn.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeDefinition.Minimum`

```csharp
public int Minimum { get; init; }
```

The fewest items the tree gives in a day, 1 to 255.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeDefinition.Maximum`

```csharp
public int Maximum { get; init; }
```

The most items the tree gives in a day, from `Minimum` to 255. The yield is a random number from `Minimum` to
`Maximum`, both included, rolled again each time the tree is checked. A pick uses the yield the player was last
shown for that tree, if any.

Set when the object is created (`init`), read-only after that.

## `ApricornTreeState`

```csharp
public sealed record ApricornTreeState
```

A tree as it is now: what it is, and whether it was picked today. [`GameApricorns.Inspect`](#gameapricornsinspectguestcontext-int)
returns one.

### `ApricornTreeState(int, uint, int, int, bool, bool)`

```csharp
public ApricornTreeState(int TreeId, uint Item, int Minimum, int Maximum, bool Picked, bool StateAvailable)
```

Describes a tree's state. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `TreeId` | `int` | The tree's ID. |
| `Item` | `uint` | The item it bears. |
| `Minimum` | `int` | The fewest it gives. |
| `Maximum` | `int` | The most it gives. |
| `Picked` | `bool` | Whether it's been picked today. |
| `StateAvailable` | `bool` | Whether the saved record of picked trees is attached. |

### `ApricornTreeState.TreeId`

```csharp
public int TreeId { get; init; }
```

The tree's ID, 1 to 255.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeState.Item`

```csharp
public uint Item { get; init; }
```

The item the tree bears.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeState.Minimum`

```csharp
public int Minimum { get; init; }
```

The fewest items the tree gives in a day.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeState.Maximum`

```csharp
public int Maximum { get; init; }
```

The most items the tree gives in a day.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeState.Picked`

```csharp
public bool Picked { get; init; }
```

Whether the tree has been picked since the last daily update. It's `true` without the saved record
([`StateAvailable`](#apricorntreestatestateavailable) is `false`), because the game then treats every tree as picked.

Set when the object is created (`init`), read-only after that.

### `ApricornTreeState.StateAvailable`

```csharp
public bool StateAvailable { get; init; }
```

Whether the saved record of picked trees is attached. Without it, no tree can be picked.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.Apricorns`

```csharp
public GameApricorns Apricorns { get; }
```

Apricorn trees. See [`GameApricorns`](#gameapricorns).

Read-only.

**Warnings.** Getting it checks [`GameApricorns.Requirements`](#gameapricornsrequirements), until a check passes, and
throws
`InvalidOperationException` naming whatever the build lacks.

## `GameApricorns`

```csharp
public sealed class GameApricorns
```

Apricorn trees for mods. Build 46 defines no trees of its own; mods define them.

Define a tree while mods load, and give its ID to a map object that runs `ApricornTreeScript` and shows
`OBJ_EVENT_GFX_APRICORN_TREE`. The object carries the ID in `trainerRange_berryTreeId`
([`MapObject.SightOrBerryTree`](Maps/MapBuilder.md#mapobjectsightorberrytree)). When the player talks to the tree, the
game's own script shows the day's yield and picks it, through the same steps as [`Pick`](#gameapricornspickguestcontext-int).

The game remembers picked trees in a record saved with the game, and every tree grows back at the daily update.

IDs are numbered from 1, across every loaded mod, in the order the trees are defined, so a tree's ID can change when
mods load in a different order or a tree-defining mod is added or removed. The picked state follows the tree, not the
ID: when the game saves, each mod also saves which of its trees are picked, by name, in its own save data. When the game
reads its save, each tree takes that state at its ID in this session. A tree a mod never saved, such as one from a mod
added since, starts unpicked.

**Warnings.** Use the returned ID for map objects in this session only; don't store it.

**Example:**

```csharp
using EmeraldExpansion.Sdk.Maps;

// While the mod loads
int tree = game.Apricorns.Define("grove-red", new ApricornTreeDefinition((uint)game.Ids.Items["ITEM_RED_APRICORN"], 1, 3));
game.Maps.Patch("MAP_ROUTE101", patch => patch.AddObject(new MapObject
{
    LocalId = 20,
    Graphics = "OBJ_EVENT_GFX_APRICORN_TREE",
    X = 8,
    Y = 5,
    Script = "ApricornTreeScript",
    SightOrBerryTree = tree,
}));
```

### `GameApricorns.Requirements`

```csharp
public static Requirements Requirements { get; }
```

The native functions, struct members and constants apricorn trees use. They're checked the first time you get
[`ExpansionGame.Apricorns`](#expansiongameapricorns).

Read-only.

### `GameApricorns.Define(string, ApricornTreeDefinition)`

```csharp
public int Define(string name, ApricornTreeDefinition definition)
```

Defines a tree, keyed `your-mod-id:name`. Call it while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The tree's name within your mod. |
| `definition` | `ApricornTreeDefinition` | What the tree bears, and how many. |

**Returns:** the tree's ID, 1 to 255, the one map objects carry.

**Warnings.** Throws:

- `ArgumentNullException` if `name` is null, and `ArgumentException` if it's blank, or the item isn't an item of this
  build (or is 0);
- `ArgumentNullException` if `definition` is null;
- `ArgumentOutOfRangeException` if `Minimum` isn't 1 to 255, or `Maximum` is below `Minimum` or above 255;
- `InvalidOperationException` once mods have finished loading, if your mod already defines a tree of this name, or if
  all 255 IDs are taken.

### `GameApricorns.Inspect(GuestContext, int)`

```csharp
public ApricornTreeState? Inspect(GuestContext context, int treeId)
```

A tree as it is now.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `treeId` | `int` | The tree's ID. |

**Returns:** the tree's state, or `null` if no tree has this ID.

### `GameApricorns.Pick(GuestContext, int)`

```csharp
public ApricornPickResult Pick(GuestContext context, int treeId)
```

Picks a tree into the bag, through the game's own `ADMG_PickApricornTree`, as talking to the tree does. The game
works out the count once, checks the bag has room before it adds the items, and marks the tree picked only once the
bag has taken them.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `treeId` | `int` | The tree's ID. |

**Returns:** what happened. See [`ApricornPickResult`](#apricornpickresult).

**Warnings.** Throws `InvalidDataException` if the game returns a result the SDK doesn't know.

### `GameApricorns.SetPicked(GuestContext, int, bool)`

```csharp
public bool SetPicked(GuestContext context, int treeId, bool picked)
```

Marks one tree picked, or grown back.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `treeId` | `int` | The tree's ID. |
| `picked` | `bool` | `true` to mark it picked, `false` to make it grow back. |

**Returns:** `true` if it was marked; `false` for an unknown tree, or without the saved record.

### `GameApricorns.ResetDay(GuestContext)`

```csharp
public void ResetDay(GuestContext context)
```

Makes every tree grow back now, as the game's daily update does (`DailyResetApricornTrees`). It also forgets the
yield the player was last shown.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
