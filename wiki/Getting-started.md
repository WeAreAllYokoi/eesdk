An Emerald Expansion mod is a .NET assembly the game loads as it starts. It reaches the game through the SDK: the
player's party, the maps they walk into, the game's events, its data and its features, all by name. Your mod holds no
game code and no ROM data, so it works on any copy of build 46, whoever prepared it.

## What you need

- **To play build 46:** your own retail Pokémon Emerald ROM and the BPS patch for Emerald Expansion build 46. ADMG-101
  doesn't ship either. The launcher applies the patch, checks the result and prepares the game.
- **To build a mod:** the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the SDK package.

## The SDK package

A mod compiles against one NuGet package, `EmeraldExpansion.Sdk`, which brings `ADMG101.ModApi` and `ADMG101.Gen3` with
it. Your editor shows each type's documentation from the package as you type. The game provides all three, so your mod
only references them, and the game refuses a mod package that bundles one.

## Example mods

The repository's `mods/emerald-expansion/sdk-examples/` has mods to read and adapt:

| Mod | Shows |
|---|---|
| `sdk-tour` | Attaching, the save, continue, new game, map, Pokémon-created and saving events, and the party |
| `battle-journal` | Battle events, the enemy party, and the species, move and type tables |
| `flag-milestones` | Reserving a free flag, field-boundary work, setting flags, and `FlagChanged` |
| `follower-pokemon-sdk` | Following Pokémon written with a replaced game function, checked calls and a full `requires` block |
| `link-journal` | Link play: the session, trades, battles and link errors |

The others there, such as `asset-check` and `ui-check`, each check one part of the SDK, some with a `-broken` or
`-rival` partner that fails or competes on purpose. Read them for how a feature behaves at its edges, not as starting
points.

## Next

[Your first mod](Your-first-mod) builds the template, installs it and watches it run.
