# BattleRecords.cs

Source: `src/EmeraldExpansion.Sdk/Battles/BattleRecords.cs`. Namespace: `EmeraldExpansion.Sdk.Battles`.

Records a battle for a game server as it runs: every trainer's party, abilities, trainers and singles/doubles at its first turn
boundary (at its end if it never reaches one), every turn's weather, choices, order and battler states, and the outcome.
The finished record goes to the server once, as JSON and a Showdown battle log, when the battle ends. Get it from
[`ExpansionGame.BattleRecords`](../ExpansionGame.World.md). Nothing is recorded when no server attached its
battle-records service, as a single-player host never does; a link battle is recorded by its parent game only, and the
first turn boundary decides which game that is by calling `IsLinkMaster`, whose link state already exists then, or, when
the layout has the constant, by its `BATTLE_TYPE_IS_MASTER` bit in the live `gBattleTypeFlags`, which battle init sets
after `BattleStarted`; hence the decision waits for that boundary. `IsLinkMaster` is a required function of the
capability, so a build cannot pass the check and then drop every link battle. A link battle that ends before that boundary records nothing on either game, and
a link error (`CB2_LinkError`) drops the capture instead of saving half a match. A machine runs one battle at a time: a
new battle that starts while an earlier capture is still active replaces it, with a warning that the earlier battle's
record was dropped. A server that runs several players' games in one process keeps each battle's record with the
machine it runs on.

## `GameBattleRecords`

```csharp
public sealed class GameBattleRecords
```

A battle is recorded when its kind (`link`, `trainer` or `wild`) is one the server records, or when a request accepts
it.

### `GameBattleRecords.Request(Func<BattleInfo, bool>)`

```csharp
public void Request(Func<BattleInfo, bool> wanted)
```

Asks for every battle `wanted` accepts to be recorded for the game server, whatever kinds the server records itself.
The record says why it was kept: `mod:<your mod id>`. Nothing is recorded without a server's battle-records service,
so this does nothing in single player.

| Parameter | Type | Meaning |
|---|---|---|
| `wanted` | `Func<BattleInfo, bool>` | Run on the game thread at the start of a battle with where and what kind it is. |

**Warnings.** Throws `ArgumentNullException` if `wanted` is null.

## What a record holds

A finished battle is saved once, as JSON (`camelCase`) and as a Showdown battle log. `sides.p1` holds the player's and
their partner trainer's parties, `sides.p2` the two opponents'; every Pokémon carries the `trainer` its party belongs to
(`player`, `partner`, `opponentA` or `opponentB`) and its party `slot`. A game's battlers share a party unless a partner
trainer or a second opponent joins, so a link multi battle can have four teams. Each party is read slot by slot up to
`PARTY_SIZE`, not by `gPartiesCount` (a link battle never works out the opponent's count): the first slot with no species
ends that party.

Besides the battlers' own states, each entry in `turns` and the `finalState` carry the parties' HP and party slots,
which the log needs to show damage, faints and switches:

| Field | Shape | Meaning |
|---|---|---|
| `partyHp` | `{"player":[hp, ...], "opponentA":[hp, ...], ...}` | Each trainer party's current HP, one entry per party slot, read at the turn boundary before that turn's moves; at the battle's end in `finalState`. Only the trainers in use have an entry. |
| `active` | `[{"battler":0, "trainer":"player", "slot":0}, ...]` | Which trainer's party slot each battler has active (`gBattlerPartyIndexes`, with the trainer `GetBattlerTrainer` gives). |

A turn's `choices` entry holds `battler`, `action`, `move`, `moveName`, `moveSlot`, `target`, `switchTo` and `usedMove`.
`move` is the move the battler chose, read from its `gChosenMoveByBattler` entry: the game fills that for every battler,
the AI's included, before it orders the turn, and build 46 stores each entry as 4 bytes. `moveSlot` is the slot in the
battler's moveset the game chose (`gBattleStruct->chosenMovePositions`), or -1 when the choice is not a move. A trainer
is written by its `TRAINER_` constant, by its layout `TRAINER_PARTNER_*` constant when it is a partner (stored as
`MAX_TRAINERS_COUNT + partner`, so the trainer table has no entry for it), or, for a trainer a mod added, by the content key that got its id
(`mod-id:name`). `trainers` names the partner trainer first when the battle has one (`gPartnerTrainerId`, while
`BATTLE_TYPE_INGAME_PARTNER` is set), then the opponents; build 46 stores `0xFFFF` in the second-opponent field to mean
no trainer, so `0` and `0xFFFF` are left out.

An egg in a party stays in the JSON with `"egg": true` and no moves, stats or names; it is left out of the Showdown team
and of every log line. A benched Pokémon's ability is its own: the stored record's ability slot (`abilityNum`) is
resolved through its species' ability list. A battler's in-battle ability is recorded separately in its state for the
turn, as `gBattleMons` has it then.

The Showdown log compares consecutive boundaries. After a turn's moves it writes `|-damage|POS: Species|HP/MAX` (or
`|-heal|`) for every party Pokémon whose HP changed, and `|faint|POS: Species` when it reached 0, with a fainted
Pokémon's HP written as `0 fnt`; `POS` is the position it was active in during that turn. The `finalState` supplies the
last turn's changes, so a final faint comes before `|win|`.

A battler's party slot (and trainer), not its species name, decides a switch: the boundary after a turn shows the slot
the battler has then, so a transformation is not a switch and two Pokémon of the same species are told apart. A switch
a battler chose for a turn (a non-move choice whose `switchTo` is the slot it has after the turn) is written in that
turn's order, between `|turn|N` and `|turn|N+1`, showing the HP the incoming Pokémon had when it came in (its party HP
at the start of the turn), so damage it takes later in the turn follows as its own line. A replacement for a Pokémon that
fainted goes after the faint and before the next `|turn|`. Opening switch-ins are before `|turn|1`. A battler whose
Pokémon faints during a turn is not written as moving when an earlier battler in the turn order had chosen it as its
target; one that moved before fainting keeps its move. Switches caused by a move (U-turn, Baton Pass) or forced by one
(Roar, Whirlwind) are written as plain switches after the turn's moves.

There is no team preview: the JSON holds the teams, so the log has no `|poke|` lines. The result line is `|win|p1` for a
win, `|win|p2` for a loss or the player forfeiting, and `|tie` for a draw. Running away (including a teleport or a
Safari battle with no balls left), catching the Pokémon, and an outcome the SDK does not know have no result line.

Pokémon details carry no gender (`Mewtwo, L100`): the recorder does not know it, and Showdown allows leaving it out.
