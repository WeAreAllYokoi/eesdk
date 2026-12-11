# TrainerTeams.cs

Source: `src/EmeraldExpansion.Sdk/Content/TrainerTeams.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

Trainer teams written as text, in the Showdown-style format of upstream's `src/data/trainers.party`.

## `TrainerTeams`

```csharp
public static class TrainerTeams
```

Turns team text into party member writers for a trainer's `party` list. Upstream reads the same format at build time
with `tools/trainerproc`; the SDK reads it while your mod loads.

**The format.** One Pokémon per block, with blocks separated by an empty line.

- The first line is the header, `Nickname (Species) (M) @ Item`. The nickname, the gender (`M` or `F`) and the item
  are optional.
- Then `Key: value` lines. The keys are `EVs`, `IVs`, `Ability`, `Level`, `Ball`, `Happiness`, `Nature`, `Shiny`,
  `Dynamax Level`, `Gigantamax` and `Tera Type`. A nature can also be written as `Adamant Nature`. Each key may
  appear once.
- Then up to four `- Move` lines. They must come after every key.

`EVs` and `IVs` are written as `252 HP / 4 Atk / 252 Spe`, with the stats `HP`, `Atk`, `Def`, `SpA`, `SpD` and `Spe`.
A stat left out keeps its default. `Shiny` and `Gigantamax` take `Yes` or `No`. `Ball` takes a number, or a name that
the build's descriptor knows.

**Names.** Names become constants the way trainerproc makes them. Letters are upper-cased, digits kept, apostrophes
dropped and anything else turned into an underscore: `Rock Tomb` is `MOVE_ROCK_TOMB`. A species name works a little
differently: apostrophes (`'` and `’`) and `%` are dropped, runs of other characters become one underscore, `♂` and
`♀` become `_M` and `_F`, and `é` is `E`. So `Mr. Mime` is `SPECIES_MR_MIME` and `Farfetch'd` is `SPECIES_FARFETCHD`. A
name that already starts with its prefix, such as `SPECIES_MR_MIME`, is used as it is.

**Defaults** are trainerproc's: level 100, all IVs 31, no EVs, a random gender, `NATURE_HARDY`, and a Dynamax level
of 10, `MAX_DYNAMAX_LEVEL`.

**Example:**

```csharp
const string team = """
    Geodude @ Oran Berry
    Level: 12
    Ability: Sturdy
    - Rock Tomb
    - Tackle

    Nosepass (M)
    Level: 15
    IVs: 0 Spe
    Adamant Nature
    - Rock Tomb
    - Block
    """;
var party = TrainerTeams.FromShowdown(team);   // checked now, while the mod loads
game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base("TRAINER_ROXANNE_1"),
    row => row.SetList("party", party), copies: [1]);
```

`copies: [1]` writes only the normal-difficulty row; see [trainers](https://github.com/WeAreAllYokoi/eesdk/wiki/Trainers#teams-for-each-difficulty).

### `TrainerTeams.FromShowdown(string)`

```csharp
public static IReadOnlyList<Action<IRowWriter>> FromShowdown(string text)
```

Reads team text into one party member writer per Pokémon, in order.

The format is checked here. Names are resolved later, when the registry composes content. A name the build doesn't
have then fails composition, and the game doesn't start. The message names your mod, the trainer and the missing
constant ("your-mod's trainers TRAINER_ROXANNE_1 cannot be composed: The build has no species named …").

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `string` | The team, in the format above. |

**Returns:** one writer per Pokémon, for `SetList("party", ...)` or [`TrainerRows.PartyPool`](TrainerRows.md#trainerrowspartypoolirowwriter-int-ireadonlylistactionirowwriter-poolruleset-poolpick-poolprune).

**Warnings.**

- It throws `ArgumentNullException` if `text` is null.
- It throws `FormatException`, with the line number, for a line not in the format: a duplicate key, a key after the
  moves, a fifth move, an unknown key, or a number out of range. `Level` is 1 to 100, `Happiness` and EVs 0 to 255,
  IVs 0 to 31, and `Dynamax Level` 0 to 10. A `Ball` number isn't range-checked.
- It also throws `FormatException` for a team with fewer than one or more than six Pokémon.
- A `Tags` line is refused. Set pool roles with [`TrainerRows.Tags`](TrainerRows.md#trainerrowstagsirowwriter-pooltag)
  instead.
- trainerproc swaps some species for a gendered or item-dependent form. The SDK doesn't, so name the form's species
  yourself.
- A `Ball` name is resolved through the build's descriptor when composing. If the descriptor doesn't know it, that
  throws `KeyNotFoundException` then, and the message says to give the ball as a number.
