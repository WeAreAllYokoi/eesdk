Battle gimmicks are the mechanics a battler can use once in a battle: Mega Evolution, Ultra Burst, Z-Moves, Dynamax and
Gigantamax, Terastallization, and Primal Reversion. Emerald Expansion runs them all. A mod can ask whether a battler
can use one now, and ask the battle to use it, as the player does by pressing the trigger. Get them from
[`game.BattleGimmicks`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicks).

## Make an opponent use one

The moment to decide is when the battle asks for a turn's moves,
[`SelectionStarted`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicksselectionstarted):

```csharp
var gimmicks = game.BattleGimmicks;
gimmicks.SelectionStarted += ctx =>
{
    if (gimmicks.Query(ctx, 1, BattleGimmick.Terastallization).IsEligible)
        gimmicks.Request(ctx, 1, BattleGimmick.Terastallization);
};
```

- [`Query`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicksqueryguestcontext-int-battlegimmick-int) asks the battle's
  own rules, and changes nothing. If the answer is no, the
  [eligibility](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#battlegimmickeligibility) says why: the key item is missing, the
  trainer has already used that gimmick, there's no form to change into, another gimmick is active, and so on.
- [`Request`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicksrequestguestcontext-int-battlegimmick-int) joins the
  battler's next move choice, and the battle runs the mechanic before moves, as it would for the player.

Battlers are numbered as the battle numbers them: 0 and 2 on the player's side, 1 and 3 on the opponent's.

A request made while a turn's moves are being chosen covers that turn; one made at another time covers the next.
Call both from a callback the battle runs: `SelectionStarted`, a [behaviour](Behaviours), or a hook on a battle
function. Field-boundary work runs outside battles, so it won't do.

## Which gimmick to ask for

- **Z-Moves** upgrade one move, so the request names the move slot.
- **Gigantamax** is a Dynamax that ends in the Gigantamax form. Ask for `Gigantamax` when the form is what you need:
  its request completes only if the battler really took that form. A `Dynamax` request completes either way.
- **Primal Reversion** isn't chosen: the battle tries it when the battler switches in. You can query it and watch for
  it with [`ObservePrimalReversion`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicksobserveprimalreversionguestcontext-int),
  but not request it.

The [`BattleGimmick`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#battlegimmick) values have the details of each.

## Turning gimmicks on

Some gimmicks have gates, and in build 46 they apply only to the player's side. The player can Dynamax only with the
Dynamax Band and while `B_FLAG_DYNAMAX_BATTLE` is set, and can Terastallize only with a charged Tera Orb. Trainers you
battle aren't held to either, and wild Pokémon can't Dynamax or Terastallize at all. See [feature bindings](Feature-bindings) for those flags. For Mega Evolution on its own, [`game.MegaEvolution`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MegaEvolution.md#gamemegaevolution)
has the same query and request with Mega-specific answers.

[`GameBattleGimmicks.Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicksrequirements) and
[`RequirementsFor`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/BattleGimmicks.md#gamebattlegimmicksrequirementsforbattlegimmick) list what the
build needs for these. Put those items in your manifest's `requires`, so a build without them refuses your mod
before the game starts.
