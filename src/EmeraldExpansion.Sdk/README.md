# EmeraldExpansion.Sdk

The mod SDK for Pokémon Emerald Expansion on the ADMG-101 native host. It targets **Emerald Expansion build 46**
(`emerald-expansion-1.18.0-d3a8882-admg101-r46`: Expansion 1.18.0 and upstream's fixes after it, with ADMG-101's
changes, tag `build-46`, commit `520b5191`).

**The documentation for mod authors is [the SDK's wiki](https://github.com/WeAreAllYokoi/eesdk/wiki)**: getting started with the package
and template, how mods work, a guide to each feature, the versions, and links to the API reference. This file only says
what the project is.

A mod built on the SDK never references the prepared `EmeraldExpansion.GameFunctions.dll`. Symbols and functions are
looked up by name in the game the host loaded. Struct offsets, names and prototypes come from build 46's game API
descriptor (ADMG-101's `target-profiles/api-descriptors/emerald-expansion-1.18.0-d3a8882-admg101-r46.json`), which the
host carries and hands the SDK. ADMG-101's `tools/sdk-layout` measures it with the build's own compiler. A mod lists
what it uses in the `requires` block of its `mod.json`. The host checks that block before the game starts and
`ExpansionSdk.Attach` checks it again; a missing or changed item refuses the mod, naming the item.

A host whose ADMG-101 records a build as validated, in `target-profiles/api-descriptors/validated.json`, loads SDK mods
whose requirements hold on it with no warning.

The SDK builds on `ADMG101.ModApi` and `ADMG101.Gen3` alone and reaches the host as a game SDK plugin
(`ExpansionSdkPlugin`): a mod package of its `mod.json` and this assembly, which the host starts before mods load. The
native host carries the package (`plugins/emerald-expansion-sdk.zip`) until players get plugins from the Exchange.

## In this repository

- `mods/emerald-expansion/sdk-examples/`: the example mods and the native host's scenario drivers. Their
  `Directory.Build.props` shows how a mod references the SDK inside the repository.
- `templates/emerald-expansion-mod/`: the template for building mods outside the repository.
- `tests/EmeraldExpansion.Sdk.Tests`: the unit tests, over build 46's descriptor and synthetic memory.
- `tests/EmeraldExpansion.Recipe38.Tests`: the native feature tests, which run build 46's prepared game. The project
  keeps the name of the build it was started on.

A mod references the SDK, ADMG101.ModApi and ADMG101.Gen3 at compile time only (`Private="false"`): the game provides
them, and refuses a mod package that bundles them.
