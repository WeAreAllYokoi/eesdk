# Flag Milestones

`flag-milestones` is an example of the Emerald Expansion mod SDK's flags, reservations, field boundary and flag events.

- At load it reserves `FLAG_UNUSED_0x91F` (`game.Flags.Reserve`), one of the build's saved flags that no code, script or
  data uses. A second mod that reserves the same flag fails its own load, and the message names this mod.
- The first time a map is entered in a session (`MapEntered`), it queues work with `game.RunAtFieldBoundary`. That work
  runs once the field is idle and sets the flag with the game's own `FlagSet` (`game.Flags.Set`), unless it is set already.
- `FlagChanged` reports the change the game made, with the accessor that made it and the old and new values.
- On `ContinueGame` it logs whether the flag is already set, read from the save (`game.Flags.TryReadSaved`). After the
  game has been saved with the flag set, the next continue shows `alreadySet=True`.

The flag is part of the player's GBA save. ADMG sets aside no save space for mods, and a future build may give the flag a
use, so a real mod should treat it as best effort (`FlagVarRules.FreeCaution`).

The lines are `Event key=value ...`, because the SDK verification reads them back from the mod log.

Build: `dotnet build mods\emerald-expansion\sdk-examples\flag-milestones\FlagMilestones.csproj -c Release`; the package
is `bin\Release\net10.0\package\flag-milestones-1.0.0.zip`.
