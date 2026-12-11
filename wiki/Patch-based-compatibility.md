Mods should work together without the player having to referee them. ADMG-101 gets there with one convention: a mod
changes the base game, and a change to another mod goes in a patch, a separate mod that says which mods it patches.

This page is about patch mods. It isn't about
[`ModContent.Patch`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md#imodcontentpatchstring-contentref-actionirowwriter-ireadonlylistint),
which changes some members of one content row, though a patch mod may well use it.

## The model

1. **A base mod stands on its own.** It changes the base game: species, maps, music, rules. It doesn't reach into
   another mod's content, and it makes sense without any other mod.
2. **A change to another mod is a patch.** If your mod changes what another mod did, such as rebalancing a species it
   adds, or making two mods' changes to one trainer fit together, put that change in a separate mod whose
   [`mod.json`](Mod-manifest) declares `patches`.
3. **The player stays in control.** A patch is an entry in the player's list like any other mod. The player sees it,
   can turn it off or uninstall it, and gets the patched mods back as their authors made them.

Why not let one mod quietly override another? Because the player couldn't see the override, or undo it without removing
the whole mod. A patch turns the override into something the player can name and switch off.

## What declaring a patch does

```json
{
  "id": "ember-items-rebalance",
  "game_id": "emerald-expansion",
  "display_name": "Ember Items: cheaper stones",
  "version": "1.0.0",
  "authors": ["You"],
  "minimum_recomp_version": "0.1.0",
  "patches": ["ember-items:^1.0.0"]
}
```

- **It wins over the mods it patches.** In the [load order](Load-order), a patch always sits directly above the highest
  of the mods it patches, so wherever it and they change the same thing, the patch's change is used. When the player
  moves those mods, the patch moves with them.
- **The mods it patches are dependencies.** Each one is added to the patch's dependencies with the version range you give,
  so it loads before the patch. While the patch is on, they load even if the player has switched them off. If one isn't
  installed, or its version is outside the range, the game won't start, and the player is told which mod the patch
  needs; installing it or turning the patch off fixes that.
- **The list is still the player's.** Several patches of one mod sit above it in the order the player gives them, and the
  player can turn any of them off.

A patch's code is an ordinary mod's. To change the other mod's content, name its rows by that mod's ID:

```csharp
game.Content.Patch(ExpansionContent.Items, "ember-items:ember-stone", row => row.Set("price", 500));
```

## A patch for two mods

When two mods don't fit together, a compatibility patch can name both:

```json
"patches": ["route-music-pack", "hoenn-remix"]
```

It sits above whichever of the two is higher, so it wins over both, and the game starts with it only when both are
installed.

## What patches don't settle

Two base mods can still change the same part of the base game: two music packs that both replace Route 101's music,
say. Neither is wrong, and neither should patch the other. The player's order decides which one wins, and the clash is
logged so the player can see it. A compatibility patch is how you offer something better than one or the other.

## Hints aren't patches

`load_above` and
`load_below` only suggest where your mod should go, and the
player can move it anywhere. Use them for mods that belong next to each other. When your mod has to win over another,
make it a patch.
