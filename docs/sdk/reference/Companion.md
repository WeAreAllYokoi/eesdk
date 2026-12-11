# Companion.cs

Source: `src/EmeraldExpansion.Sdk/Companion.cs`. Namespace: `EmeraldExpansion.Sdk`.

The story companion: a character who walks behind the player for part of the story, the way companions follow the
player in Diamond and Pearl. It's Expansion's NPC follower. Get it from [`ExpansionGame.Companion`](#expansiongamecompanion).

## `CompanionAbilities`

```csharp
public enum CompanionAbilities : uint
```

What the player may still do while the companion follows, and what happens to it on a white-out. It's a set of flags
(`[Flags]`), and the values are the build's `FOLLOWER_NPC_FLAG_*` bits. Without a bit, the game refuses that action
while the companion follows.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | None of the abilities below. |
| `Bike` | 2 | The player may ride the Bike (`FOLLOWER_NPC_FLAG_CAN_BIKE`). |
| `LeaveRoute` | 4 | The player may leave by Fly, Teleport, an Escape Rope and the like (`FOLLOWER_NPC_FLAG_CAN_LEAVE_ROUTE`). |
| `Surf` | 8 | The player may Surf (`FOLLOWER_NPC_FLAG_CAN_SURF`). |
| `Waterfall` | 16 | The player may use Waterfall (`FOLLOWER_NPC_FLAG_CAN_WATERFALL`). |
| `Dive` | 32 | The player may Dive (`FOLLOWER_NPC_FLAG_CAN_DIVE`). |
| `ClearOnWhiteOut` | 128 | The companion is removed if the player whites out. Without it, the companion is placed with the player after the warp (`FOLLOWER_NPC_FLAG_CLEAR_ON_WHITE_OUT`). |
| `AllLand` | 6 | `Bike` and `LeaveRoute` (`FOLLOWER_NPC_FLAG_ALL_LAND`). |
| `AllWater` | 56 | `Surf`, `Waterfall` and `Dive` (`FOLLOWER_NPC_FLAG_ALL_WATER`). |
| `All` | 190 | All of the above, `ClearOnWhiteOut` included (`FOLLOWER_NPC_FLAG_ALL`). |

## `CompanionState`

```csharp
public sealed record CompanionState
```

The companion following the player now, as [`GameCompanion.Current`](#gamecompanioncurrentguestcontext) reads it
from the game.

### `CompanionState(uint, uint, CompanionAbilities, uint, uint, bool, uint)`

```csharp
public CompanionState(uint ObjectEventId, uint GraphicsId, CompanionAbilities Abilities, uint BattlePartner, uint EventFlag, bool Hidden, uint Dialogue)
```

Describes the companion. The SDK makes these from the game's record; one a mod makes itself describes nothing in the
game.

| Parameter | Type | Meaning |
|---|---|---|
| `ObjectEventId` | `uint` | Its object's slot in `gObjectEvents`. |
| `GraphicsId` | `uint` | Its graphics. |
| `Abilities` | `CompanionAbilities` | What the player may do while it follows. |
| `BattlePartner` | `uint` | The partner it battles as, or 0. |
| `EventFlag` | `uint` | The event flag of the map object it was made from, or 0. |
| `Hidden` | `bool` | Whether its object is invisible. |
| `Dialogue` | `uint` | The address of the script that runs when the player talks to it, or 0. |

### `CompanionState.ObjectEventId`

```csharp
public uint ObjectEventId { get; init; }
```

The companion's object: its slot in the game's `gObjectEvents` array. Scripts address it as
`OBJ_EVENT_ID_NPC_FOLLOWER` instead.

Set when the object is created (`init`), read-only after that.

### `CompanionState.GraphicsId`

```csharp
public uint GraphicsId { get; init; }
```

The companion's graphics, an `OBJ_EVENT_GFX_*` value.

Set when the object is created (`init`), read-only after that.

### `CompanionState.Abilities`

```csharp
public CompanionAbilities Abilities { get; init; }
```

What the player may do while the companion follows. Only the bits [`CompanionAbilities`](#companionabilities) names
are kept; the game's own running-frames bit is left out.

Set when the object is created (`init`), read-only after that.

### `CompanionState.BattlePartner`

```csharp
public uint BattlePartner { get; init; }
```

The partner the companion battles as in the player's double battles, a `PARTNER_*` value such as `PARTNER_STEVEN`
(1). It's 0 when the companion doesn't battle.

Set when the object is created (`init`), read-only after that.

### `CompanionState.EventFlag`

```csharp
public uint EventFlag { get; init; }
```

The event flag of the map object the companion was turned from (`setfollowernpc`). A companion made from nothing
(`createfollowernpc`) has 0.

Set when the object is created (`init`), read-only after that.

### `CompanionState.Hidden`

```csharp
public bool Hidden { get; init; }
```

Whether the companion's object is invisible (`ObjectEvent.invisible`). It's `false` when the object slot is out of
range.

Set when the object is created (`init`), read-only after that.

### `CompanionState.Dialogue`

```csharp
public uint Dialogue { get; init; }
```

The address of the script that runs when the player talks to the companion, or 0 for none.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.Companion`

```csharp
public GameCompanion Companion { get; }
```

The story companion. See [`GameCompanion`](#gamecompanion).

Read-only.

**Warnings.** Getting it checks [`GameCompanion.Requirements`](#gamecompanionrequirements), until a check passes, and
throws `InvalidOperationException` naming whatever the build lacks.

## `GameCompanion`

```csharp
public sealed class GameCompanion
```

The story companion's state, read from the record the game saves it in.

The companion exists only when a mod switches the feature on, with
`game.Config.ConfigureNamed("FNPC_ENABLE_NPC_FOLLOWERS", "TRUE")` (see [`GameConfig`](GameConfig.md#gameconfig)),
and the game has its saved record attached. It's off by default.

Scripts give the player a companion, and change or remove it, with the follower commands of
[`ScriptBuilder`](Scripts/ScriptBuilder.md#scriptbuilder):
[`SetFollowerNpc`](Scripts/ScriptBuilder.md#scriptbuildersetfollowernpcint-int-string-int) turns a map object into
the companion, [`CreateFollowerNpc`](Scripts/ScriptBuilder.md#scriptbuildercreatefollowernpcint-int-string-int) makes
one from nothing, and [`HideFollowerNpc`](Scripts/ScriptBuilder.md#scriptbuilderhidefollowernpcint),
[`FaceFollowerNpc`](Scripts/ScriptBuilder.md#scriptbuilderfacefollowernpc),
[`ChangeFollowerBattler`](Scripts/ScriptBuilder.md#scriptbuilderchangefollowerbattlerint) and
[`DestroyFollowerNpc`](Scripts/ScriptBuilder.md#scriptbuilderdestroyfollowernpc) do what they say. Movement commands
address it as `OBJ_EVENT_ID_NPC_FOLLOWER`. The game itself moves the companion with the player, through steps, doors,
Surf and warps.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    if (game.Companion.Current(ctx) is { BattlePartner: var partner } && game.Companion.IsBattlePartner(partner))
        mod.Log.Info($"The companion fights alongside the player as partner {partner}.");
});
```

### `GameCompanion.Requirements`

```csharp
public static Requirements Requirements { get; }
```

The native functions, struct member and constants the companion API uses: `ADMG_NPCFollowerStateAvailable`,
`PlayerHasFollowerNPC`, `GetFollowerNPCData`, `GetFollowerNPCScriptPointer`, `ClearFollowerNPCData` and
`DestroyFollowerNPC`, `ObjectEvent.invisible`, the `FNPC_DATA_*` constants it reads, `OBJECT_EVENTS_COUNT` and
`PARTNER_COUNT`. They're checked when you get [`ExpansionGame.Companion`](#expansiongamecompanion).

Read-only.

### `GameCompanion.IsAvailable(GuestContext)`

```csharp
public bool IsAvailable(GuestContext context)
```

Whether a companion can exist now: the feature is switched on and its saved record is attached
(`ADMG_NPCFollowerStateAvailable`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if a companion can exist, even if there isn't one now.

**Warnings.** Calling the game function throws `ArgumentNullException` if `context` is null, and
`InvalidOperationException` off the game thread or with a context that isn't the current one.

### `GameCompanion.Current(GuestContext)`

```csharp
public CompanionState? Current(GuestContext context)
```

The companion following the player now.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** its state, or `null` if a companion can't exist now or the player has none.

**Warnings.** The same exceptions as [`IsAvailable`](#gamecompanionisavailableguestcontext). Throws
`NotSupportedException` if the build's descriptor lacks an `FNPC_DATA_*` constant or `OBJECT_EVENTS_COUNT`, and
`ArgumentException` if the build has no `gObjectEvents` symbol.

### `GameCompanion.IsBattlePartner(uint)`

```csharp
public bool IsBattlePartner(uint partner)
```

Whether a partner ID is one the game's battles accept.

| Parameter | Type | Meaning |
|---|---|---|
| `partner` | `uint` | The partner ID, such as a [`CompanionState.BattlePartner`](#companionstatebattlepartner). |

**Returns:** `true` for 1 to `PARTNER_COUNT` − 1. 0 means no partner, so it's `false`. Build 46 has one partner,
`PARTNER_STEVEN`.

**Warnings.** Throws `NotSupportedException` if the build's descriptor lacks `PARTNER_COUNT`.

### `GameCompanion.Dismiss(GuestContext)`

```csharp
public void Dismiss(GuestContext context)
```

Removes the companion, as `destroyfollowernpc` does: its object is removed, its record is cleared, and the following
Pokémon is updated. When the player has no companion, it clears the record anyway.

Call it from [field boundary work](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext), where the
field is idle. The SDK doesn't check that.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Warnings.** The same exceptions as [`Current`](#gamecompanioncurrentguestcontext).
