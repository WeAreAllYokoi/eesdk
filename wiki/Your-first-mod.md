This page builds the mod template, a mod that writes a line to the game's log each time the player enters a map, and
watches it run. You need the .NET 10 SDK.

## Make a project from the template

Copy `templates/emerald-expansion-mod` from the SDK's repository to a folder of your own. It holds four files:

| File | What it is |
|---|---|
| `MyMod.csproj` | The project. It references the [SDK package](Getting-started#the-sdk-package) and packages the mod when it builds. |
| `MyMod.cs` | The mod's code. |
| `mod.json` | The manifest: what the mod is called, and what it needs from the game. |
| `README.md` | A short version of this page. |

Choose your mod's ID, a short lowercase name such as `map-logger`. Put it in two places, which must agree:

- `ModId` in `MyMod.csproj`, and `"id"` in `mod.json`.
- The same goes for `Version` and `"version"`.

Set `RootNamespace` to your own namespace too. You can rename `MyMod.csproj` and `MyMod.cs` as you like.

## The manifest

```json
{
  "id": "my-mod",
  "game_id": "emerald-expansion",
  "display_name": "My Mod",
  "version": "1.0.0",
  "authors": ["You"],
  "minimum_recomp_version": "0.1.0",
  "short_description": "Logs every map you enter, with your lead Pokémon.",
  "description": "A mod made from the Emerald Expansion SDK template.",
  "dependencies": ["emerald-expansion-sdk:^0.2.0"],
  "requires": {
    "capabilities": ["sdk.events.map", "sdk.party", "sdk.data"]
  },
  "enabled_by_default": true
}
```

Two entries matter most:

- `dependencies` names the SDK. Every SDK mod keeps `emerald-expansion-sdk:^0.2.0`: the game provides the SDK itself, and
  `^0.2.0` accepts any SDK 0.2.x. Without it, `Attach` refuses your mod.
- `requires` lists what your mod uses. Each SDK feature has a [capability](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Capabilities.md#capabilities),
  and this mod uses three: the map event, the party and the game's data. The game checks the list before it starts, and
  refuses a mod whose requirement it can't meet, naming the item, so the mod never fails halfway through.

Every field is described in [mod.json](Mod-manifest).

## The code

```csharp
using System.Globalization;
using EmeraldExpansion.Sdk;
using ADMG101.ModApi;

namespace MyMod;

public sealed class MapLoggerMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        game.Events.MapEntered += e =>
        {
            var lead = game.Party.FirstOrDefault(mon => mon.HasSpecies && !mon.IsEgg);
            string who = lead is null ? "nobody" : string.Create(CultureInfo.InvariantCulture, $"{game.Species[lead.Species].Name} Lv{lead.Level}");
            mod.Log.Info($"Entered {e.MapName ?? e.Map.ToString()} with {who}.");
        };
    }
}
```

- A mod is a class that implements [`IMod`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IMod.md#imod). The game calls its `Load` once, as the
  game starts, before the first frame.
- [`ExpansionSdk.Attach`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionSdk.md#expansionsdkattachmod) connects your mod to the game and returns
  an [`ExpansionGame`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.md#expansiongame), which is where every feature of the SDK starts. Call
  it in `Load`.
- [`Events.MapEntered`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEvents.md#gameeventsmapentered) is raised each time the player enters a
  map. Its [argument](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEventArgs.md#mapenteredcontext) says which map.
- [`Party`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongameparty) is the player's party, and
  [`Species`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.Data.md#expansiongamespecies) the game's species data, here for the lead
  Pokémon's name.
- [`mod.Log`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ModLog.md#modlog) writes a line to the game's log, marked with your mod's ID.

Subscribing in `Load` is all there is to it: the handler runs on the game's thread, each time the event happens, for
as long as the game runs. For what runs when, see [mod lifecycle](Mod-lifecycle).

## Build and package

Build in Release:

```powershell
dotnet build -c Release
```

The build writes the mod's package, `bin\Release\net10.0\package\<ModId>-<Version>.zip`. It holds exactly `mod.json` and
`<ModId>.dll`. The SDK's assemblies stay out of it, since the game provides them.

The build stops with an error if the project references the prepared game assembly, `EmeraldExpansion.GameFunctions`. A
mod never references it: it would carry one copy's addresses into your mod. Reach functions and symbols through the SDK
instead.

## Install it

Prepare build 46 in the launcher first, so the game is installed. Then either:

- In the launcher, open the game, then the **Mods** tab, and choose **Install ZIP…** with your package.
- Or copy the zip into the game's `mods` folder by hand. By default that's
  `%LOCALAPPDATA%\ADMG101\games\emerald-expansion-1.18.0-d3a8882-admg101-r46\mods\`. Setting `ADMG101_DATA_ROOT`, or
  giving the game its own user-data folder, moves it.

The mod is on as soon as it's installed, because its manifest says `"enabled_by_default": true`.

## Watch it run

Start the game, and walk into a map. The game writes its log to the `logs` folder beside `mods`, one
`host-<date>-<time>.log` per run. Look for three lines:

```
Mods found for this game folder: 1.
Mod requirements: ...
[mod my-mod] Entered ... with ...
```

The first says the game found your package. The second gives the result of checking your mod's `requires`. The third
is your mod.

If the game won't start, the log says why:

- A line `... is not a usable mod: ...` means the package couldn't be read, most often because `mod.json` isn't valid.
- A `Mod requirements:` error names the requirement this build can't meet.
- A mod that throws while it loads stops the game, so a save is never played without content it relies on. The log has
  the exception.

## Next

- [Mod lifecycle](Mod-lifecycle): what runs when, and what happens when mods meet.
- [Save data](Save-data): what your mod can keep in the save.
- The [reference](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/README.md) has every type in the SDK.
