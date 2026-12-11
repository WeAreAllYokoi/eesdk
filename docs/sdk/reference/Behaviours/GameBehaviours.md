# GameBehaviours.cs

Source: `src/EmeraldExpansion.Sdk/Behaviours/GameBehaviours.cs`. Namespace: `EmeraldExpansion.Sdk.Behaviours`.

Gameplay behaviour written in C#: what an ability or held item does, an evolution method of your own, changes to
damage, type effectiveness and accuracy, and changes to how the AI scores moves.
[Behaviours](https://github.com/WeAreAllYokoi/eesdk/wiki/Behaviours) walks through each one.

## `AbilityEvent`

```csharp
public sealed record AbilityEvent
```

One call from the game's ability dispatch, `AbilityBattleEffects`, to an
[`IAbilityBehaviour`](#iabilitybehaviour).

### `AbilityEvent(string, int, int, uint, uint, bool)`

```csharp
public AbilityEvent(string Case, int CaseId, int Battler, uint Ability, uint Move, bool ShouldTrigger)
```

Describes the event. The SDK makes these from the game's arguments; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Case` | `string` | Which event it is, by the game's `enum AbilityEffect` name. |
| `CaseId` | `int` | The same event as a number. |
| `Battler` | `int` | The battler whose ability it is, 0 to 3. |
| `Ability` | `uint` | The ability's ID. |
| `Move` | `uint` | The move involved, or 0. |
| `ShouldTrigger` | `bool` | The game's `shouldAbilityTrigger` argument. |

### `AbilityEvent.Case`

```csharp
public string Case { get; init; }
```

Which event it is, by the game's `enum AbilityEffect` name: `ABILITYEFFECT_ON_SWITCHIN`, `ABILITYEFFECT_ENDTURN` and so
on. If the build's descriptor doesn't name the value, it's `case-<number>`.

Set when the object is created (`init`), read-only after that.

### `AbilityEvent.CaseId`

```csharp
public int CaseId { get; init; }
```

The event's `enum AbilityEffect` value.

Set when the object is created (`init`), read-only after that.

### `AbilityEvent.Battler`

```csharp
public int Battler { get; init; }
```

The battler whose ability it is, 0 to 3. Pass it to
[`Battle.Battler`](BattlerState.md#battlebattlerint) to read or change that battler.

Set when the object is created (`init`), read-only after that.

### `AbilityEvent.Ability`

```csharp
public uint Ability { get; init; }
```

The ability's ID: the battler's effective ability, as the game resolved it before calling the dispatch.

Set when the object is created (`init`), read-only after that.

### `AbilityEvent.Move`

```csharp
public uint Move { get; init; }
```

The move the event involves, or 0 when there isn't one.

Set when the object is created (`init`), read-only after that.

### `AbilityEvent.ShouldTrigger`

```csharp
public bool ShouldTrigger { get; init; }
```

The game's `shouldAbilityTrigger` argument to `AbilityBattleEffects`.

Set when the object is created (`init`), read-only after that.

## `AccuracyQuery`

```csharp
public sealed record AccuracyQuery
```

An accuracy calculation, passed to
[`IBattleModifier.ModifyAccuracy`](#ibattlemodifiermodifyaccuracyaccuracyquery-uint).

### `AccuracyQuery(int, int, uint)`

```csharp
public AccuracyQuery(int Attacker, int Defender, uint Move)
```

Describes the calculation. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Attacker` | `int` | The attacking battler. |
| `Defender` | `int` | The defending battler. |
| `Move` | `uint` | The move. |

### `AccuracyQuery.Attacker`

```csharp
public int Attacker { get; init; }
```

The attacking battler, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `AccuracyQuery.Defender`

```csharp
public int Defender { get; init; }
```

The defending battler, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `AccuracyQuery.Move`

```csharp
public uint Move { get; init; }
```

The move's ID.

Set when the object is created (`init`), read-only after that.

## `AiScoreQuery`

```csharp
public sealed record AiScoreQuery
```

One of the AI's move scores, passed to [`IAiScorer.AdjustScore`](#iaiscoreradjustscoreaiscorequery-int).

### `AiScoreQuery(int, int, uint, int)`

```csharp
public AiScoreQuery(int Attacker, int Defender, uint Move, int MoveIndex)
```

Describes the score. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Attacker` | `int` | The AI battler. |
| `Defender` | `int` | The target the move was scored against. |
| `Move` | `uint` | The move. |
| `MoveIndex` | `int` | The move's slot, 0 to 3. |

### `AiScoreQuery.Attacker`

```csharp
public int Attacker { get; init; }
```

The AI battler choosing a move, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `AiScoreQuery.Defender`

```csharp
public int Defender { get; init; }
```

The target the AI scored the move against, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `AiScoreQuery.Move`

```csharp
public uint Move { get; init; }
```

The move's ID.

Set when the object is created (`init`), read-only after that.

### `AiScoreQuery.MoveIndex`

```csharp
public int MoveIndex { get; init; }
```

The move's slot in the AI battler's moveset, 0 to 3.

Set when the object is created (`init`), read-only after that.

## `BehaviourTarget`

```csharp
public readonly record struct BehaviourTarget
```

What a battle modifier or AI scorer is claimed for: an ability, a held item or a move. Make one with
[`Ability`](#behaviourtargetabilitycontentref), [`Item`](#behaviourtargetitemcontentref) or
[`Move`](#behaviourtargetmovecontentref).

### `BehaviourTarget(string, ContentRef)`

```csharp
public BehaviourTarget(string Kind, ContentRef Content)
```

Makes a target from a registry kind and content. The three factory methods are simpler.

| Parameter | Type | Meaning |
|---|---|---|
| `Kind` | `string` | The registry kind: [`GameBehaviours.Abilities`](#gamebehavioursabilities), [`Items`](#gamebehavioursitems) or [`Moves`](#gamebehavioursmoves). |
| `Content` | `ContentRef` | The content: a base-game name, a key a mod adds, or an ID. |

### `BehaviourTarget.Kind`

```csharp
public string Kind { get; init; }
```

The registry kind: `abilities`, `items` or `moves`.

Set when the object is created (`init`), read-only after that.

### `BehaviourTarget.Content`

```csharp
public ContentRef Content { get; init; }
```

The ability, item or move.

Set when the object is created (`init`), read-only after that.

### `BehaviourTarget.Ability(ContentRef)`

```csharp
public static BehaviourTarget Ability(ContentRef ability)
```

Targets an ability.

| Parameter | Type | Meaning |
|---|---|---|
| `ability` | `ContentRef` | A base name such as `ABILITY_LEVITATE`, a key a mod adds, or an ID. |

**Returns:** the target.

### `BehaviourTarget.Item(ContentRef)`

```csharp
public static BehaviourTarget Item(ContentRef item)
```

Targets a held item.

| Parameter | Type | Meaning |
|---|---|---|
| `item` | `ContentRef` | A base name such as `ITEM_LEFTOVERS`, a key a mod adds, or an ID. |

**Returns:** the target.

### `BehaviourTarget.Move(ContentRef)`

```csharp
public static BehaviourTarget Move(ContentRef move)
```

Targets a move.

| Parameter | Type | Meaning |
|---|---|---|
| `move` | `ContentRef` | A base name such as `MOVE_HOWL`, a key a mod adds, or an ID. |

**Returns:** the target.

## `DamageQuery`

```csharp
public sealed record DamageQuery
```

A damage or type effectiveness calculation, passed to
[`IBattleModifier.ModifyDamage`](#ibattlemodifiermodifydamagedamagequery-int) and
[`ModifyTypeEffectiveness`](#ibattlemodifiermodifytypeeffectivenessdamagequery-uint).

### `DamageQuery(int, int, uint, uint, bool, bool)`

```csharp
public DamageQuery(int Attacker, int Defender, uint Move, uint MoveType, bool IsCritical, bool ForAi)
```

Describes the calculation. The SDK makes these from the game's `DamageContext`; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Attacker` | `int` | The attacking battler. |
| `Defender` | `int` | The defending battler. |
| `Move` | `uint` | The move. |
| `MoveType` | `uint` | The move's type in this use. |
| `IsCritical` | `bool` | Whether the hit is critical. |
| `ForAi` | `bool` | Whether this is the AI's estimate rather than a real hit. |

### `DamageQuery.Attacker`

```csharp
public int Attacker { get; init; }
```

The attacking battler, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `DamageQuery.Defender`

```csharp
public int Defender { get; init; }
```

The defending battler, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `DamageQuery.Move`

```csharp
public uint Move { get; init; }
```

The move's ID.

Set when the object is created (`init`), read-only after that.

### `DamageQuery.MoveType`

```csharp
public uint MoveType { get; init; }
```

The move's type in this use, as the game's damage calculation has it. That can differ from the type in the move's
own data.

Set when the object is created (`init`), read-only after that.

### `DamageQuery.IsCritical`

```csharp
public bool IsCritical { get; init; }
```

Whether the hit is critical.

Set when the object is created (`init`), read-only after that.

### `DamageQuery.ForAi`

```csharp
public bool ForAi { get; init; }
```

`true` when the AI is estimating damage to choose a move, through `CalculateMoveDamageVars` or a context the game
marked as an AI calculation. `false` for a real hit. Use it to keep logging or side effects to real hits.

Set when the object is created (`init`), read-only after that.

## `EvolutionQuery`

```csharp
public sealed record EvolutionQuery
```

One evolution check, passed to [`IEvolutionMethod.Matches`](#ievolutionmethodmatchesevolutionquery).

### `EvolutionQuery(uint, string, uint, int, uint, uint, uint, uint, bool, uint)`

```csharp
public EvolutionQuery(uint Pokemon, string Mode, uint Species, int Level, uint HeldItem, uint EvolutionItem, uint Parameter, uint TargetSpecies, bool Evolving, uint ModeArgument)
```

Describes the check. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Pokemon` | `uint` | The address of the `struct Pokemon`. |
| `Mode` | `string` | The game's `enum EvolutionMode` name. |
| `Species` | `uint` | The Pokémon's species. |
| `Level` | `int` | Its level. |
| `HeldItem` | `uint` | Its held item. |
| `EvolutionItem` | `uint` | The item being used, in the item modes. |
| `Parameter` | `uint` | The evolution row's `param`. |
| `TargetSpecies` | `uint` | The row's target species. |
| `Evolving` | `bool` | Whether the game is evolving it now or only checking. |
| `ModeArgument` | `uint` | What the mode passes in the game's `evolutionItem` argument. |

### `EvolutionQuery.Pokemon`

```csharp
public uint Pokemon { get; init; }
```

The address of the Pokémon being checked, a `struct Pokemon`.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.Mode`

```csharp
public string Mode { get; init; }
```

Why the game is checking, by its `enum EvolutionMode` name:

- `EVO_MODE_NORMAL`: a level-up check in the overworld, from the party menu or a Rare Candy.
- `EVO_MODE_BATTLE_SPECIAL`: after a battle, for every party Pokémon, whether or not it levelled up.
- `EVO_MODE_BATTLE_ONLY`: after a battle, for a Pokémon that levelled up and had no evolution in
  `EVO_MODE_BATTLE_SPECIAL`.
- `EVO_MODE_ITEM_USE`: an item is being used on it. `EVO_MODE_ITEM_CHECK` checks whether one could be.
- `EVO_MODE_TRADE`: a trade.
- `EVO_MODE_SCRIPT_TRIGGER`: an event script asked.

A level-up method should usually match in both `EVO_MODE_NORMAL` and `EVO_MODE_BATTLE_ONLY`.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.Species`

```csharp
public uint Species { get; init; }
```

The Pokémon's species.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.Level`

```csharp
public int Level { get; init; }
```

The Pokémon's level, or 0 for a Pokémon whose record carries no level (one in the PC rather than the party).

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.HeldItem`

```csharp
public uint HeldItem { get; init; }
```

The Pokémon's held item, or 0.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.EvolutionItem`

```csharp
public uint EvolutionItem { get; init; }
```

The item being used, in `EVO_MODE_ITEM_USE` and `EVO_MODE_ITEM_CHECK`. It's 0 in every other mode.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.Parameter`

```csharp
public uint Parameter { get; init; }
```

The evolution row's `param`: whatever number the row gives the method, such as a level or an item.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.TargetSpecies`

```csharp
public uint TargetSpecies { get; init; }
```

The species the row evolves into.

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.Evolving`

```csharp
public bool Evolving { get; init; }
```

`true` when the game is evolving the Pokémon now (`DO_EVO`), `false` when it's only checking (`CHECK_EVO`).

Set when the object is created (`init`), read-only after that.

### `EvolutionQuery.ModeArgument`

```csharp
public uint ModeArgument { get; init; }
```

The raw value the game passed in `GetEvolutionTargetSpecies`'s `evolutionItem` argument, whose meaning depends on the
mode:

- the item, in the item modes;
- the Pokémon's party index, 0 to 5, in `EVO_MODE_BATTLE_SPECIAL`;
- in `EVO_MODE_BATTLE_ONLY`, `gLeveledUpInBattle`: one bit for each party Pokémon that levelled up in the battle,
  with this one's bit already cleared;
- the script's trigger, `VAR_0x8005`, in `EVO_MODE_SCRIPT_TRIGGER`;
- 0 otherwise.

Set when the object is created (`init`), read-only after that.

## `GameBehaviours`

```csharp
public static class GameBehaviours
```

Claims gameplay behaviour for a piece of content.

Each claim is for one ability, held item or move, named by its registry identity: a base-game name, a key a mod adds,
or an ID. It's never named by the game's narrow effect numbers, so a held item is chosen by its item ID, not its
1-byte hold effect.

**Claims.** Make claims in your mod's `Load`. When several mods claim the same content, the mod higher in the [load
order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins, and the host logs the conflict. The claims are resolved to IDs as the
game starts. A claim for content the game doesn't have (an unknown name, or a key no mod added) is logged as never
applying. A content's ID and each of its names claim the same thing, so `ITEM_BLACKGLASSES`, `ITEM_BLACK_GLASSES` and
item 440 compete for one claim.

**Untouched otherwise.** The game's functions are hooked only for kinds of behaviour that some mod claims. A battler,
item or move nobody claims runs exactly the game's own code. The hooks read game memory without costing cycles, and
the only thing they write is a provider's result, where the game reads it. Each hook is a wrap of a game function, so a
call site where the compiler inlined that function doesn't reach it, as explained in
[Mod lifecycle](https://github.com/WeAreAllYokoi/eesdk/wiki/Mod-lifecycle).

**Failures.** Before a provider runs, the game's state is copied. If the provider throws, there are two outcomes:

- If it only changed RAM or native memory, the copy is put back exactly. The claim is retired, with the fault
  recorded, and the next claim on the same content is called instead. With no claim left, the game's own behaviour
  runs.
- If it ran game code, touched the hardware or allocated native memory before it threw, that can't be undone. The
  game stops, naming the mod.

**Reproducible.** If the behaviour must replay identically, as tests and link play need, read game state and draw
random numbers from the game's own `Random`. Nothing stops an offline mod from using other sources.

**Example:**

```csharp
var overclock = game.Content.Add(ExpansionContent.Abilities, "overclock",
    row => row.CopyFrom("ABILITY_RUN_AWAY").SetText("name", "OVERCLOCK"));
GameBehaviours.Ability(mod, ContentRef.Added(overclock), new Overclock());

sealed class Overclock : IAbilityBehaviour
{
    // Speed +1 when the battler switches in; the game handles every other event.
    public uint? OnEvent(AbilityEvent e)
    {
        if (e.Case != "ABILITYEFFECT_ON_SWITCHIN") return null;
        var battler = Battle.Battler(e.Battler);
        if (battler.StatStage(BattleStat.Speed) == 6) battler.SetStatStage(BattleStat.Speed, 7);
        return 0;
    }
}
```

### `GameBehaviours.Abilities`

```csharp
public const string Abilities = "abilities"
```

The ability registry kind.

Read-only.

### `GameBehaviours.Items`

```csharp
public const string Items = "items"
```

The item registry kind.

Read-only.

### `GameBehaviours.Moves`

```csharp
public const string Moves = "moves"
```

The move registry kind.

Read-only.

### `GameBehaviours.FirstModEvolutionMethod`

```csharp
public const ushort FirstModEvolutionMethod = 32768
```

The first evolution method number that mods get, `0x8000`. The game's own methods are far below it, and `0xFFFF`
ends a species' list of evolution rows.

Read-only.

### `GameBehaviours.Ability(Mod, ContentRef, IAbilityBehaviour)`

```csharp
public static void Ability(Mod mod, ContentRef ability, IAbilityBehaviour behaviour)
```

Claims an ability's events. From then on, every time a battler with that ability reaches one of the game's ability
events, `behaviour` is called first.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The claiming mod. |
| `ability` | `ContentRef` | The ability: a base name, a key a mod adds, or an ID. |
| `behaviour` | `IAbilityBehaviour` | What the ability does. |

**When it fires:** through `AbilityBattleEffects`, from the start of the game. Claim it in `Load`.

### `GameBehaviours.HeldItem(Mod, ContentRef, IHeldItemBehaviour)`

```csharp
public static void HeldItem(Mod mod, ContentRef item, IHeldItemBehaviour behaviour)
```

Claims a held item's events. From then on, every time the game's item dispatch runs for a battler holding that item,
`behaviour` is called first. For the berry and Fling timings, the game reads the last used item rather than the held
one, and so does the SDK when the build has `gLastUsedItem`.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The claiming mod. |
| `item` | `ContentRef` | The item: a base name, a key a mod adds, or an ID. |
| `behaviour` | `IHeldItemBehaviour` | What the item does. |

**When it fires:** through `ItemBattleEffects`, from the start of the game.

### `GameBehaviours.Modifier(Mod, BehaviourTarget, IBattleModifier)`

```csharp
public static void Modifier(Mod mod, BehaviourTarget target, IBattleModifier modifier)
```

Claims changes to damage, type effectiveness and accuracy for an ability, a held item or a move.

A modifier applies while its target takes part in the calculation: the move being used, or the attacker's or
defender's ability or held item. It runs after the game has computed its own value, and gets that value to change.
When several claimed targets take part, their modifiers run in this order, each getting the previous one's result: the
move, the attacker's ability, the attacker's item, the defender's ability, the defender's item. A claim runs at most
once per calculation, even if the attacker and defender share the ability or item. A modifier that cares which side
it's on has to check that itself.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The claiming mod. |
| `target` | `BehaviourTarget` | The ability, item or move. |
| `modifier` | `IBattleModifier` | The changes. |

**When it fires:** after `CalculateMoveDamage` and `CalculateMoveDamageVars` (damage), `CalcTypeEffectivenessMultiplier`
(type effectiveness) and `GetTotalAccuracy` (accuracy).

**Example:**

```csharp
// 1.5x damage while the attacker has OVERCLOCK.
GameBehaviours.Modifier(mod, BehaviourTarget.Ability(ContentRef.Added(overclock)), new OverclockDamage());

sealed class OverclockDamage : IBattleModifier
{
    public int ModifyDamage(DamageQuery query, int damage) =>
        Battle.Battler(query.Attacker).Ability == overclockId ? damage * 3 / 2 : damage;
}
```

`overclockId` stands for the ID the registry composed for the added ability, which is known once the game has
started.

### `GameBehaviours.AiScorer(Mod, BehaviourTarget, IAiScorer)`

```csharp
public static void AiScorer(Mod mod, BehaviourTarget target, IAiScorer scorer)
```

Claims changes to the AI's move scores, for a move, or for the AI battler's ability or held item.

After the game's AI has scored a battler's moves against a target, with every AI flag applied, the SDK calls the
claimed scorers for each of the battler's moves. A move's scorers run in this order, each getting the previous one's
score: the move, the battler's ability, the battler's held item. The AI then picks as it always does, the highest
score winning.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The claiming mod. |
| `target` | `BehaviourTarget` | The move, or the AI battler's ability or item. |
| `scorer` | `IAiScorer` | The score changes. |

**When it fires:** after `DoAIScoreProcessing`, each time the AI scores a battler's moves against a target.

**Warnings.** It needs the build's `gAiThinkingStruct`. Without it, the scorers aren't dispatched and the host logs a
warning. Scorers are also not dispatched if an earlier kind of behaviour couldn't be hooked (see
[`BehaviourDispatch`](BehaviourDispatch.md#behaviourdispatch)).

### `GameBehaviours.EvolutionMethod(Mod, ModKey, IEvolutionMethod)`

```csharp
public static ushort EvolutionMethod(Mod mod, ModKey key, IEvolutionMethod method)
```

Claims an evolution method of your own and returns its method number, to put in the `method` member of an evolution
row.

Numbers count up from [`FirstModEvolutionMethod`](#gamebehavioursfirstmodevolutionmethod) in the order keys are first
claimed. The same key always gets the same number within a session, so a mod higher in the load order can claim your key
to override your method. Numbers aren't saved: rows are composed again each session, with whatever numbers the keys get
then.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The claiming mod. |
| `key` | `ModKey` | The method's key, by convention `mod-id:evolution/name`. |
| `method` | `IEvolutionMethod` | Decides whether a Pokémon evolves through a row with this method. |

**Returns:** the method number, from `0x8000`.

**When it fires:** the method is asked through `GetEvolutionTargetSpecies`, only when the game's own methods found no
evolution. See [`IEvolutionMethod.Matches`](#ievolutionmethodmatchesevolutionquery).

**Warnings.** Throws `InvalidOperationException` once all 32,767 numbers are taken, and `ArgumentNullException` if
`mod` is null.

**Example:**

```csharp
ushort method = GameBehaviours.EvolutionMethod(mod, ModKey.Parse("my-mod:evolution/holding-charm"), new HoldingCharm());
game.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_TORCHIC"), row => row
    .SetList("evolutions", [e => e.Set("method", method).Set("param", 0).Set("targetSpecies", "SPECIES_COMBUSKEN")]));
```

## `IAbilityBehaviour`

```csharp
public interface IAbilityBehaviour
```

What an ability does. Claim one with [`GameBehaviours.Ability`](#gamebehavioursabilitymod-contentref-iabilitybehaviour).

### `IAbilityBehaviour.OnEvent(AbilityEvent)`

```csharp
uint? OnEvent(AbilityEvent e)
```

Handles an ability event: a battler switching in, the end of a turn, the end of a move, an immunity check and the rest
([`AbilityEvent.Case`](#abilityeventcase)).

| Parameter | Type | Meaning |
|---|---|---|
| `e` | `AbilityEvent` | The event. |

**Returns:** what `AbilityBattleEffects` returns in place of the game's handling of this event, or `null` to let the
game handle it as it would without you. For an ability a mod added, the game's handling does nothing. Return non-zero
only when you started a battle script, as the game's own abilities do: non-zero tells the game the ability activated.
Return 0 to say you handled the event and nothing visible happened.

**When it fires:** each time a battler with the claimed ability reaches one of the game's ability events, before the
game's own handling.

**Warnings.** Behaviour on failure is described under [`GameBehaviours`](#gamebehaviours).

## `IAiScorer`

```csharp
public interface IAiScorer
```

Changes to the AI's move scores. Claim one with
[`GameBehaviours.AiScorer`](#gamebehavioursaiscorermod-behaviourtarget-iaiscorer).

### `IAiScorer.AdjustScore(AiScoreQuery, int)`

```csharp
int AdjustScore(AiScoreQuery query, int score)
```

Adjusts one move's score.

| Parameter | Type | Meaning |
|---|---|---|
| `query` | `AiScoreQuery` | The battler, the target, the move and its slot. |
| `score` | `int` | The score so far: the game's, or the previous scorer's. |

**Returns:** the new score. Return `score` to leave it alone.

**When it fires:** after `DoAIScoreProcessing`, once for each of the AI battler's moves whose scoring involves this
scorer's target: the move itself, or the battler's ability or held item.

## `IBattleModifier`

```csharp
public interface IBattleModifier
```

Changes to battle calculations. Claim one with
[`GameBehaviours.Modifier`](#gamebehavioursmodifiermod-behaviourtarget-ibattlemodifier). Each method returns its
input unchanged by default, so implement only what you change.

### `IBattleModifier.ModifyDamage(DamageQuery, int)`

```csharp
int ModifyDamage(DamageQuery query, int damage)
```

Changes the damage of a hit, after the game computed it. It's also called for the AI's damage estimates, with
[`ForAi`](#damagequeryforai) set.

| Parameter | Type | Meaning |
|---|---|---|
| `query` | `DamageQuery` | The calculation. |
| `damage` | `int` | The damage so far. |

**Returns:** the new damage.

**Default:** returns `damage` unchanged.

**When it fires:** after `CalculateMoveDamage` and after `CalculateMoveDamageVars`. Either can be an AI estimate, so
use [`ForAi`](#damagequeryforai) to tell real hits apart.

### `IBattleModifier.ModifyTypeEffectiveness(DamageQuery, uint)`

```csharp
uint ModifyTypeEffectiveness(DamageQuery query, uint multiplier)
```

Changes the type effectiveness multiplier.

| Parameter | Type | Meaning |
|---|---|---|
| `query` | `DamageQuery` | The calculation. |
| `multiplier` | `uint` | The multiplier so far, where 4096 is ×1, 8192 ×2 and 2048 ×½. |

**Returns:** the new multiplier, on the same scale.

**Default:** returns `multiplier` unchanged.

**When it fires:** after `CalcTypeEffectivenessMultiplier`.

### `IBattleModifier.ModifyAccuracy(AccuracyQuery, uint)`

```csharp
uint ModifyAccuracy(AccuracyQuery query, uint accuracy)
```

Changes a move's final accuracy.

| Parameter | Type | Meaning |
|---|---|---|
| `query` | `AccuracyQuery` | The calculation. |
| `accuracy` | `uint` | The accuracy so far, in percent. |

**Returns:** the new accuracy, in percent.

**Default:** returns `accuracy` unchanged.

**When it fires:** after `GetTotalAccuracy`.

## `IEvolutionMethod`

```csharp
public interface IEvolutionMethod
```

An evolution method of your own, for evolution rows whose method number came from
[`GameBehaviours.EvolutionMethod`](#gamebehavioursevolutionmethodmod-modkey-ievolutionmethod).

### `IEvolutionMethod.Matches(EvolutionQuery)`

```csharp
bool Matches(EvolutionQuery query)
```

Decides whether the Pokémon evolves through this row now.

The SDK asks only when the game's own methods found no evolution. It goes through the species' evolution rows in
order and asks the method of each row that uses one of yours. When a method matches, the row's additional conditions
(its `params`, such as holding an item) are checked the way the game checks its own rows, and that check also uses up
whatever those conditions consume. The first row that passes is the evolution.

| Parameter | Type | Meaning |
|---|---|---|
| `query` | `EvolutionQuery` | The Pokémon, the mode and the row. |

**Returns:** `true` if the Pokémon evolves through this row.

**When it fires:** after `GetEvolutionTargetSpecies` returned no evolution.

**Warnings.** The game checks in several modes, sometimes only to see whether an evolution is possible, so check
[`Mode`](#evolutionquerymode) and [`Evolving`](#evolutionqueryevolving) before doing anything other than answering.

## `IHeldItemBehaviour`

```csharp
public interface IHeldItemBehaviour
```

What a held item does. Claim one with
[`GameBehaviours.HeldItem`](#gamebehaviourshelditemmod-contentref-ihelditembehaviour).

### `IHeldItemBehaviour.OnEvent(ItemEvent)`

```csharp
int? OnEvent(ItemEvent e)
```

Handles a held item event.

| Parameter | Type | Meaning |
|---|---|---|
| `e` | `ItemEvent` | The event. |

**Returns:** what `ItemBattleEffects` returns in place of the game's handling, an `enum ItemEffect` value, where 0 is
no effect. Return `null` to let the game handle it as it would without you.

**When it fires:** each time the game's item dispatch runs for the claimed item, before the game's own handling.

## `ItemEvent`

```csharp
public sealed record ItemEvent
```

One call from the game's held item dispatch, `ItemBattleEffects`, to an
[`IHeldItemBehaviour`](#ihelditembehaviour).

### `ItemEvent(string, int, int, uint, uint)`

```csharp
public ItemEvent(string Timing, int ItemBattler, int Battler, uint Item, uint HoldEffect)
```

Describes the event. The SDK makes these from the game's arguments; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Timing` | `string` | When the game is asking, by the name of its activation-timing function. |
| `ItemBattler` | `int` | The battler holding the item. |
| `Battler` | `int` | The other battler the game passed. |
| `Item` | `uint` | The item's ID. |
| `HoldEffect` | `uint` | The game's hold effect number for it. |

### `ItemEvent.Timing`

```csharp
public string Timing { get; init; }
```

When the game is asking, by the name of the activation-timing function it passed, such as `IsOnSwitchInActivation`
or `IsLeftoversActivation`. If the address isn't a named function, it's the address in hex.

Set when the object is created (`init`), read-only after that.

### `ItemEvent.ItemBattler`

```csharp
public int ItemBattler { get; init; }
```

The battler holding the item, 0 to 3.

Set when the object is created (`init`), read-only after that.

### `ItemEvent.Battler`

```csharp
public int Battler { get; init; }
```

The other battler the game passed: the attacker or the target, depending on the timing.

Set when the object is created (`init`), read-only after that.

### `ItemEvent.Item`

```csharp
public uint Item { get; init; }
```

The item's ID. It's the battler's held item, or for the berry and Fling timings, the last used item, when the build
has `gLastUsedItem`.

Set when the object is created (`init`), read-only after that.

### `ItemEvent.HoldEffect`

```csharp
public uint HoldEffect { get; init; }
```

The game's hold effect number for the item. It's one byte in this build. Behaviour is chosen by item ID, never by
this number.

Set when the object is created (`init`), read-only after that.
