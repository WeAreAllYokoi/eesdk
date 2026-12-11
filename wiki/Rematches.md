Emerald Expansion can give the player the VS Seeker: an item that, once charged by walking, makes trainers nearby who
are ready for a rematch signal that they want to battle again. A mod switches it on, and reads and uses it from C#,
through [`game.Rematches`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematches). To start a rematch battle from a script, see
[trainer battles](Trainer-battles).

## Switch the VS Seeker on

It's off in build 46. Bind it while your mod loads:

```csharp
game.Config.ConfigureNamed("I_VS_SEEKER_CHARGING", "TRUE");
```

This binds the VS Seeker's flag ([feature bindings](Feature-bindings)), which the game sets while
trainers are waiting. Give the player the item as you would any other, such as from a script with `GiveItem`.

## How it works

- **Charge.** Each step the player takes with the VS Seeker in the bag adds a step of charge, up to 100. It can be used
  only when fully charged.
- **Use.** It looks at the trainers within 7 tiles left or right and 5 up or down. If it finds someone to fight, the
  charge empties, and the trainers ready for a rematch respond and wait for the player.
- **Signal.** While trainers wait, the flag is set. The signal ends after 100 more steps, or when the player leaves the
  map.

## Drive it from C#

From field-boundary work:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var probe = game.Rematches.Probe(ctx);
    if (probe.Use == VsSeekerUse.NotCharged)
        mod.Log.Info($"The VS Seeker needs {probe.StepsRemaining} more steps.");
    else if (probe.Use == VsSeekerUse.CanUse)
        game.Rematches.Use();
});
```

- [`Probe`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematchesprobeguestcontext) says what a use would do now, without using it.
- [`Use`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematchesuse) uses it as the player does, at the next idle moment.
- [`Charge`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematcheschargeguestcontext) and
  [`SetCharge`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematchessetchargeguestcontext-int) read and set the charge.
- [`SignalActive`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematchessignalactiveguestcontext) and
  [`EndSignal`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematchesendsignalguestcontext) read and end the signal.
- [`RematchTrainerFor`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md#gamerematchesrematchtrainerforguestcontext-uint) gives the trainer a
  rematch would be against.

## Known gaps

- Kanto's trainers rematch through their own VS Seeker path, which the SDK doesn't reach.
