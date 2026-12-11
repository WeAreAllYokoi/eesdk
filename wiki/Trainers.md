Trainers are content, rows of [`ExpansionContent.Trainers`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/ExpansionContent.md#expansioncontenttrainers),
so a mod changes one with `Patch` and adds one with `Add`, as in [content](Content). This guide covers what's
particular to trainers: their teams, party pools, difficulty and AI. To start a battle with a trainer from a script,
see [trainer battles](Trainer-battles).

## Give a trainer a new team

Write the team as text, in the Showdown-style format of Emerald Expansion's `trainers.party`, and turn it into the
trainer's `party` with [`TrainerTeams.FromShowdown`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerTeams.md#trainerteamsfromshowdownstring):

```csharp
const string team = """
    Geodude @ Oran Berry
    Level: 12
    Ability: Sturdy
    - Rock Tomb
    - Tackle

    Nosepass (M)
    Level: 15
    Adamant Nature
    - Rock Tomb
    - Block
    """;

var party = TrainerTeams.FromShowdown(team);
game.Content.Patch(ExpansionContent.Trainers, "TRAINER_ROXANNE_1",
    row => row.SetList("party", party), copies: [1]);
```

`copies: [1]` changes only the normal-difficulty row; see [teams for each difficulty](#teams-for-each-difficulty) for
why it matters.

`FromShowdown` checks the text when you call it, with the line number of any mistake, so call it while your mod loads,
as here, rather than inside the row function, which runs only when content is composed. Names, such as `Rock Tomb`
for `MOVE_ROCK_TOMB`, are looked up when content is composed, and a name the build doesn't have stops the start.
The [format](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerTeams.md#trainerteams) has every key and default. Unlike the game's own build
tool, the SDK doesn't swap in gendered or item-dependent forms, so name a form's species yourself.

For a member the text can't express, write it directly:
[`TrainerRows`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerRows.md#trainerrows) has `Ivs`, `Evs` and `Tags` for party members.

## Add a trainer

Copy the row from a trainer like yours, so its class, picture, music and text start from something that works:

```csharp
var rival = game.Content.Add(ExpansionContent.Trainers, "rival-ace", row => row
    .CopyFrom("TRAINER_ROXANNE_1")
    .WithAiFlags(AiFlag.SmartTrainer)
    .WithAce()
    .SetList("party", party));
```

The key, `your-mod-id:rival-ace`, names the trainer in scripts and other content, and its ID is fixed for the save as
for any added content. An added trainer gets the row on every difficulty, each copied from Roxanne's row for that
difficulty, or her normal row where that difficulty has none.

## Pick the team from a pool

A trainer can choose part of its party for each battle from a larger pool. Give it the pool and how many to send out:

```csharp
var pool = TrainerTeams.FromShowdown(sixPokemon);
game.Content.Patch(ExpansionContent.Trainers, "TRAINER_ROXANNE_1",
    row => row.PartyPool(3, pool, PoolRuleset.Basic), copies: [1]);
```

The [ruleset](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerRows.md#poolruleset) decides what may be picked. Mark a member's role, such as
the lead or the ace, with `Tags(PoolTag.Lead)` on that member. The picks are random; to make them repeatable, give the
pool a seed with [`TrainerPools.UseSeed`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerAi.md#trainerpoolsuseseedexpansiongame-funcguestcontext-uint).

## Teams for each difficulty

Every trainer has one row for each difficulty: easy, normal and hard, numbered 0, 1 and 2. The game uses the normal row
unless the difficulty var is bound and set, and then the row for that difficulty, as long as that row has a party.

Build 46 fills in only the normal rows: every easy and hard row is empty. That's why a write needs care:

- **A `Patch` changes every difficulty's row unless you pass `copies`.** It writes only the members you set, so on the
  empty easy and hard rows it gives the trainer a party and nothing else: no name, no class, no picture. The game then
  uses that half-empty row on those difficulties. Pass `copies: [1]` to change only the normal row.
- **To give a trainer a team for one difficulty,** copy its normal row into that difficulty's row first:

```csharp
var hardParty = TrainerTeams.FromShowdown(hardTeam);
game.Content.Patch(ExpansionContent.Trainers, "TRAINER_ROXANNE_1",
    row => row.CopyFrom("TRAINER_ROXANNE_1").SetList("party", hardParty), copies: [2]);
```

`CopyFrom` reads the hard row, finds it empty and takes the normal row instead, so the hard row starts as a full copy of
the normal one. It also counts every member as written by your mod, and conflicts are counted per trainer, not per
difficulty. So another mod that changes any part of this trainer, on any difficulty, clashes with yours, and for each
member you both write, the mod higher in the [load order](Load-order) keeps its value. If yours is
higher, your copy replaces everything the other mod wrote to the trainer.

To let the player choose, bind `B_VAR_DIFFICULTY` and set its var; see
[feature bindings](Feature-bindings). The var is saved with the game, so the player's choice lasts.

## How the trainer battles

A trainer's AI options are flags in its row. Add them with
[`WithAiFlags`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/TrainerRows.md#trainerrowswithaiflagsirowwriter-aiflag), which keeps the ones the
row has. [`AiFlag`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Content/AiFlag.md#aiflag) lists them. `WithAce` makes the last party member an ace,
which the trainer holds back until it's the only one left.

For AI of your own written in C#, a new AI flag with your own scoring, see [battle AI](Battle-AI).

## Trainers whose rows aren't used

Trainer content covers the base game's Hoenn trainers, `gTrainers`, and the trainers mods add. These have tables of
their own, and trainer content doesn't change them:

- the Battle Frontier's trainers, `gFacilityTrainers`, and those from record mixing and the e-Reader, kept in the save;
- Kanto's trainers, `gADMG_KantoTrainers`;
- battle partners, `gBattlePartners`.
