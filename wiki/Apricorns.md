Apricorn trees stand on maps and give the player Apricorns once a day. Emerald Expansion has the trees' script and
graphics, but build 46 places no trees: a mod defines them, through
[`game.Apricorns`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Apricorns.md#gameapricorns).

## Plant a tree

Define the tree while your mod loads, then put an object on a map that runs the game's tree script and carries the
tree's ID:

```csharp
int tree = game.Apricorns.Define("grove-red",
    new ApricornTreeDefinition((uint)game.Ids.Items["ITEM_RED_APRICORN"], 1, 3));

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

The definition is the item and how many the tree gives, here 1 to 3 Red Apricorns. When the player talks to the tree,
the game's own script shows how many it has, a number drawn again each time the player looks, and picks them. The game remembers picked trees in the save, and every tree
grows back at the daily update. See [maps](Maps) for placing objects.

## Read and change a tree from code

From a game callback, such as field-boundary work:

- [`Inspect`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Apricorns.md#gameapricornsinspectguestcontext-int) reads a tree: what it bears and whether
  it's picked.
- [`Pick`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Apricorns.md#gameapricornspickguestcontext-int) picks it, through the same steps as the game's
  script, and says what happened: picked, a full bag, already picked.
- [`SetPicked`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Apricorns.md#gameapricornssetpickedguestcontext-int-bool) marks it picked or not.
- [`ResetDay`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Apricorns.md#gameapricornsresetdayguestcontext) grows every tree back now.

## Tree IDs and the save

A tree's ID is its place in the order trees were defined, across every loaded mod, so it can change when mods load in
another order or a tree mod is added or removed. The picked state still stays with the right tree: your mod saves which
of its trees are picked by name, and when the game reads its save each tree gets its state back at its current ID. A
tree your mod never saved starts unpicked. Use the ID `Define` returns for this session's map objects; don't store it.
