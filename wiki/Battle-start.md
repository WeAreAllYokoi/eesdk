A battle can begin with conditions already in place: rain, Trick Room, a terrain, hazards on one side. Emerald
Expansion sets these with its `setstartingstatus` script command, or from a trainer's `startingStatus`. A mod sets them
from C# with [`BattleStart`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleStart.md#battlestart), and can also give battlers stat stages as they
switch in.

## Start the next battle with a field condition

Queue the conditions before the battle, from field-boundary work or a script function:

```csharp
game.RunAtFieldBoundary(ctx =>
    BattleStart.QueueStartingStatus(game, ctx, ["STARTING_STATUS_WEATHER_RAIN", "trickRoomTemporary"]));
```

Name each condition by its `STARTING_STATUS_` constant or by its member of `struct StartingStatuses`, such as
`weatherRain`. Most come in two forms: a permanent one, and a temporary one ending in `Temporary`, which lasts as long
as the condition normally does, such as five turns for a terrain. The game keeps them and applies them when the next
battle starts, as it does for the script command.

To set them inside a script instead, put a script function with `QueueStartingStatus` just before the `trainerbattle`;
see [trainer battles](Trainer-battles). For a trainer that always starts that way, set `startingStatus` in its row
([trainers](Trainers)).

## Give battlers stat stages

[`BattleStart.StatStages`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleStart.md#battlestartstatstagesexpansiongame-funcint-ireadonlydictionarybattlestat-int)
gives a battler stat stages when it comes in, at the start of the battle or as it switches in:

```csharp
BattleStart.StatStages(game, battler => battler == 1
    ? new Dictionary<BattleStat, int> { [BattleStat.Defense] = 7 }
    : null);
```

Your function is asked for each battler, 0 to 3, as it comes in, and returns its stages, 0 to 12 with 6 as normal, or
`null` to leave it alone. Each battler slot gets its stages once per battle. The stats you return replace what the battler
came in with; stats you leave out keep their stages, Baton Pass included.

Know its limits before you rely on it:

- **It needs the battle's end.** The record of which slots got their stages is cleared when
  [`BattleEnded`](Events#what-an-event-doesnt-see) is raised. After a battle that doesn't raise it, link battles
  among them, the slots that got stages get none in the next battle.

A function that throws, or returns a stage outside 0 to 12, stops the game.
