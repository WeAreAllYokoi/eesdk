# Link.cs

Source: `src/EmeraldExpansion.Sdk/Link.cs`. Namespace: `EmeraldExpansion.Sdk`.

Link play as one mod sees it: the host's link session, a way to end it, and the moments the game's own link trades and
battles finish. Nothing here changes the game. Get it from [`ExpansionGame.Link`](ExpansionGame.Events.md#expansiongamelink).

## `ExpansionLink`

```csharp
public sealed class ExpansionLink
```

Link play, in two separate layers.

- The **session** is the host's link port, over a cable, a wireless adapter or a hosted stream.
  [`Session`](#expansionlinksession) and [`SessionChanged`](#expansionlinksessionchanged) come from the host. They say
  whether the other seats answer, not what the games are doing.
- The **workflows** are the game's: a trade or a battle in the Cable Club, Direct Corner or Union Room. The SDK reports
  them from the game functions that finish them ([`TradeCompleted`](#expansionlinktradecompleted),
  [`BattleEnded`](#expansionlinkbattleended), [`LinkError`](#expansionlinklinkerror)). A workflow the game abandons
  before that function runs raises nothing.

Link play with the retail games isn't offered: every seat runs the same build with the same mods.

The first subscription to each workflow event checks [`Capabilities.Link`](Capabilities.md#capabilitieslink) and
installs its hook. It throws `InvalidOperationException` if the build lacks something the link needs, and
`NotSupportedException` if the build has no API descriptor. A handler that throws stops the game and names your mod,
as for any hook.

**Example:**

```csharp
game.Link.BattleEnded += e =>
    mod.Log.Info($"Link {e.Mode} battle over, outcome {e.Outcome}{(e.IsWireless ? " (wireless)" : "")}.");
```

### `ExpansionLink.Session`

```csharp
public LinkSessionInfo Session { get; }
```

The host's link session now: `LinkSessionInfo.None` when the game runs without link play, or the host gives no session.

Read-only.

### `ExpansionLink.SessionChanged`

```csharp
public event Action<LinkSessionInfo>? SessionChanged
```

Raised when the host's link session changes: connecting, linked, lost, ended. It checks no capability.

**When it fires:** on the thread that changed the session, which isn't always the game thread. Don't call game
functions from the handler; queue the work with
[`ExpansionGame.RunAtFieldBoundary`](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext). A mod that
subscribes while it loads sees the session the host sets up as the game starts.

### `ExpansionLink.RequestEnd(string)`

```csharp
public bool RequestEnd(string reason)
```

Asks the host to end the link session, as pulling the cable or switching off the adapter would. At the end of the
current frame the host unplugs the game's link port. Then this game and the other seats' games show the game's own
link error. Nothing resumes, and nothing is saved by this.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string` | Why, for the host's log and the session's `Detail`. Your mod's ID is put in front. |

**Returns:** `false` when there's no active session to end: none, not linked yet, already lost or ended.

**Warnings.** Throws `ArgumentException` if `reason` is null or blank.

### `ExpansionLink.TradeCompleted`

```csharp
public event Action<LinkTradeCompletedContext>? TradeCompleted
```

A link trade swapped the two Pokémon. The player's party slot now holds the partner's Pokémon.

**When it fires:** when the game's `TradeMons` returns while the main callback is `CB2_UpdateLinkTrade`, the trade
animation of the Cable Club and Direct Corner. Each seat raises it for its own side, before the game's link save:
`CB2_SaveAndEndTrade` and [`GameEvents.Saving`](Events/GameEvents.md#gameeventssaving) follow, and a link error between
the two leaves the save without the trade. Trade evolutions run after it, on the received Pokémon. In-game trades call
`TradeMons` from their own callbacks, and raise nothing.

### `ExpansionLink.BattleEnded`

```csharp
public event Action<LinkBattleEndedContext>? BattleEnded
```

A link battle ended.

**When it fires:** when `CB2_ReturnFromCableClubBattle` starts, the callback the battle returns to after a Cable Club,
Direct Corner or Union Room battle. The game then restores the party and saves; after a single or double battle, it
also updates the link battle records.

**Warnings.** It isn't raised when a link error ends the battle; [`LinkError`](#expansionlinklinkerror) is.
[`GameEvents.BattleEnded`](Events/GameEvents.md#gameeventsbattleended) is never raised for link battles.

### `ExpansionLink.LinkError`

```csharp
public event Action<GameEventContext>? LinkError
```

The game gave up on the link.

**When it fires:** when `CB2_LinkError` starts. Every link workflow switches to it when the other side stops answering
(a lost cable or adapter, or a session the host ended), a transfer fails its check, or the wireless adapter reports an
error. The game shows its link error screen next, and for wireless play reloads the save.

## `LinkBattleEndedContext`

```csharp
public sealed class LinkBattleEndedContext : GameEventContext
```

How a link battle ended, for [`ExpansionLink.BattleEnded`](#expansionlinkbattleended). It's a
[`GameEventContext`](Events/GameEventArgs.md#gameeventcontext), with the call's context.

### `LinkBattleEndedContext.Outcome`

```csharp
public int Outcome { get; }
```

`gBattleOutcome` for this player: `B_OUTCOME_WON` (1), `B_OUTCOME_LOST` (2), `B_OUTCOME_DREW` (3) or
`B_OUTCOME_FORFEITED` (9), possibly with `B_OUTCOME_LINK_BATTLE_RAN` (128) set too.

Read-only.

### `LinkBattleEndedContext.Mode`

```csharp
public LinkBattleMode Mode { get; }
```

Single, double or multi, from the link service in `gSpecialVar_0x8004`. See [`LinkBattleMode`](#linkbattlemode).

**Warnings.** A Union Room battle doesn't set the link service, so for one, `Mode` is whatever value was left in
`gSpecialVar_0x8004`, and can be wrong.

Read-only.

### `LinkBattleEndedContext.IsWireless`

```csharp
public bool IsWireless { get; }
```

Whether the battle was played through the wireless adapter (`gWirelessCommType`), not a cable.

Read-only.

## `LinkBattleMode`

```csharp
public enum LinkBattleMode
```

The mode of a link battle, from the link service the game set in `gSpecialVar_0x8004` (`USING_*`).

| Value | Number | Meaning |
|---|---|---|
| `Other` | 0 | A service the SDK doesn't name. |
| `Single` | 1 | A single battle (`USING_SINGLE_BATTLE`, 1). |
| `Double` | 2 | A double battle (`USING_DOUBLE_BATTLE`, 2). |
| `Multi` | 3 | A multi battle (`USING_MULTI_BATTLE`, 5). |

## `LinkTradeCompletedContext`

```csharp
public sealed class LinkTradeCompletedContext : GameEventContext
```

A link trade's swap, for [`ExpansionLink.TradeCompleted`](#expansionlinktradecompleted). It's a
[`GameEventContext`](Events/GameEventArgs.md#gameeventcontext), with the call's context.

### `LinkTradeCompletedContext.PlayerSlot`

```csharp
public int PlayerSlot { get; }
```

The player's party slot that was traded, from 0.

Read-only.

### `LinkTradeCompletedContext.PartnerSlot`

```csharp
public int PartnerSlot { get; }
```

The partner's party slot, from 0.

Read-only.

### `LinkTradeCompletedContext.Sent`

```csharp
public PartyMon Sent { get; }
```

The player's Pokémon as it was before the swap. See [`PartyMon`](World/PartyMon.md#partymon).

Read-only.

### `LinkTradeCompletedContext.Received`

```csharp
public PartyMon Received { get; }
```

The partner's Pokémon as it arrived, before the swap. The game then sets its friendship and mail.

Read-only.

### `LinkTradeCompletedContext.Swapped`

```csharp
public bool Swapped { get; }
```

Whether the player's slot now holds the received Pokémon: the same species, personality value and OT ID.

Read-only.

### `LinkTradeCompletedContext.MatchesSelection`

```csharp
public bool MatchesSelection { get; }
```

Whether the partner slot is the one both players chose (`gSelectedTradeMonPositions`).

Read-only.
