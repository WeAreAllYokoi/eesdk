Emerald Expansion is configured through the headers in `include/config/`: whether critical hits follow Gen 5 rules,
whether berries need watering, which flag turns on inverse battles. A romhack changes a line there and rebuilds the
game. A mod can't rebuild anything, so ADMG-101's build of the game does something else: every place the game reads an
option goes through a small native function, a selector, that answers with the option's compiled value unless a mod has
picked another. [`game.Config`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#expansiongameconfig) is how a mod picks one.

```csharp
game.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_5");
game.Config.ConfigureNamed("OW_BERRY_MOISTURE", "TRUE");
```

Options are named as the headers name them, and so are their values: a generation such as `GEN_5`, `TRUE` or `FALSE`,
or one of the option's own named values. [`Configure`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigconfigurestring-uint)
takes the number instead, if you have it.

## Kinds of option

Not every option is read the same way, and the kind decides the values it takes. See
[`ConfigOptionKind`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#configoptionkind-1).

- **Table** options are Emerald Expansion's own `GetConfig` table, such as `B_CRIT_CHANCE`. The build routes some other
  options through the same table, such as `OW_FOLLOWERS_ENABLED`. A value is clamped to what the table's storage holds.
- **Switch** options are on or off, such as `OW_BERRY_MOISTURE`.
- **Setting** options are a choice among named values, or a number in a range, such as `OW_BERRY_GROWTH_RATE`.
- **Binding** options are the flag and var options, `B_FLAG_*` and `B_VAR_*`, that tie a feature to a flag or var. See
  [feature bindings](Feature-bindings).
- **Data** options are read only in compiled data, such as `I_GEM_BOOST_POWER`, the power of gem items. There's no
  selector to ask, so selecting a value writes the data the build measured for it, as the game starts. That's why such
  an option takes only its measured values.

Some table options are also baked into data tables, header constants or battle script assembly. For those, the build
measured the data each value needs, and selecting the value writes it too. A few options can't be switched at all on a
given build. [`Describe`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigdescribestring) says, for any option, which kind it is,
the values it takes, and whether the build can switch it, with the reason when it can't. An option that can't be
switched is refused when you select it.

## Where the species switches are

`include/config/species_enabled.h` switches such as `P_GEN_9_POKEMON`, `P_MEGA_EVOLUTIONS` and the `P_FAMILY_*` lines
aren't options here: every one is `TRUE` in this build, so selecting one is refused.

The data for every species is always in the game, but the game only uses what its encounter tables, trainers and
scripts tell it to. If you want Gen 9, put them in. If you don't, leave them out.

The one way later species appear on their own is evolution: Gen 3 species keep their later-generation evolutions
(Nosepass evolves into Probopass by levelling up in New Mauville, or with a Thunder Stone). Patch the species'
`evolutions` to remove one.

## When several mods pick one option

The selection of the mod higher in the [load order](Load-order) wins, and the clash is listed in
[`Conflicts`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigconflicts). Every other mod sees the winning value, since there's only
one game.

Your mod can't insist on its value: the player decides, by ordering the mods. Two mods that want different values are a
clash the player should hear about, which is why clashes are reported rather than settled quietly. Your mod selecting an
option again replaces its own earlier selection.

## When a selection takes effect

Select options while your mod loads. Once mods have finished loading, a selection is refused.

From the game's first frame, every selector answers with the winning value, so the whole game agrees on it from the
start. Data written for an option, for a data or table option that changes compiled data, is written as the game starts:
into the composed content tables, into the loaded game image, or into the type chart as content is composed. The ROM file
is never changed.

To see an option's value while the game runs, read
[`Current`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigcurrentguestcontext-string), and
[`Default`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigdefaultguestcontext-string) for its compiled value.

## What an option needs from the build

Each kind of selector needs its own natives in the build. [`RequirementsFor`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigrequirementsforstring)
gives what one option needs, so a mod can name it in its `requires` block and be refused cleanly on a build that can't
switch it, instead of failing while it loads. See [mod lifecycle](Mod-lifecycle).
