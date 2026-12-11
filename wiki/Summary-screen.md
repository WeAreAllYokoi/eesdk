The summary screen shows one Pokémon's details: its stats, moves, ability and memo. A mod can open the game's own
summary screen for a party Pokémon or one in the PC, through [`game.Summary`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Summary.md#gamesummary).

## Open it

```csharp
// The lead Pokémon's summary, without letting the player reorder its moves
var request = game.Summary.RequestParty(initialSlot: 0, allowMoveReordering: false);
```

- [`RequestParty`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Summary.md#gamesummaryrequestpartyint-bool) opens it on a party Pokémon. The player can
  scroll through the party, and, unless you say otherwise, reorder moves.
- [`RequestBox`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Summary.md#gamesummaryrequestboxint-int) opens it on a Pokémon in the PC, by box and
  position.

Each request waits until the field is idle, then opens the screen. When the player closes it, the SDK returns to the
field and finishes the request. Once it's done, a party request says which Pokémon the player looked at last. You can
call these from any thread. Your mod has one summary open at a time: a second request waits for the first.

[`Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Summary.md#gamesummaryrequirements) covers what both requests use, the box summary's
names included, so a build that lacks one is refused when you first get `game.Summary`.

To show the IV and EV pages of the skills screen, bind `P_FLAG_SUMMARY_SCREEN_IV_EV_INFO` and set its flag; see
[feature bindings](Feature-bindings).

## Choose what it offers

These options change the game's own summary screen. Set them through [configuration](Configuration):

| Option | Default | What it does |
|---|---|---|
| `P_SUMMARY_SCREEN_MOVE_RELEARNER` | `TRUE` | Start on a moves page opens the list of moves the Pokémon can relearn. |
| `P_SUMMARY_SCREEN_NATURE_COLORS` | `TRUE` | Stats the nature raises are red, and stats it lowers are blue. |
| `P_SUMMARY_SCREEN_RENAME` | `TRUE` | The player can rename their own Pokémon from the information page. Eggs can't be renamed. |
| `C_HIDE_CONTEST_DATA` | `FALSE` | `TRUE` hides the contest moves page here, and contest information in the move relearner. |
| `P_SHOW_DYNAMIC_TYPES` | `FALSE` | `TRUE` shows the current type of moves such as Hidden Power, here and when choosing a move in battle. |

Renaming and relearning aren't offered when you open the screen with `allowMoveReordering: false`.
