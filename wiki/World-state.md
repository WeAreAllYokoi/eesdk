World state is what the game holds about the player's adventure as it runs: where the player is, their party, money and
bag, the objects on the map, and what the frame is doing. The SDK reads all of it where the game keeps it, and lets a
mod change some of it at a safe moment.

## Read where the player is and what's around

| What | Where |
|---|---|
| The map and position | [`game.Location`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongamelocation) |
| The loaded map's type, music, weather and rules | [`game.MapHeader`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongamemapheader) |
| The player, the people and things on the map, and followers | [`game.ObjectEvents`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongameobjectevents) |
| The frame's callbacks, and whether a battle is on | [`game.Main`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongamemain) |
| Money, the bag, the player's name and ID, flags, vars and the PC boxes | [`game.State`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongamestate) |
| The save blocks | [`game.SaveBlocks`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongamesaveblocks) |

```csharp
var where = game.Location;
mod.Log.Info($"The player is on {where} with {game.State.Money} money.");
```

Reads don't call the game, so they cost it nothing. `game.Location` is a snapshot of the moment you read it.
`game.State` reads the game's memory live, so a later read through it sees later values, and off the game thread a
value can be changing as you read it. Read on the game thread, and get `game.State` again for each group of reads close
together, because the game moves its save blocks.

Require `sdk.world` in your manifest, and `sdk.party` too for `game.State`.

`game.State` is read-only: any write through it throws. To give the player an item, use a script's `GiveItem`, as the game does
([event scripts](Event-scripts)).

## The party

[`game.Party`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongameparty) is the party the game plays with, and
[`game.EnemyParty`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.World.md#expansiongameenemyparty) the opponent's in a battle:

```csharp
foreach (var mon in game.Party)
    if (mon.HasSpecies && !mon.IsEgg)
        mod.Log.Info($"{mon.SpeciesName} Lv{mon.Level}: {mon.Hp}/{mon.MaxHp} HP");
```

Each entry is a [`PartyMon`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/World/PartyMon.md#partymon), a copy decoded at that moment. To change a
Pokémon, edit its slot with [`Edit`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/World/Party.md#partyeditint-actionpokemonrecord), at a safe moment:

```csharp
game.RunAtFieldBoundary(ctx => game.Party.Edit(0, mon => mon.Heal()));
```

The edit is written back the way the game stores it, with a new checksum. Stats aren't worked out again for you: if
your change affects them, call the game's `CalculateMonStats` afterwards. Require `sdk.party` in your manifest.

To make new Pokémon, see [creating Pokémon](Creating-Pokémon). For the PC, see [storage](Storage).

## Change things at a safe moment

The game is always in the middle of something: a script, a menu, a battle, a warp. Changing its state then can leave
it carrying on with what it had before. So the SDK gives you one safe moment:
[`game.RunAtFieldBoundary`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext).

```csharp
game.RunAtFieldBoundary(ctx =>
{
    // The player is on the field, no script runs, controls aren't locked, and no battle is on
    game.Scripts.Run(ctx, "greeting");
});
```

The work runs at the start of the next frame when the field is idle, on the game thread, however many frames that
takes. Work queued earlier runs first. You can queue it from any thread, and from inside an event. A soft reset drops
work still waiting. Require `sdk.field-boundary` in your manifest.

The `ctx` it's given is what game calls need: [flags and vars](Flags-and-vars), scripts, teleports. It's valid only
while your work runs.

## Following Pokémon

The game's own following Pokémon are off by default.
[`game.Followers.Enable`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/World/Followers.md#gamepokemonfollowersenable) turns them on, and the game's
own follow, Poké Ball, talk, surf and warp code then runs. The [companion](Companion) guide covers a follower of your
own.
