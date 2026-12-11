# Emerald Expansion mod template

A mod project that builds from the `EmeraldExpansion.Sdk` NuGet package: you need the .NET 10 SDK, not the ADMG-101
repository, a game assembly or a ROM.

The SDK's documentation is its [wiki](https://github.com/WeAreAllYokoi/eesdk/wiki): start with
[Your first mod](https://github.com/WeAreAllYokoi/eesdk/wiki/Your-first-mod), which walks through this template.

## Files

| File | What it is |
| --- | --- |
| `MyMod.csproj` | The project: references the SDK package (EmeraldExpansion.Sdk, which brings ADMG101.ModApi and ADMG101.Gen3; none is copied into your package), refuses a reference to the game assembly, and packages the mod |
| `MyMod.cs` | The mod: `ExpansionSdk.Attach(mod)` in `Load`, then the SDK (events, party, data tables, flags, functions) |
| `mod.json` | The manifest. `id` must equal `ModId` in the project; `dependencies` must keep `emerald-expansion-sdk:^0.2.0`; `requires` lists what the mod uses |

## Build

```powershell
dotnet build -c Release
```

The build writes `bin\Release\net10.0\package\<ModId>-<Version>.zip` with exactly `mod.json` and `<ModId>.dll`.

## Install

Copy the zip into the `mods` folder of the game's user data (or add it with the launcher's mod manager) and start the game
with a host that has the SDK built in. A host without it refuses the mod for the missing `emerald-expansion-sdk`
dependency; a build that lacks something in your `requires` refuses it with the exact item.

## Make it yours

1. Copy this folder; set `ModId`, `Version` and `RootNamespace` in the project, and the same `id` and `version` in
   `mod.json`.
2. Keep `requires` honest: list the SDK capabilities you use (`sdk.events.map`, `sdk.party`, `sdk.data`, `sdk.flags`,
   `sdk.world`, `sdk.field-boundary`, `sdk.events.battle`...), every game function you call or hook with its prototype
   as the build declares it (`"FlagGet(u32)->u8"` on build 41), and the struct members, symbols and constants you read yourself.
3. Never reference `EmeraldExpansion.GameFunctions.dll` or hard-code an address: resolve symbols and functions by name
   through the SDK, so the same binary runs on every Emerald Expansion build that has what it requires.

The SDK package has the documentation of every SDK type, which your editor shows as you type.
