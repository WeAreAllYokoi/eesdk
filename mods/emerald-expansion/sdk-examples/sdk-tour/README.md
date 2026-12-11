# SDK Tour

`sdk-tour` is an example of the Emerald Expansion mod SDK. It attaches to the running build and writes to its mod log:

- `Attached`: the build and the addresses the SDK resolved for `gMain`, `gSaveBlock1Ptr`, `gObjectEvents`, `gParties`,
  `gSpeciesInfo`, `CB2_Overworld` and a few more, in the game the host loaded. Nothing is compiled into the mod.
- `SaveLoaded` (the save read at boot), `ContinueGame`, `NewGame`, `MapEntered` (group, number and `MAP_` name),
  `MonCreated` (species, level and where `CreateBoxMon` built it) and `Saving`, each from `game.Events`.
- `SaveWritten`, from the mod runtime's `Mod.SaveWritten` event, once the save is on disk.

Each line carries the player's party from the live game (`game.Party`), with species names from the build's species
table (`game.Species[id].Name`). The mod changes nothing in the game.

The lines are `Event key=value ...`, with values that hold spaces in double quotes, because the SDK verification reads
them back from the mod log. The host writes them to its log as `[mod sdk-tour] ...`.

Build: `dotnet build mods\emerald-expansion\sdk-examples\sdk-tour\SdkTour.csproj -c Release`; the package is
`bin\Release\net10.0\package\sdk-tour-1.0.0.zip`.
