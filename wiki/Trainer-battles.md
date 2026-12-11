A trainer battle starts from an event script, as in the game: the trainer's script runs a `trainerbattle` command, and
the game shows the intro, runs the battle and the defeat text, and remembers that the trainer was beaten. A mod writes
that command with the [script builder](Event-scripts), and can change the steps every trainer battle runs. The
trainer's team and AI are [trainer content](Trainers).

## Battle a trainer from a script

```csharp
game.Scripts.Define("ranger", s => s
    .TrainerBattle(new TrainerBattle("TRAINER_ROXANNE_1")
    {
        IntroTextA = "Let's see what you've got!",
        DefeatTextA = "Not bad at all.",
        AfterWinScriptA = "ranger-after",
    })
    .End());
```

Give the script to an object on a map, as in [maps](Maps), and talking to it starts the battle. A
[`TrainerBattle`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/TrainerBattles.md#trainerbattle) carries what the game's `trainerbattle` macros
take:

- **The trainer:** a base trainer such as `"TRAINER_ROXANNE_1"`, or one your mod added.
- **Texts:** the intro, the defeat text, the trainer's text if the player loses (`VictoryText`), and the text for a
  player who can't battle. Texts are placed after the script's code.
- **What follows a win:** `AfterWinScriptA` runs in place of the trainer object's own script, or set `ContinueScript`
  to go on with the commands written after the `trainerbattle`.
- **Doubles:** set `TrainerB`, with its own texts, for two trainers at once. For one trainer whose row battles in
  doubles, set `Double`, so a player without two Pokémon that can battle sees `CannotBattleText` instead.
- **Rematches:** `Rematch` battles the team the rematch table picks, when the trainer is ready. See
  [rematches](Rematches).
- **Beaten trainers:** talking to a beaten trainer skips the battle and runs the commands written after the
  `trainerbattle`, unless `SkipDefeatedCheck` is set. Put the trainer's after-battle message there. In the sample above
  that's `.End()`, so a beaten trainer says nothing.

For a battle with a partner, the player's first three Pokémon and a partner trainer's team against one or two
trainers, use [`StartMultiBattle`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/MultiBattles.md#multibattle). It takes a label to go to when the
battle can't start, such as when the player has too few Pokémon.

## Change what every trainer battle does

Each trainer battle runs a list of steps, the game's trainer battle snippets: lock, face the player, play the music,
show the intro, battle, end. [`game.TrainerScripts`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/TrainerScripts.md#gametrainerscripts) lets
you change that list for every battle, after the game has built it and before it runs:

```csharp
game.Scripts.Define("heal", s => s
    .MsgBox("Let me heal you first.", MessageBox.Default)
    .CallGameScript("Common_EventScript_OutOfCenterPartyHeal")
    .Return());

game.TrainerScripts.Compose(c =>
{
    if (c.Kind == TrainerScriptKind.Talk && c.Has(TrainerSnippet.DoTrainerBattle))
        c.InsertBefore(TrainerSnippet.DoTrainerBattle, "heal");
});
```

A composer can insert your scripts before or after a [snippet](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/TrainerBattles.md#trainersnippet),
replace or remove one, or refuse the battle. [`Kind`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/TrainerScripts.md#trainerscriptcompositionkind)
says how the battle started: from a script or by talking to the trainer, by the trainer spotting the player, or by a
Battle Pyramid or Trainer Hill trainer.

Composers run on the game thread. When several mods compose, they run up the [load order](Load-order): the composer of the mod
highest in it runs last and sees the others' changes.

If a composer throws, or the steps end up empty or too many for the script context, the battle is refused: the
script releases the player and ends, and nothing else happens. Put what composing needs,
[`GameTrainerScripts.Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/TrainerScripts.md#gametrainerscriptsrequirements), in your
manifest's `requires`, so a build without it refuses your mod instead.

## What a beaten trainer remembers

Beating a trainer sets its defeat flag. Base trainers use the game's flags; a trainer your mod added gets a defeat flag
of its own, saved with the game, from `0x10000` up. See [flags and vars](Flags-and-vars).

## Related

- The slides a trainer shows in battle: [trainer slides](Trainer-slides).
- Starting a battle with a field condition or stat stages: [battle start](Battle-start).
