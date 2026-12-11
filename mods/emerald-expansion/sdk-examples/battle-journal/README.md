# Battle Journal

`battle-journal` is an example of the Emerald Expansion mod SDK's battle events and data tables. It writes to its mod log:

- `BattleStarted` (`game.Events.BattleStarted`, raised once per battle when the battle commits): the opponent's Pokémon
  from `game.EnemyParty`, with species ids, names, levels and types from `game.Species` and `game.Types`.
- `LeadMove`: the player's lead (the first Pokémon that is not an egg and not fainted), its first move from `game.Moves`,
  and that move's effectiveness against the first opposing Pokémon, from the build's type chart
  (`game.TypeEffectiveness`, multiplied over both of the target's types).
- `BattleEnded` (`game.Events.BattleEnded`, non-link field battles): the outcome the game left in `gSpecialVar_Result`.

It changes nothing in the game. The lines are `Event key=value ...`, with values that hold spaces in double quotes,
because the SDK verification reads them back from the mod log.

Build: `dotnet build mods\emerald-expansion\sdk-examples\battle-journal\BattleJournal.csproj -c Release`; the package is
`bin\Release\net10.0\package\battle-journal-1.0.0.zip`.
