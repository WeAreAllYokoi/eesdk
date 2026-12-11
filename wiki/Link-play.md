Link play is two or more players' games joined, as by a link cable: trading and battling in the Cable Club, Direct
Corner and Union Room. ADMG-101 joins them over a network. A mod sees link play through
[`game.Link`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlink): whether a session is running, and when the game's own link trades
and battles finish. Nothing there changes the game.

## Every seat runs the same mods

Linked games must stay in step, frame by frame, so every seat runs the same build with the same mods and settings.
ADMG-101 checks this by a hash of each seat's mod stack: every active mod, its version, its package files and its
settings. In hosted link play, the host's mods are copied to each seat, and the seat is refused if its copy doesn't hash
the same.

So a mod in link play must behave identically on every seat:

- Draw random numbers from the game's generator, never from your own; see [random numbers](Random-numbers).
- Read only game state and your mod's settings when deciding what the game does. Not the clock on the player's
  computer, files outside your package, or anything else that differs between seats.

Link play with the retail games isn't offered.

## Follow the session

[`Session`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlinksession) is the host's link session now, and
[`SessionChanged`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlinksessionchanged) is raised as it connects, links, is lost and ends.
It says whether the other seats answer, not what the games are doing.
[`RequestEnd`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlinkrequestendstring) asks the host to end the session, as pulling the
cable would: every seat's game then shows its link error.

## Follow trades and battles

```csharp
game.Link.TradeCompleted += e => mod.Log.Info($"Traded slot {e.PlayerSlot} for the partner's slot {e.PartnerSlot}.");
game.Link.BattleEnded += e => mod.Log.Info($"Link battle over, outcome {e.Outcome}.");
```

- [`TradeCompleted`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlinktradecompleted) is raised when a Cable Club or Direct Corner
  trade swaps the Pokémon, before the game saves, with the Pokémon sent and received.
- [`BattleEnded`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlinkbattleended) is raised when a link battle ends, with its outcome.
  Its `Mode` comes from the link service the game set; a Union Room battle doesn't set it, so there `Mode` can be wrong.
- [`LinkError`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Link.md#expansionlinklinkerror) is raised when the game shows its link error.

The ordinary [`BattleEnded`](Events) event isn't raised for link battles; use this one. A trade or battle the game
abandons before it finishes raises nothing.

Put `sdk.link` in your manifest's `requires`.
