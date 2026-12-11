Emerald Expansion's battle AI chooses each opponent's move by scoring every move it could use, and decides when to
switch. What it considers is set by AI flags, which come from the trainer's row. A mod can change the AI at several
levels, from switching on the game's own flags to scoring moves in C#.

| To | Use |
|---|---|
| Give a trainer more of the game's AI | [AI flags](#give-a-trainer-the-games-ai-options) on its row |
| Add an AI behaviour that trainers can be given | [A mod AI flag](#add-an-ai-flag-of-your-own) |
| Add a scorer through the game's dynamic AI flag | [The dynamic scorer](#the-dynamic-scorer) |
| Change the AI for the next battle only | [Per-battle AI](#change-the-ai-for-one-battle) |
| Change move scores whenever a move, ability or item is involved | [An AI scorer behaviour](Behaviours#change-how-the-ai-picks-moves) |
| Decide which party member is held back as the ace | [`TrainerAi.AceSlot`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerAi.md#traineraiaceslotexpansiongame-funcguestcontext-int-int-bool) |

## Give a trainer the game's AI options

A trainer row's `aiFlags` are the game's own AI options, such as checking for bad moves, trying to faint the target,
or predicting the player. Add them with
[`WithAiFlags`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerRows.md#trainerrowswithaiflagsirowwriter-aiflag); the
[`AiFlag`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/AiFlag.md#aiflag) values are the game's `AI_FLAG_` bits:

```csharp
game.Content.Patch(ExpansionContent.Trainers, "TRAINER_ROXANNE_1", row => row.WithAiFlags(AiFlag.SmartTrainer));
```

## Which battles use a trainer's flags

The game decides each battler's flags as the battle sets up, and a trainer's row isn't always what it uses:

- Battles without smart AI, such as link battles, Union Room battles and ordinary wild battles, give the AI no flags,
  so no scoring of yours runs there.
- Recorded, Safari, roamer and first battles, and the Battle Frontier's, e-Reader and Trainer Hill battles use flags of
  the game's own, not the row's.

Check [`TrainerAi`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerAi.md#trainerai) for the exact list before relying on a flag.

## Add an AI flag of your own

[`AiBehaviours.Claim`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerAi.md#aibehavioursclaimexpansiongame-string-funcaiscorequery-int-int)
gives you one of the build's spare AI flags, with a scoring function of yours. Any trainer given that flag runs your
function on every move it considers, after the game's own move filters:

```csharp
AiFlag cautious = AiBehaviours.Claim(game, "my-mod:cautious", (query, score) =>
    game.Moves[(int)query.Move].Power == 0 ? score + 2 : score);

game.Content.Patch(ExpansionContent.Trainers, "TRAINER_ROXANNE_1", row => row.WithAiFlags(cautious));
```

There are 23 such flags for every mod to share. A function that throws leaves the score as it was.

## The dynamic scorer

[`TrainerAi.UseDynamicScorer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerAi.md#traineraiusedynamicscorerexpansiongame-contentref-funcaiscorequery-int-int)
gives a trainer the game's dynamic AI flag and adds your scorer to the game's one dynamic scoring function. Your scorer
runs after the game's own and changes its result.

It isn't private to that trainer. The game has a single dynamic scoring function, so your scorer runs for every AI
battler that has the dynamic flag: trainers any mod gave it, and every AI battler while a
[per-battle scorer](#change-the-ai-for-one-battle) is installed, since the game then adds the flag to all of them. Check
the battler in your scorer if it should affect only one trainer.

## Change the AI for one battle

[`game.BattleAi`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleAi.md#gamebattleai) installs a scorer or a switching callback for the next battle
only, as the game's `setdynamicaifunc` script command does. The game clears it when that battle ends. Install it right
before the battle, in a script function or field-boundary work:

```csharp
var prefer = game.Scripts.Native("prefer-thunderbolt", call =>
{
    uint thunderbolt = (uint)game.Ids.Moves["MOVE_THUNDERBOLT"];
    game.BattleAi.UseScorer(call.Context, (query, score) =>
        !query.IsPrediction && query.Move == thunderbolt ? score + 10 : score);
});
```

Call `prefer` with `CallNative` just before the `trainerbattle` in the trainer's script. A switching callback, set with
`UseSwitching`, runs before the game's own switching rules. It answers with a
[`BattleAiSwitchDecision`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleAi.md#battleaiswitchdecision): switch to a given party slot, switch to the
game's best choice, or leave the decision to the game's rules.

There's one scorer and one switching callback at a time. Installing another replaces it. A callback that throws is
cancelled, and the game carries on as if it weren't there.

## The AI also predicts the player

Some AI flags make the AI predict the player's move or switch, and your scorer or switching callback also runs for
those predictions. Check `IsPrediction` when your change is meant only for the AI's own choice.
