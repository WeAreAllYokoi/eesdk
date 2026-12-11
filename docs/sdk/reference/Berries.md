# Berries.cs

Source: `src/EmeraldExpansion.Sdk/Berries.cs`. Namespace: `EmeraldExpansion.Sdk`.

Growing, caring for and harvesting berry trees through the game's own transactions, and starting a tree's pest
encounter. Get it from [`ExpansionGame.Berries`](#expansiongameberries).

## `BerryActionResult`

```csharp
public sealed record BerryActionResult
```

What a cultivation action did, and the tree before and after it.

### `BerryActionResult(BerryActionStatus, BerryTreeState, BerryTreeState?)`

```csharp
public BerryActionResult(BerryActionStatus Status, BerryTreeState Before, BerryTreeState? After)
```

Describes a result. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Status` | `BerryActionStatus` | What the game's transaction reported. |
| `Before` | `BerryTreeState` | The tree just before. |
| `After` | `BerryTreeState?` | The tree just after, or `null` if it couldn't be read. |

### `BerryActionResult.Status`

```csharp
public BerryActionStatus Status { get; init; }
```

What the game's transaction reported. See [`BerryActionStatus`](#berryactionstatus).

Set when the object is created (`init`), read-only after that.

### `BerryActionResult.Before`

```csharp
public BerryTreeState Before { get; init; }
```

The tree just before the action.

Set when the object is created (`init`), read-only after that.

### `BerryActionResult.After`

```csharp
public BerryTreeState? After { get; init; }
```

The tree just after the action. When the action didn't happen, it's the same as `Before`. It's `null` if the tree
couldn't be read again: the action still happened, and the reason is in your mod's log as a warning.

Set when the object is created (`init`), read-only after that.

### `BerryActionResult.Succeeded`

```csharp
public bool Succeeded { get; }
```

Whether the action happened: [`Status`](#berryactionresultstatus) is `Completed`.

Read-only.

## `BerryActionStatus`

```csharp
public enum BerryActionStatus
```

What a cultivation transaction reported, from the build's `ADMG_BERRY_*` results.

| Value | Number | Meaning |
|---|---|---|
| `Completed` | 0 | The action happened. |
| `InvalidTree` | 1 | No such tree. |
| `PlotOccupied` | 2 | Something is already planted there. |
| `NotABerry` | 3 | The item isn't a berry that can be planted. |
| `NotInBag` | 4 | The bag doesn't hold the item. |
| `NotWaterable` | 5 | Nothing is growing to water: the soil is empty, or the berries are ripe. |
| `NoWailmerPail` | 6 | The bag has no Wailmer Pail. |
| `SoilNotDry` | 7 | With the moisture control on, and soil not always waterable, the soil must be dry first. |
| `MulchDisabled` | 8 | The mulch control is off. |
| `NotMulch` | 9 | The item isn't a mulch. |
| `WeedsDisabled` | 10 | The weeds control is off. |
| `NoWeeds` | 11 | No weeds are growing. |
| `NotRipe` | 12 | The berries aren't ripe. |
| `BagFull` | 13 | The bag can't hold the berries, so nothing was picked. |
| `MutationBagFull` | 14 | The bag can't hold the berries and the mutation berry, so nothing was picked. |

## `BerryHarvestResult`

```csharp
public sealed record BerryHarvestResult
```

A harvest: what went into the bag, and the tree before and after. Nothing went in unless it succeeded.

### `BerryHarvestResult(BerryActionStatus, uint, int, uint, BerryTreeState, BerryTreeState?)`

```csharp
public BerryHarvestResult(BerryActionStatus Status, uint BerryItem, int Count, uint MutationItem, BerryTreeState Before, BerryTreeState? After)
```

Describes a harvest. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Status` | `BerryActionStatus` | What the game's transaction reported. |
| `BerryItem` | `uint` | The berries' item, or 0. |
| `Count` | `int` | How many berries went into the bag, or 0. |
| `MutationItem` | `uint` | The mutation berry's item, or 0. |
| `Before` | `BerryTreeState` | The tree just before. |
| `After` | `BerryTreeState?` | The tree just after, or `null` if it couldn't be read. |

### `BerryHarvestResult.Status`

```csharp
public BerryActionStatus Status { get; init; }
```

What the game's transaction reported.

Set when the object is created (`init`), read-only after that.

### `BerryHarvestResult.BerryItem`

```csharp
public uint BerryItem { get; init; }
```

The berries' item ID, such as `ITEM_ORAN_BERRY`. 0 unless the harvest succeeded.

Set when the object is created (`init`), read-only after that.

### `BerryHarvestResult.Count`

```csharp
public int Count { get; init; }
```

How many berries went into the bag: the tree's yield. 0 unless the harvest succeeded.

Set when the object is created (`init`), read-only after that.

### `BerryHarvestResult.MutationItem`

```csharp
public uint MutationItem { get; init; }
```

The item ID of the one extra berry a mutation added, or 0 when there was none.

Set when the object is created (`init`), read-only after that.

### `BerryHarvestResult.Before`

```csharp
public BerryTreeState Before { get; init; }
```

The tree just before the harvest.

Set when the object is created (`init`), read-only after that.

### `BerryHarvestResult.After`

```csharp
public BerryTreeState? After { get; init; }
```

The tree just after the harvest: empty soil, after a successful one. It's `null` if the tree couldn't be read again:
the harvest still happened, and the reason is in your mod's log as a warning.

Set when the object is created (`init`), read-only after that.

### `BerryHarvestResult.Succeeded`

```csharp
public bool Succeeded { get; }
```

Whether the berries were picked.

Read-only.

## `BerryPestRequest`

```csharp
public sealed class BerryPestRequest
```

One pest encounter a mod asked for, with
[`GameBerries.RequestPestInteraction`](#gameberriesrequestpestinteractionint), and what happened. Every property reads
the request's current state, which the SDK updates from the game thread.

### `BerryPestRequest.TreeId`

```csharp
public int TreeId { get; }
```

The tree.

Read-only.

### `BerryPestRequest.State`

```csharp
public BerryPestRequestState State { get; }
```

Where the request is. See [`BerryPestRequestState`](#berrypestrequeststate-1).

Read-only.

### `BerryPestRequest.StartStatus`

```csharp
public BerryPestStartStatus? StartStatus { get; }
```

The game's answer when it tried to start the encounter, or `null` before it tried.

Read-only.

### `BerryPestRequest.Species`

```csharp
public uint? Species { get; }
```

The Pokémon that appeared, or `null` when none did.

Read-only.

### `BerryPestRequest.BattleOutcome`

```csharp
public uint? BattleOutcome { get; }
```

The battle's `gBattleOutcome`, or `null` without a battle.

Read-only.

### `BerryPestRequest.BattleOutcomeName`

```csharp
public string? BattleOutcomeName { get; }
```

The outcome's `B_OUTCOME_*` name, such as `B_OUTCOME_CAUGHT`, when the build defines it; otherwise `null`.

Read-only.

### `BerryPestRequest.Interrupted`

```csharp
public bool Interrupted { get; }
```

Whether the tree's script didn't reach its end, as when the player blacked out. The battle outcome is still reported.

Read-only.

### `BerryPestRequest.Failure`

```csharp
public Exception? Failure { get; }
```

Why the request faulted, or `null`.

Read-only.

### `BerryPestRequest.Cancel()`

```csharp
public bool Cancel()
```

Cancels the request while it's still queued. A running encounter ends through the game.

**Returns:** `true` if it was queued and is now `Cancelled`; otherwise `false`.

## `BerryPestRequestState`

```csharp
public enum BerryPestRequestState
```

Where a pest-encounter request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field. |
| `Starting` | 1 | Being started. |
| `Running` | 2 | The tree's pest script, and any battle, is running. |
| `Completed` | 3 | The encounter ended; see the species and outcome. |
| `Rejected` | 4 | The game refused to start it; see [`StartStatus`](#berrypestrequeststartstatus). |
| `Cancelled` | 5 | Cancelled while queued, or dropped when the game was reset. |
| `Faulted` | 6 | A failure in the game or the SDK; see [`Failure`](#berrypestrequestfailure). |

## `BerryPestStartStatus`

```csharp
public enum BerryPestStartStatus
```

The game's answer to starting a pest encounter (`ADMG_StartBerryPestInteraction`).

| Value | Number | Meaning |
|---|---|---|
| `Started` | 0 | The tree's pest check is running. |
| `InvalidTree` | 1 | No such tree. |
| `Disabled` | 2 | The pests control is off. |
| `Busy` | 3 | Another pest encounter is running. |
| `NotFacing` | 4 | The player isn't facing that tree. |
| `NoPests` | 5 | The tree has no pests. |
| `NoSpecies` | 6 | No Pokémon matches the berry's colour: its family isn't in this build. |

## `BerryStage`

```csharp
public enum BerryStage
```

A berry tree's growth stage, the build's `BERRY_STAGE_*`. Trunk and budding appear only with six-stage growth.

| Value | Number | Meaning |
|---|---|---|
| `NoBerry` | 0 | Empty soil. |
| `Planted` | 1 | Just planted. |
| `Sprouted` | 2 | Sprouted. |
| `Taller` | 3 | Growing taller. |
| `Flowering` | 4 | Flowering. The harvest size is decided as it leaves this stage. |
| `Berries` | 5 | Ripe berries, ready to pick. |
| `Trunk` | 6 | Six-stage growth: a trunk, between taller and budding. |
| `Budding` | 7 | Six-stage growth: buds before the berries. The harvest size is decided as it leaves this stage. |

## `BerryTreeState`

```csharp
public sealed record BerryTreeState
```

A berry tree as saved, `gSaveBlock1Ptr->berryTrees[id]`, read in place with the build's layout, as
[`GameBerries.Inspect`](#gameberriesinspectguestcontext-int) returns it.

### `BerryTreeState(int, uint, BerryStage, int, int, int, uint, bool, bool, int, int, bool, uint)`

```csharp
public BerryTreeState(int TreeId, uint Berry, BerryStage Stage, int MinutesUntilNextStage, int Yield, int Moisture, uint MulchItem, bool Weeds, bool Pests, int Watered, int RegrowthCount, bool GrowthPaused, uint MutationBerry)
```

Describes a tree. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `TreeId` | `int` | The tree. |
| `Berry` | `uint` | The planted berry, or 0. |
| `Stage` | `BerryStage` | Its growth stage. |
| `MinutesUntilNextStage` | `int` | Minutes until its next stage. |
| `Yield` | `int` | Berries it will give. |
| `Moisture` | `int` | Soil moisture, 0 to 100. |
| `MulchItem` | `uint` | The mulch on the soil, or 0. |
| `Weeds` | `bool` | Whether weeds are growing. |
| `Pests` | `bool` | Whether pests are on it. |
| `Watered` | `int` | The watering record. |
| `RegrowthCount` | `int` | How many times it has regrown. |
| `GrowthPaused` | `bool` | Whether its growth is paused. |
| `MutationBerry` | `uint` | The extra berry a mutation adds, or 0. |

### `BerryTreeState.TreeId`

```csharp
public int TreeId { get; init; }
```

The tree, 0 to [`GameBerries.TreeCount`](#gameberriestreecount) − 1.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Berry`

```csharp
public uint Berry { get; init; }
```

The planted berry, a `BERRY_ID_*` value (not an item ID), or 0 for none.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Stage`

```csharp
public BerryStage Stage { get; init; }
```

Its growth stage.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.MinutesUntilNextStage`

```csharp
public int MinutesUntilNextStage { get; init; }
```

Minutes until it grows to its next stage. For ripe berries, it's the minutes until they fall, except with the
immortal-trees control on, when ripe berries never fall.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Yield`

```csharp
public int Yield { get; init; }
```

How many berries it will give, never more than the berry's maximum. It changes at these points:

- With the always-waterable control on, it's set when the tree is planted or placed, as if the tree had grown that far
  without water. With the moisture control on as well, it then drops each hour the soil is dry.
- With always-waterable off, a tree placed already ripe gets its yield when it's placed.
- In every mode, it's worked out again from its current value as the tree leaves flowering, and again as it leaves
  budding for ripe berries.

Weeding and pest bonuses add to it. With the moisture control off, each bonus adds a tenth of its points straight
away, rounded down. With it on, the points build up in [`Watered`](#berrytreestatewatered), together with watering
bonuses, and become extra berries from there.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Moisture`

```csharp
public int Moisture { get; init; }
```

The soil's moisture, 0 to 100, used with the moisture control.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.MulchItem`

```csharp
public uint MulchItem { get; init; }
```

The mulch on the soil, as an item ID such as `ITEM_GOOEY_MULCH`, or 0 for none.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Weeds`

```csharp
public bool Weeds { get; init; }
```

Whether weeds are growing.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Pests`

```csharp
public bool Pests { get; init; }
```

Whether pests are on it.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.Watered`

```csharp
public int Watered { get; init; }
```

The watering record. Without the moisture control, it's one bit for each stage that was watered.

With the moisture control on, it's bonus points toward the next extra berry: watering, weeding and pest bonuses add
to it, and each time it passes 10, 10 points become one more berry. Watering without always-waterable soil also sets
the stage's bit in it, on top of the bonus, so the stage bits and the points are mixed in one number.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.RegrowthCount`

```csharp
public int RegrowthCount { get; init; }
```

How many times the tree has regrown after its berries fell. It withers at 10, or at 15 with Gooey Mulch. With the
immortal-trees control on, ripe berries never fall, so this doesn't grow.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.GrowthPaused`

```csharp
public bool GrowthPaused { get; init; }
```

Whether growth is paused until the player first sees the tree, as for trees the game places itself. Trees the player
plants never pause.

Set when the object is created (`init`), read-only after that.

### `BerryTreeState.MutationBerry`

```csharp
public uint MutationBerry { get; init; }
```

The extra berry a mutation adds to the harvest, a `BERRY_ID_*` value. It's 0 when there's none, when mutations are
off, or while [`GrowthPaused`](#berrytreestategrowthpaused) is `true`.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.Berries`

```csharp
public GameBerries Berries { get; }
```

Berry cultivation through the game's own transactions. See [`GameBerries`](#gameberries).

Read-only.

## `GameBerries`

```csharp
public sealed class GameBerries
```

Grows, cares for and harvests berry trees through the game's own cultivation transactions. Each action is the same
transaction the tree's script and the bag use. So items are taken, berries given, plantings and picks counted, and
picked trees removed exactly once, whichever way the player or a mod does it.

The actions need the current context of an idle field, as
[`ExpansionGame.RunAtFieldBoundary`](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext) gives.
Growth runs on the game's own time update (`BerryTreeTimeUpdate`). The rules come from the `OW_BERRY_*` options,
set with [`GameConfig`](GameConfig.md#gameconfig), such as moisture, always-waterable soil, immortal trees, mulch,
weeds, pests and mutations. Each of these controls is off by default in build 46.

Every action first reads the tree, and throws `ArgumentOutOfRangeException` for a tree ID outside 0 to
[`TreeCount`](#gameberriestreecount) − 1. So an action never reports `InvalidTree`; only
[`CanWater`](#gameberriescanwaterguestcontext-int) does, since it doesn't read the tree first.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var berries = game.Berries;
    var result = berries.Harvest(ctx, 2);
    if (result.Succeeded)
        mod.Log.Info($"Picked {result.Count} of item {result.BerryItem}");
    else if (result.Before.Stage == BerryStage.NoBerry)
        berries.Plant(ctx, 2, (uint)game.Ids.Items["ITEM_ORAN_BERRY"]);
});
```

### `GameBerries.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What berry cultivation needs from the build: the native transactions `ADMG_PlantBerryFromBag`, `ADMG_WaterBerryTree`,
`ADMG_CanWaterBerryTree`, `ADMG_ApplyBerryMulchFromBag`, `ADMG_PullBerryTreeWeeds`, `ADMG_HarvestBerryTree`,
`ADMG_GetBerryTreeMutation` and `ADMG_GetBerryPestSpecies`, `gSaveBlock1Ptr`, the saved trees (`SaveBlock1.berryTrees`
and the `BerryTree` fields inspection reads), `BERRY_TREES_COUNT`, the `BERRY_STAGE_*` stages, `ITEM_CHERI_BERRY` and
`ITEM_GROWTH_MULCH`, and every `ADMG_BERRY_*` result a transaction can return.

Read-only.

### `GameBerries.PestRequirements`

```csharp
public static Requirements PestRequirements { get; }
```

What pest encounters need on top of [`Requirements`](#gameberriesrequirements): the native pest-interaction request,
its getters, its states and every start result.

Read-only.

### `GameBerries.TreeCount`

```csharp
public int TreeCount { get; }
```

How many berry trees the save holds (`BERRY_TREES_COUNT`).

Read-only.

### `GameBerries.Inspect(GuestContext, int)`

```csharp
public BerryTreeState Inspect(GuestContext context, int treeId)
```

Reads a tree as saved, with the mutation berry its harvest would add. Nothing changes.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `treeId` | `int` | The tree, 0 to `TreeCount` − 1. |

**Returns:** the tree. See [`BerryTreeState`](#berrytreestate).

**Warnings.** Throws `ArgumentNullException` if `context` is null, `ArgumentOutOfRangeException` for a tree ID out of
range, and `InvalidOperationException` if the build lacks `Requirements`. Throws `InvalidDataException` for a saved
stage `BerryStage` has no value for. Play never stores one, but a script's `setberrytree` with an unknown stage, or a
direct memory write, can. The actions that read the tree first then throw too.

### `GameBerries.Plant(GuestContext, int, uint)`

```csharp
public BerryActionResult Plant(GuestContext context, int treeId, uint berryItem)
```

Plants a berry from the bag in empty soil (`ADMG_PlantBerryFromBag`). One berry leaves the bag, and the planting is
counted in the game's stats and the day's TV count.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current context of an idle field. |
| `treeId` | `int` | The tree. |
| `berryItem` | `uint` | The berry's item ID, such as `ITEM_ORAN_BERRY`. |

**Returns:** the result: `Completed`, `PlotOccupied`, `NotABerry` or `NotInBag`.

**Warnings.** Throws `InvalidOperationException` if the field isn't idle, plus the exceptions of
[`Inspect`](#gameberriesinspectguestcontext-int).

### `GameBerries.Water(GuestContext, int)`

```csharp
public BerryActionResult Water(GuestContext context, int treeId)
```

Waters a growing plant with the Wailmer Pail (`ADMG_WaterBerryTree`), under the moisture rules in force:

- moisture off: it marks the current stage watered;
- moisture on, always-waterable off: it fills the soil to 100, adds the berry's watering bonus, and marks the current
  stage watered too;
- moisture and always-waterable on: it only fills the soil to 100.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current context of an idle field. |
| `treeId` | `int` | The tree. |

**Returns:** the result: `Completed`, `NotWaterable`, `NoWailmerPail` or `SoilNotDry`.

**Warnings.** The same exceptions as [`Plant`](#gameberriesplantguestcontext-int-uint).

### `GameBerries.CanWater(GuestContext, int)`

```csharp
public BerryActionStatus CanWater(GuestContext context, int treeId)
```

Whether [`Water`](#gameberrieswaterguestcontext-int) would water now, without watering (`ADMG_CanWaterBerryTree`). It
doesn't need an idle field.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `treeId` | `int` | The tree. |

**Returns:** `Completed` if it would, or the reason it wouldn't, including `InvalidTree`.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` if the build lacks
`Requirements`.

### `GameBerries.ApplyMulch(GuestContext, int, uint)`

```csharp
public BerryActionResult ApplyMulch(GuestContext context, int treeId, uint mulchItem)
```

Scatters mulch from the bag on empty soil (`ADMG_ApplyBerryMulchFromBag`). One mulch leaves the bag. It needs the
mulch control.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current context of an idle field. |
| `treeId` | `int` | The tree. |
| `mulchItem` | `uint` | The mulch's item ID, such as `ITEM_GROWTH_MULCH`. |

**Returns:** the result: `Completed`, `MulchDisabled`, `PlotOccupied`, `NotMulch` or `NotInBag`.

**Warnings.** The same exceptions as [`Plant`](#gameberriesplantguestcontext-int-uint).

### `GameBerries.PullWeeds(GuestContext, int)`

```csharp
public BerryActionResult PullWeeds(GuestContext context, int treeId)
```

Pulls the weeds (`ADMG_PullBerryTreeWeeds`), adding the berry's weeding bonus. It needs the weeds control.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current context of an idle field. |
| `treeId` | `int` | The tree. |

**Returns:** the result: `Completed`, `WeedsDisabled` or `NoWeeds`.

**Warnings.** The same exceptions as [`Plant`](#gameberriesplantguestcontext-int-uint).

### `GameBerries.Harvest(GuestContext, int)`

```csharp
public BerryHarvestResult Harvest(GuestContext context, int treeId)
```

Picks ripe berries (`ADMG_HarvestBerryTree`). All of them, and a mutation berry when there is one and mutations are
on, go into the bag only if they all fit. Then the regular berries, not the mutation berry, are added to the day's
count of picked berries, the tree is removed, and its map object, if loaded, is marked just picked.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current context of an idle field. |
| `treeId` | `int` | The tree. |

**Returns:** the harvest. See [`BerryHarvestResult`](#berryharvestresult). Its status is `Completed`, `NotRipe`,
`BagFull` or `MutationBagFull`.

**Warnings.** The same exceptions as [`Plant`](#gameberriesplantguestcontext-int-uint).

### `GameBerries.PestSpecies(GuestContext, uint)`

```csharp
public uint PestSpecies(GuestContext context, uint berry)
```

The Pokémon pests bring to a berry, under the selected colour preset.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `berry` | `uint` | The berry, a `BERRY_ID_*` value. |

**Returns:** the species, or 0 for none.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` if the build lacks
`Requirements`.

### `GameBerries.RequestPestInteraction(int)`

```csharp
public BerryPestRequest RequestPestInteraction(int treeId)
```

Queues the pest encounter of the tree the player faces. At the next idle field boundary, the game checks that the
player faces this tree (the same lookup the A button uses), then runs the tree's own pest script and its wild battle.
The result arrives once the field is idle again, after the script and any battle have ended.

You can call this from any thread. A mod can run one pest encounter at a time.

| Parameter | Type | Meaning |
|---|---|---|
| `treeId` | `int` | The tree. |

**Returns:** the request. See [`BerryPestRequest`](#berrypestrequest).

**Warnings.** Until a check passes, each call checks [`Requirements`](#gameberriesrequirements),
[`PestRequirements`](#gameberriespestrequirements) and [`Capabilities.FieldBoundary`](Capabilities.md#capabilitiesfieldboundary),
and throws if the build lacks any of them. If the request faults on the game thread (`Faulted`), the exception is
rethrown there, inside your mod's field boundary work, and blamed on your mod. A faulted encounter is ended in the
game too, so later requests can start. A request that reaches the field while this mod already has an encounter
running is `Rejected` with `Busy`.
