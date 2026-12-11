# TrainerSlides.cs

Source: `src/EmeraldExpansion.Sdk/TrainerSlides.cs`. Namespace: `EmeraldExpansion.Sdk`.

Trainer slides: in a battle, the opposing trainer's portrait slides in with a message at a battle event. Get them from
[`ExpansionGame.TrainerSlides`](ExpansionGame.Scripts.md#expansiongametrainerslides).

## `GameTrainerSlides`

```csharp
public sealed class GameTrainerSlides
```

Trainer slides for mods. The build's own slide text tables are empty, so no trainer slides in until a mod gives it a
message:

- for one of the game's own events, with [`Register`](#gametrainerslidesregistercontentref-trainerslidekind-string-int-functrainerslidecontext-bool);
- or for a condition of your own, checked at the end of every turn, with
  [`RegisterCondition`](#gametrainerslidesregisterconditionstring-contentref-functrainerslidecontext-bool-string).

The game decides when a slide can play, as for its own: in trainer battles only, not in link battles, and only for the
opponents and your partner. Each of the game's events plays once per battler per battle; a trainer with both Pokémon in
a double battle speaks once for the two. Each custom condition plays once per battle.

The text is placed in memory when you register it and stays until the game closes. Register while your mod loads.

Every mod's registrations are weighed together: where two mods have a message for the same trainer and event, the mod
higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins.

**Example:**

```csharp
// While the mod loads
game.TrainerSlides.Register("TRAINER_ROXANNE_1", TrainerSlideKind.BeforeFirstTurn, "Show me what you've learned!");
game.TrainerSlides.RegisterCondition("roxanne-last-stand", "TRAINER_ROXANNE_1",
    slide => slide.Hp * 4 < slide.MaxHp, "Not yet... I won't give up!");
```

### `GameTrainerSlides.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What trainer slides need from the build: `ADMG_GetRegisteredTrainerSlide` and `FreeBattleResources`; the symbols
`gBattleMons`, `gCurrentMove` and `gBattlerAttacker`; the fields `BattlePokemon.hp` and `BattlePokemon.maxHP`; and the
constants `TRAINER_SLIDE_ADMG_CUSTOM` and `TRAINER_SLIDE_BEFORE_FIRST_TURN`. They're checked when you get
[`ExpansionGame.TrainerSlides`](ExpansionGame.Scripts.md#expansiongametrainerslides).

Read-only.

### `GameTrainerSlides.PlayedThisBattle`

```csharp
public IReadOnlyCollection<string> PlayedThisBattle { get; }
```

The keys of your mod's custom conditions that have played this battle. It's emptied when the battle's resources are
freed. Each read is a copy of the set at that moment.

Read-only.

### `GameTrainerSlides.Register(ContentRef, TrainerSlideKind, string, int?, Func<TrainerSlideContext, bool>?)`

```csharp
public void Register(ContentRef trainer, TrainerSlideKind kind, string text, int? difficulty = null, Func<TrainerSlideContext, bool>? when = null)
```

Gives a trainer a message for one of the game's slide events. The game still decides whether the event happened, such
as a first critical hit.

`when` narrows that further. The game asks it each time it checks whether the trainer has a message for the event,
which can be before its own condition is met, and twice when the slide plays. When `when` returns `false`, your mod
gives no message, and the event stays unplayed for later.

| Parameter | Type | Meaning |
|---|---|---|
| `trainer` | `ContentRef` | The trainer: one of the build's by name, such as `TRAINER_ROXANNE_1`, or by number, or an added trainer by key. |
| `kind` | `TrainerSlideKind` | The event. See [`TrainerSlideKind`](#trainerslidekind). |
| `text` | `string` | The message, in game text. |
| `difficulty` | `int?` | A `DIFFICULTY_*` value, to apply only at that difficulty; `null` for every difficulty. |
| `when` | `Func<TrainerSlideContext, bool>?` | A further condition, or `null` for none. See [`TrainerSlideContext`](#trainerslidecontext). |

**Default:** `difficulty` and `when` are `null`.

Of every mod's messages for the trainer and event, one for the current difficulty comes before one for every difficulty,
then the mod higher in the load order wins (within one mod, the message registered first). Only that one's `when` is
asked, once.

**Warnings.**

- Throws `ArgumentException` for text the game's encoding can't write, `NotSupportedException` if the build has no
  constant for the event or no text encoding, and `ArgumentNullException` if `text` is null.
- A trainer the build doesn't know throws `KeyNotFoundException`, and what `when` throws stops the game, blamed on your
  mod. Both happen inside the battle, when the game asks.

### `GameTrainerSlides.RegisterCondition(string, ContentRef, Func<TrainerSlideContext, bool>, string)`

```csharp
public void RegisterCondition(string key, ContentRef trainer, Func<TrainerSlideContext, bool> when, string text)
```

A slide of your own. At the end of every turn, after the game's own end-of-turn slides, `when` is asked for each of the
trainer's battlers. Of every mod's conditions for the trainer, the first that holds and hasn't played this battle
slides the trainer in with its text, taken in load order, the mod highest in it first (within one mod, the condition
registered first).

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `string` | The condition's name in your mod. It plays once per battle. |
| `trainer` | `ContentRef` | The trainer. |
| `when` | `Func<TrainerSlideContext, bool>` | The condition. |
| `text` | `string` | The message, in game text. |

**Warnings.**

- Throws `ArgumentNullException` if `key`, `when` or `text` is null, `ArgumentException` if `key` is empty or white
  space or the text can't be written, and `InvalidOperationException` if your mod already has a condition with this
  key.
- As for [`Register`](#gametrainerslidesregistercontentref-trainerslidekind-string-int-functrainerslidecontext-bool),
  an unknown trainer or a throwing condition stops the game inside the battle.

## `TrainerSlideContext`

```csharp
public sealed class TrainerSlideContext
```

The battle a slide's condition sees. It's good only while the condition runs: read state, and change nothing.

### `TrainerSlideContext.Guest`

```csharp
public GuestContext Guest { get; }
```

The game thread's context, for other reads.

Read-only.

### `TrainerSlideContext.Battler`

```csharp
public int Battler { get; }
```

The battler whose trainer would speak.

Read-only.

### `TrainerSlideContext.Trainer`

```csharp
public uint Trainer { get; }
```

The trainer's ID, as the game passes it.

Read-only.

### `TrainerSlideContext.Kind`

```csharp
public TrainerSlideKind? Kind { get; }
```

The game's event being checked, or `null` for a custom condition.

Read-only.

### `TrainerSlideContext.Hp`

```csharp
public uint Hp { get; }
```

The battler's HP now.

Read-only.

### `TrainerSlideContext.MaxHp`

```csharp
public uint MaxHp { get; }
```

The battler's maximum HP.

Read-only.

### `TrainerSlideContext.CurrentMove`

```csharp
public uint CurrentMove { get; }
```

The move being used, `gCurrentMove`.

Read-only.

### `TrainerSlideContext.Attacker`

```csharp
public int Attacker { get; }
```

The attacking battler, `gBattlerAttacker`.

Read-only.

## `TrainerSlideKind`

```csharp
public enum TrainerSlideKind
```

The game's slide events, its `enum TrainerSlideType`. The SDK's numbers aren't the game's: each value maps to the
build's constant by name.

An "attacker" event speaks for the trainer whose Pokémon did it, a "defender" or "self" event for the trainer whose
Pokémon it happened to, and an "opponent" event for the foe of the Pokémon involved.

| Value | Number | Meaning |
|---|---|---|
| `BeforeFirstTurn` | 0 | The battle's opening message (`TRAINER_SLIDE_BEFORE_FIRST_TURN`). |
| `DefenderTakesFirstCriticalHit` | 1 | The trainer's Pokémon takes the first critical hit (`TRAINER_SLIDE_DEFENDER_TAKES_FIRST_CRITICAL_HIT`). |
| `AttackerLandsFirstCriticalHit` | 2 | The trainer's Pokémon lands the first critical hit (`TRAINER_SLIDE_ATTACKER_LANDS_FIRST_CRITICAL_HIT`). |
| `DefenderTakesFirstSuperEffectiveHit` | 3 | The trainer's Pokémon takes the first super-effective hit (`TRAINER_SLIDE_DEFENDER_TAKES_FIRST_SUPER_EFFECTIVE_HIT`). |
| `DefenderTakesFirstStabMove` | 4 | The trainer's Pokémon takes the first same-type-bonus move (`TRAINER_SLIDE_DEFENDER_TAKES_FIRST_STAB_MOVE`). |
| `DefenderLosesFirstMon` | 5 | The trainer's first Pokémon faints (`TRAINER_SLIDE_DEFENDER_LOSES_FIRST_MON`). |
| `DefenderTakesFirstIneffective` | 6 | A move doesn't affect the trainer's Pokémon (`TRAINER_SLIDE_DEFENDER_TAKES_FIRST_INEFFECTIVE`). |
| `SelfLastSwitchIn` | 7 | The trainer sends out their last Pokémon (`TRAINER_SLIDE_SELF_LAST_SWITCHIN`). |
| `SelfLastHalfHp` | 8 | The trainer's last Pokémon falls to half HP (`TRAINER_SLIDE_SELF_LAST_HALF_HP`). |
| `SelfLastLowHp` | 9 | The trainer's last Pokémon falls to low HP (`TRAINER_SLIDE_SELF_LAST_LOW_HP`). |
| `SelfMegaEvolution` | 10 | Before the trainer's Pokémon Mega Evolves or Ultra Bursts (`TRAINER_SLIDE_SELF_MEGA_EVOLUTION`). |
| `SelfZMove` | 11 | Before the trainer's Pokémon uses a Z-Move (`TRAINER_SLIDE_SELF_Z_MOVE`). |
| `SelfDynamax` | 12 | Before the trainer's Pokémon Dynamaxes (`TRAINER_SLIDE_SELF_DYNAMAX`). |
| `SelfTera` | 13 | Before the trainer's Pokémon Terastallizes (`TRAINER_SLIDE_SELF_TERA`). |
| `AttackerLandsFirstSuperEffectiveHit` | 14 | The trainer's Pokémon lands the first super-effective hit (`TRAINER_SLIDE_ATTACKER_LANDS_FIRST_SUPER_EFFECTIVE_HIT`). |
| `AttackerLandsFirstStabMove` | 15 | The trainer's Pokémon lands the first same-type-bonus move (`TRAINER_SLIDE_ATTACKER_LANDS_FIRST_STAB_MOVE`). |
| `AttackerFaintsFirstMon` | 16 | The trainer's Pokémon knocks out the first foe (`TRAINER_SLIDE_ATTACKER_FAINTS_FIRST_MON`). |
| `AttackerLandsFirstIneffective` | 17 | A move doesn't affect the foe's Pokémon (`TRAINER_SLIDE_ATTACKER_LANDS_FIRST_INEFFECTIVE`). |
| `OpponentLastSwitchIn` | 18 | The foe sends out their last Pokémon (`TRAINER_SLIDE_OPPONENT_LAST_SWITCHIN`). |
| `OpponentLastHalfHp` | 19 | The foe's last Pokémon falls to half HP (`TRAINER_SLIDE_OPPONENT_LAST_HALF_HP`). |
| `OpponentLastLowHp` | 20 | The foe's last Pokémon falls to low HP (`TRAINER_SLIDE_OPPONENT_LAST_LOW_HP`). |
| `OpponentMegaEvolution` | 21 | Before the foe's Pokémon Mega Evolves (`TRAINER_SLIDE_OPPONENT_MEGA_EVOLUTION`). |
| `OpponentZMove` | 22 | Before the foe's Pokémon uses a Z-Move (`TRAINER_SLIDE_OPPONENT_Z_MOVE`). |
| `OpponentDynamax` | 23 | Before the foe's Pokémon Dynamaxes (`TRAINER_SLIDE_OPPONENT_DYNAMAX`). |
| `OpponentTera` | 24 | Before the foe's Pokémon Terastallizes (`TRAINER_SLIDE_OPPONENT_TERA`). |
