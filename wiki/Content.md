Content is the game's data tables: species, moves, items, abilities, types, natures, trainers and their pictures, maps
and the rest. A mod adds new rows, changes some members of an existing row, or replaces a row outright. It does this by
declaring content through [`game.Content`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Content.md#expansiongamecontent), and the
platform writes every mod's declarations into the tables just before the game starts.

The kinds are listed in [`ExpansionContent`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/ExpansionContent.md#expansioncontent):
`ExpansionContent.Species`, `ExpansionContent.Moves` and so on.

## Change part of an existing row

[`Patch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md#imodcontentpatchstring-contentref-actionirowwriter-ireadonlylistint)
changes only the members you set, and leaves the rest as they are:

```csharp
game.Content.Patch(ExpansionContent.Species, "SPECIES_PIKACHU", row => row
    .Set("baseSpeed", 120)
    .Set("types", "TYPE_ELECTRIC", index: 1));
```

Members are named as the build's C structs name them, such as `baseSpeed` in `SpeciesInfo`. The
[`IRowWriter`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IRowWriter.md#irowwriter) sets them: numbers, names of other content, text, lists,
data and functions. A value that doesn't fit its member is refused, never cut down.

[`Replace`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md#imodcontentreplacestring-contentref-actionirowwriter-ireadonlylistint)
is for when your mod owns the whole row: every member counts as yours, whether or not you change it.

## Add a new row

[`Add`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md#imodcontentaddstring-string-actionirowwriter) makes a row under a key of
your own, `your-mod-id:name`:

```csharp
var ember = game.Content.Add(ExpansionContent.Items, "ember-stone", row => row
    .CopyFrom("ITEM_FIRE_STONE")
    .SetText("name", "EMBER STONE"));
```

A new row starts as the kind's placeholder. Start it with `CopyFrom` from the row most like yours, then change what
differs, as here. Then check what the copy brought along: a species copied from Eevee, for one, keeps Eevee's form and
evolution tables, which name Eevee. Clear those or set your own.

`Add` returns the key. Use it wherever other content refers to yours. Here, wild Vulpix sometimes hold the new stone:

```csharp
game.Content.Patch(ExpansionContent.Species, "SPECIES_VULPIX", row => row
    .Set("itemCommon", ContentRef.Added(ember)));
```

## Name content without its number

Wherever a member holds content, name it with a [`ContentRef`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ContentRef.md#contentref): a
build name such as `"SPECIES_PIKACHU"`, a key such as `ContentRef.Added(ember)`, or a number. Names and keys are
resolved when content is composed, so they don't depend on which IDs added content gets.

Added content gets its IDs as the game starts. Once it has, look one up with
[`game.ContentId`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Content.md#expansiongamecontentidstring-contentref):

```csharp
uint id = game.ContentId(ExpansionContent.Items, ContentRef.Added(ember));
```

A save remembers the ID each key was given. So your content keeps its IDs in that save whatever other mods are
installed, and a save that met your mod keeps its IDs reserved while it's away. See
[save data](Save-data).

## When the rows are written

Your write callbacks don't run when you declare them. They run when content is composed, after every mod has loaded
and before the game's first frame. So:

- Declare everything in `Load`. After composition, `game.Content` throws, and so does every declaration on a
  `ModContent` you kept from before.
- An exception in a callback stops composition, and the game doesn't start. The host says which member failed.
- Read the composed tables, such as [`game.Species`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamespecies), only
  once the game is running.

## When two mods change the same row

When two mods write the same member, the value of the mod higher in the [load order](Load-order) stays, and the other write is logged
as a conflict. The player decides by ordering the mods; your mod can't. Patches that set different members of a row
don't clash. If your change is meant to win over another mod's, put it in a patch mod: see
[patch-based compatibility](Patch-based-compatibility).
An array counts as one member, so setting `types[1]` claims all of `types`; a `Replace`, or a `CopyFrom` in a patch,
claims every member of the row.

To see what happened, read [`ContentRegistry.Current?.Report`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IContentRegistry.md#icontentregistryreport)
once the game has started: the order, what each mod added, and every conflict.

## Helpers for common rows

- **Graphics:** [`GraphicsRows`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Assets/GraphicsRows.md#graphicsrows) puts pictures, palettes and icons
  into species, item and trainer picture rows. See [graphics](Graphics).
- **Items used from the bag:** [`ItemRows.UseFromBagLike`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/ItemRows.md#itemrowsusefrombaglikeirowwriter-iteminfo)
  makes an item work like another, such as an evolution stone.
- **Two-turn moves:** [`MoveRows`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/MoveRows.md#moverows).
- **TM and tutor learnsets:** [`Learnsets`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/Learnsets.md#learnsets) works out each species'
  `teachableLearnset` from compatibility data.
- **Behaviour:** an ability or move needs code as well as data. See [behaviours](Behaviours).
- **Trainers** have their own guide: [trainers](Trainers).
- **Type chart:** [`SetPair`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md#imodcontentsetpairstring-contentref-contentref-uint)
  sets how effective one type is against another.
