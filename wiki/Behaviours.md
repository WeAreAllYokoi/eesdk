Some of what the game does is code, not data: what an ability does when a battler switches in, what a held item does
at the end of a turn, how much damage a move deals. A mod writes that code in C#, as a behaviour, and claims it for a
piece of content. The game then calls your code where it would run its own.

Behaviours are claimed through [`GameBehaviours`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#gamebehaviours). Each claim
is for one ability, held item or move, named by a base-game name, a key your mod added, or an ID.

| To change | Claim | Implement |
|---|---|---|
| What an ability does | [`Ability`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#gamebehavioursabilitymod-contentref-iabilitybehaviour) | [`IAbilityBehaviour`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#iabilitybehaviour) |
| What a held item does | [`HeldItem`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#gamebehaviourshelditemmod-contentref-ihelditembehaviour) | [`IHeldItemBehaviour`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#ihelditembehaviour) |
| Damage, type effectiveness or accuracy | [`Modifier`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#gamebehavioursmodifiermod-behaviourtarget-ibattlemodifier) | [`IBattleModifier`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#ibattlemodifier) |
| How the AI scores moves | [`AiScorer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#gamebehavioursaiscorermod-behaviourtarget-iaiscorer) | [`IAiScorer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#iaiscorer) |
| A new way to evolve | [`EvolutionMethod`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#gamebehavioursevolutionmethodmod-modkey-ievolutionmethod) | [`IEvolutionMethod`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#ievolutionmethod) |

Make every claim in `Load`. Claims are resolved as the game starts, and the game is hooked only for the kinds of
behaviour some mod claims, so content nobody claims runs exactly the game's own code.

## Give an ability something to do

An ability your mod adds does nothing until you claim its events. Add the ability as content, then claim it:

```csharp
var overclock = game.Content.Add(ExpansionContent.Abilities, "overclock",
    row => row.CopyFrom("ABILITY_RUN_AWAY").SetText("name", "OVERCLOCK"));
GameBehaviours.Ability(mod, ContentRef.Added(overclock), new Overclock());

sealed class Overclock : IAbilityBehaviour
{
    public uint? OnEvent(AbilityEvent e)
    {
        if (e.Case != "ABILITYEFFECT_ON_SWITCHIN") return null;
        var battler = Battle.Battler(e.Battler);
        if (battler.StatStage(BattleStat.Speed) < 12)
            battler.SetStatStage(BattleStat.Speed, battler.StatStage(BattleStat.Speed) + 1);
        return 0;
    }
}
```

`OnEvent` is called for every ability event a battler with the ability reaches: switching in, the end of a turn, the
end of a move, an immunity check and the rest ([`AbilityEvent.Case`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#abilityeventcase)).
Return `null` for the events you leave to the game. Return 0 when you handled the event and nothing visible happened,
and non-zero only when you started a battle script, as the game's own abilities do.

[`Battle.Battler`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/BattlerState.md#battlebattlerint) reads a battler's species, ability, item,
HP, level, moves and stat stages, and changes its HP and stat stages. Stat stages run from 0 to 12, with 6 as normal.

Claiming a base-game ability works the same way, and your code runs before the game's own handling: return `null` to
fall back to it.

## Change damage, effectiveness or accuracy

A modifier runs after the game has worked out its value, and returns the value to use. Implement only the methods you
change; the others return their input:

```csharp
GameBehaviours.Modifier(mod, BehaviourTarget.Ability(ContentRef.Added(overclock)), new OverclockDamage(game, overclock));

sealed class OverclockDamage(ExpansionGame game, ContentKey overclock) : IBattleModifier
{
    public int ModifyDamage(DamageQuery query, int damage) =>
        Battle.Battler(query.Attacker).Ability == game.ContentId(ExpansionContent.Abilities, ContentRef.Added(overclock))
            ? damage * 3 / 2
            : damage;
}
```

A modifier runs whenever its target takes part in the calculation: the move used, or the attacker's or the defender's
ability or item. So check which side has it, as above. `ModifyDamage` is also called for the AI's estimates, with
[`ForAi`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#damagequeryforai) set. Added content's IDs are known only once the
game has started, which is why the ID is looked up inside the call.

## Change how the AI picks moves

An AI scorer adjusts each move's score after the game's AI has scored it, with all its AI flags applied. The AI then
picks the highest score, as usual. Claim it for a move, or for the AI battler's ability or held item. Return the score
unchanged to leave a move alone. [Battle AI](Battle-AI) covers the AI flags themselves.

## Add a way to evolve

An evolution method of your own gets a method number, which you put in a species' evolution row:

```csharp
ushort holdingCharm = GameBehaviours.EvolutionMethod(mod, ModKey.Of(mod.Manifest.Id, "evolution/holding-charm"), new HoldingCharm());
game.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_TORCHIC"), row => row
    .SetList("evolutions", [e => e.Set("method", holdingCharm).Set("param", 0).Set("targetSpecies", "SPECIES_COMBUSKEN")]));
```

`SetList` replaces the whole list, so this Torchic no longer evolves at level 16. In a real mod, list every evolution
the species keeps, as well as yours.

The game asks your method only when its own methods found no evolution. It asks in several modes, sometimes only to see
whether an evolution is possible, so answer without side effects unless
[`Evolving`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Behaviours/GameBehaviours.md#evolutionqueryevolving) is set. [Evolution](Evolution) covers
the rest of evolving.

## When two mods claim the same content

The claim of the mod higher in the [load order](Load-order) wins, and the game logs the clash. An item's
names and its ID are one claim, so `ITEM_BLACKGLASSES` and item 440 compete.

## When a behaviour throws

The game's state is copied before your code runs. If your code throws having changed only memory, the copy is put back,
your claim is retired, and the next claim, or the game's own code, runs instead. If it had already run game code,
touched the hardware, or allocated or freed native memory, that can't be undone, and the game stops, naming your mod.

To keep a behaviour reproducible, as link play needs, read the game's state and draw random numbers from the game's
own generator; see [random numbers](Random-numbers).

## When the game doesn't call it

Each hook wraps one of the game's functions. Where the compiler inlined that function into its caller, the hook isn't
reached from there. [Mod lifecycle](Mod-lifecycle#how-hooks-reach-the-game) lists which functions
that affects in build 46.
