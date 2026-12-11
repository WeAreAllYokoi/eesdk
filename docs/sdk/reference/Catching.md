# Catching.cs

Source: `src/EmeraldExpansion.Sdk/Catching.cs`. Namespace: `EmeraldExpansion.Sdk`.

Refusing Poké Ball throws for one battle with a mod's own message.

### `ExpansionGame.Catching`

```csharp
public GameCatching Catching { get; }
```

Access this during [`IMod.Load`](platform/IMod.md) so the SDK can bind `WE_FLAG_NO_CATCHING` to its reserved
feature-binding flag before relocations freeze.

Read-only.

**Warnings.** Getting it checks [`Capabilities.Catching`](Capabilities.md#capabilitiescatching), until a check passes.
It throws `InvalidOperationException` if the build lacks a required function, symbol or binding, or if first accessed
after mods have finished loading; it throws `NotSupportedException` if the build has no API descriptor.

## `GameCatching`

```csharp
public sealed class GameCatching
```

Refuses Poké Ball throws for the remainder of the current battle and replaces `sText_CantThrowPokeBall_Disabled` in
`gStringVar4` inside `CannotUseItemsInBattle` so `DisplayItemMessage` (and `DisplayItemMessageInBattlePyramid`) prints the
mod's message instead. Every mod that uses `ExpansionGame.Catching` enables the same `WE_FLAG_NO_CATCHING` binding (all
agree on `1`, so [`GameConfig`](GameConfig.md) records no conflict) and shares the per-machine battle state so the first
`RefuseCatching` message in a battle wins across all mods.

The refusal ends when the battle ends (`BattleEnded`), when a save is loaded or continued (`SaveLoaded`,
`ContinueGame`, so a save written mid-battle cannot keep a refusal active across a reload), and at the start of the
next battle (`CB2_InitBattleInternal` clears the refusal before calling the original function while `gMain.inBattle` is
still clear, covering battles that end without `ReturnFromBattleToOverworld` such as a whiteout via `CB2_WhiteOut`).
`WE_FLAG_NO_CATCHING` is cleared only when `RefuseCatching` set it in that battle (leaving a flag set by another mod or
script alone), while the recorded message is always cleared. Because that clear runs before any mod's `BattleStarted`
handler, a mod that calls `RefuseCatching` in `BattleStarted` always wins against the clear.

**Example:**

```csharp
var catching = game.Catching; // in IMod.Load
game.Events.BattleStarted += e =>
{
    if (e.Kind == BattleKind.Wild)
    {
        catching.RefuseCatching(e.Guest, "You can't throw a\nPOKé BALL right now!");
    }
};
```

### `GameCatching.RefuseCatching(GuestContext, string)`

```csharp
public void RefuseCatching(GuestContext context, string message)
```

Refuses Poké Ball throws for the remainder of the current battle and shows `message` when the player tries to use a ball.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current game-thread context. |
| `message` | `string` | Two-line message in [`ScriptEncoding.EncodeText`](Scripts/ScriptEncoding.md#scriptencodingencodetextstring) syntax (`\n` and game control codes supported). |

If several mods call `RefuseCatching` in the same battle, the first message wins.

**Warnings.** Throws `ArgumentNullException` if `context` or `message` is null, `ArgumentException` if `message` is
empty or contains characters or control codes the game cannot encode, and `InvalidOperationException` if not called on the
game thread, if `context` is not current, or if the game is not in a battle (`gMain.inBattle` is clear).
