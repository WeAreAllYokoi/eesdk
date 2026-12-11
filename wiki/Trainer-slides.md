A trainer slide is the opposing trainer's portrait sliding in during a battle with a line of their own: before the first
turn, when their last Pokémon comes out, when it's low on HP. Build 46's own slide tables are empty, so no trainer says
anything until a mod gives them lines, through [`game.TrainerSlides`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TrainerSlides.md#gametrainerslides).

## Give a trainer a line

While your mod loads:

```csharp
game.TrainerSlides.Register("TRAINER_ROXANNE_1", TrainerSlideKind.BeforeFirstTurn, "Show me what you've learned!");
```

[`Register`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TrainerSlides.md#gametrainerslidesregistercontentref-trainerslidekind-string-int-functrainerslidecontext-bool)
takes the trainer, one of the game's own slide events ([`TrainerSlideKind`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TrainerSlides.md#trainerslidekind)),
and the text. It can also take a condition, so the line plays only when you say.

## A line for a moment of your own

[`RegisterCondition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TrainerSlides.md#gametrainerslidesregisterconditionstring-contentref-functrainerslidecontext-bool-string)
plays a line when a condition of yours holds, checked at the end of every turn:

```csharp
game.TrainerSlides.RegisterCondition("roxanne-last-stand", "TRAINER_ROXANNE_1",
    slide => slide.Hp * 4 < slide.MaxHp, "Not yet... I won't give up!");
```

The condition gets the battler's HP and the move just used.

## When slides play

The game decides, as for its own slides: in trainer battles only, not in link battles, and only for the opponents and
the player's partner. Each of the game's events plays once per battler per battle, and in a double battle a trainer
with two Pokémon speaks once for both. Each condition of yours plays once per battle.
[`PlayedThisBattle`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TrainerSlides.md#gametrainerslidesplayedthisbattle) lists what has played.

## When two mods give the same trainer a line

Every mod's lines for that trainer and event are weighed together. A line for the current difficulty comes before one
for every difficulty; after that, the line of the mod higher in the [load order](Load-order) wins.
Within one mod, the line registered first wins. Only the winning line's condition is asked: if it says no, no line
plays.
