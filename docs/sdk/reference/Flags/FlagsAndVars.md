# FlagsAndVars.cs

Source: `src/EmeraldExpansion.Sdk/Flags/FlagsAndVars.cs`. Namespace: `EmeraldExpansion.Sdk`.

Reading and writing the game's flags and vars, and reserving the free ones for your mod. Get them from
[`ExpansionGame.Flags` and `ExpansionGame.Vars`](../ExpansionGame.Flags.md#expansiongameflags).
[Flags and vars](https://github.com/WeAreAllYokoi/eesdk/wiki/Flags-and-vars) shows how to use them.

## `ExpansionFlags`

```csharp
public sealed class ExpansionFlags : FlagVarStore
```

The game's flags.

[`Get`](#expansionflagsgetguestcontext-uint), [`Set`](#expansionflagssetguestcontext-uint) and
[`Clear`](#expansionflagsclearguestcontext-uint) call the game's own `FlagGet`, `FlagSet` and `FlagClear` from your
callback. So other mods' hooks on those functions, and [`GameEvents.FlagChanged`](../Events/GameEvents.md#gameeventsflagchanged),
see your change.

Every ID is checked against the build's rules first, and one the game would refuse never reaches the game. That
matters, because the game counts each refused ID as a state rejection, and a rejection while a battle is starting
abandons the battle.

**Example:**

```csharp
uint badge = game.Flags.IdOf("FLAG_BADGE01_GET");
game.RunAtFieldBoundary(ctx =>
{
    if (!game.Flags.Get(ctx, badge))
    {
        game.Flags.Set(ctx, badge);
    }
});
bool fromSave = game.Flags.ReadSaved(badge);   // any thread, no game code
```

### `ExpansionFlags.Get(GuestContext, uint)`

```csharp
public bool Get(GuestContext context, uint id)
```

Whether a flag is set, as the game's `FlagGet` says.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current callback's context: an event's `Guest`, a field boundary callback's argument, or a hook's context. |
| `id` | `uint` | The flag. |

**Returns:** `true` if the flag is set.

**Warnings.** Nothing is called, and an exception is thrown, in these cases:

- `ArgumentNullException`: `context` is null.
- `ArgumentOutOfRangeException`: the game refuses `id`.
- `InvalidOperationException`: you're not on the game thread, `context` isn't the current one, or `id` is a saved flag
  and the game hasn't set up its save blocks yet.

### `ExpansionFlags.Set(GuestContext, uint)`

```csharp
public void Set(GuestContext context, uint id)
```

Sets a flag with the game's `FlagSet`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current callback's context. |
| `id` | `uint` | The flag. |

**When it fires:** `FlagSet` runs, so `FlagChanged` is raised if the flag wasn't already set (never for flag 0).

**Warnings.** The same exceptions as [`Get`](#expansionflagsgetguestcontext-uint), and nothing is called when one is
thrown.

### `ExpansionFlags.Clear(GuestContext, uint)`

```csharp
public void Clear(GuestContext context, uint id)
```

Clears a flag with the game's `FlagClear`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current callback's context. |
| `id` | `uint` | The flag. |

**When it fires:** `FlagClear` runs, so `FlagChanged` is raised if the flag was set.

**Warnings.** The same exceptions as [`Get`](#expansionflagsgetguestcontext-uint), and nothing is called when one is
thrown.

### `ExpansionFlags.ReadSaved(uint)`

```csharp
public bool ReadSaved(uint id)
```

Reads a saved flag, one that's temporary, persistent or daily, straight from `SaveBlock1`, without calling the game.
So it works on any thread and outside a callback. Off the game thread, the value is a snapshot that may be a frame old.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag. |

**Returns:** `true` if the flag is set.

**Warnings.** Throws `ArgumentOutOfRangeException` if `id` isn't a flag in `SaveBlock1` (use `Get` for those), and
`InvalidOperationException` if the game hasn't set up its save blocks yet.

### `ExpansionFlags.TryReadSaved(uint, bool)`

```csharp
public bool TryReadSaved(uint id, out bool value)
```

Reads a saved flag like [`ReadSaved`](#expansionflagsreadsaveduint), but returns `false` instead of throwing while the
game has no save blocks: before it boots, or between a reset and the copyright screen.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag. |
| `value` | `bool` | The flag's value, or `false` when it couldn't be read. |

**Returns:** `true` if the save blocks were there to read.

**Warnings.** Still throws `ArgumentOutOfRangeException` if `id` isn't a flag in `SaveBlock1`.

## `ExpansionVars`

```csharp
public sealed class ExpansionVars : FlagVarStore
```

The game's vars.

[`Get`](#expansionvarsgetguestcontext-uint) and [`Set`](#expansionvarssetguestcontext-uint-uint) call the game's own
`VarGet` and `VarSet` from your callback, so other mods' hooks on them, and
[`GameEvents.VarChanged`](../Events/GameEvents.md#gameeventsvarchanged), see your change. As with flags, every ID is
checked against the build's rules first, and one the game would refuse never reaches the game.

**Example:**

```csharp
uint steps = game.Vars.Reserve("VAR_UNUSED_0x40F7");
game.RunAtFieldBoundary(ctx => game.Vars.Set(ctx, steps, game.Vars.Get(ctx, steps) + 1));
```

### `ExpansionVars.MaxValue`

```csharp
public uint MaxValue { get; }
```

The largest value a var holds on this build: 65,535, or 4,294,967,295 on a registry-capable build, as the build's
`VarSet` prototype says.

Read-only.

### `ExpansionVars.Get(GuestContext, uint)`

```csharp
public uint Get(GuestContext context, uint id)
```

A var's value, as the game's `VarGet` says.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current callback's context. |
| `id` | `uint` | The var. |

**Returns:** the value. On a build whose `VarGet` returns 16 bits, only those 16 bits.

**Warnings.** The same exceptions as [`ExpansionFlags.Get`](#expansionflagsgetguestcontext-uint), and nothing is
called when one is thrown.

### `ExpansionVars.Set(GuestContext, uint, uint)`

```csharp
public void Set(GuestContext context, uint id, uint value)
```

Sets a var with the game's `VarSet`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The current callback's context. |
| `id` | `uint` | The var. |
| `value` | `uint` | The new value, up to [`MaxValue`](#expansionvarsmaxvalue). |

**When it fires:** `VarSet` runs, so `VarChanged` is raised if the value changed.

**Warnings.** Throws `ArgumentOutOfRangeException` if `value` is more than `MaxValue`, plus the same exceptions as
`ExpansionFlags.Get`; nothing is called in any of those cases. If the game's `VarSet` then reports that it found no
storage for the var, that throws `InvalidOperationException`, because it means the build's layout doesn't match the
running game.

### `ExpansionVars.ReadSaved(uint)`

```csharp
public uint ReadSaved(uint id)
```

Reads a saved var, one that's temporary or persistent, straight from `SaveBlock1`, without calling the game. So it
works on any thread and outside a callback. Off the game thread, the value is a snapshot that may be a frame old.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The var. |

**Returns:** the value.

**Warnings.** Throws `ArgumentOutOfRangeException` if `id` isn't a var in `SaveBlock1` (use `Get` for those), and
`InvalidOperationException` if the game hasn't set up its save blocks yet.

### `ExpansionVars.TryReadSaved(uint, uint)`

```csharp
public bool TryReadSaved(uint id, out uint value)
```

Reads a saved var like [`ReadSaved`](#expansionvarsreadsaveduint), but returns `false` instead of throwing while the
game has no save blocks.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The var. |
| `value` | `uint` | The value, or 0 when it couldn't be read. |

**Returns:** `true` if the save blocks were there to read.

**Warnings.** Still throws `ArgumentOutOfRangeException` if `id` isn't a var in `SaveBlock1`.

## `FlagVarKind`

```csharp
public enum FlagVarKind
```

What the game does with a flag or var ID. Ask with [`FlagVarStore.Kind`](#flagvarstorekinduint).

| Value | Number | Meaning |
|---|---|---|
| `Invalid` | 0 | The game refuses the ID, and its accessor records a state rejection. Never pass one. |
| `None` | 1 | Flag 0. The game accepts it and stores nothing: it always reads `false`, and setting it does nothing. |
| `Saved` | 2 | In `SaveBlock1`, and kept in the GBA save. The game clears these only for a new game, apart from some it clears itself through `FlagClear` or `VarSet`, such as `FLAG_SYS_USE_STRENGTH` and four other system flags on every map load, and the Mystery Gift vars. |
| `Temp` | 3 | In `SaveBlock1`, but cleared on every map load (`ClearTempFieldEventData`). |
| `Daily` | 4 | In `SaveBlock1`, kept in the save, and cleared when the day changes (`ClearDailyFlags`). |
| `Special` | 5 | Scratch the game never saves: the special flags, the special vars (which point into RAM), and ADMG's native and text-colour scratch. |
| `UnsavedExtended` | 6 | One of ADMG's extended banks that the save doesn't keep: the Kanto flags or vars on a build without their regional save section, and the feature bindings on a build whose feature-state contract doesn't list their bank. In RAM only, and cleared for a new game. |
| `SavedExtended` | 7 | One of ADMG's banks outside `SaveBlock1` that the save keeps in a section of its own. These are the Kanto flags and vars, in the regional sections; the feature bindings, which the platform keeps in its `platform/feature-state` section, each slot by its binding's name; and the defeat flags of trainers that mods add, from `0x10000` up. The Kanto ones and the feature bindings are cleared for a new game, and the Kanto daily flags with the daily flags. There's one defeat flag per added trainer, zeroed when the game boots. |

## `FlagVarStore`

```csharp
public abstract class FlagVarStore
```

What flags and vars have in common: which IDs the game accepts, how it keeps them, and reservations of the saved IDs
that no game code uses. [`ExpansionFlags`](#expansionflags) and [`ExpansionVars`](#expansionvars) add the reads and
writes.

### `FlagVarStore.Rules`

```csharp
public FlagVarRules Rules { get; }
```

The build's rules for these IDs: its ranges, the IDs it refuses inside them, and the free saved IDs. See
[`FlagVarRules`](../Layout/SdkLayout.md#flagvarrules).

Read-only.

### `FlagVarStore.Names`

```csharp
public IdTable Names { get; }
```

The build's names for these IDs: its `FLAG_` or `VAR_` macros.

Read-only.

### `FlagVarStore.Kind(uint)`

```csharp
public FlagVarKind Kind(uint id)
```

What the game does with an ID.

IDs are 32 bits. On build 46 the defeat flags of added trainers start at `0x10000`, and an ID there is valid only while
there's a trainer that many places past the first added one. That uses the game's count at the moment you ask.
[`FlagVarRules.RegionOf`](../Layout/SdkLayout.md#flagvarrulesregionofuint) gives the details of an ID's range.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** the ID's kind, or `FlagVarKind.Invalid` if the game refuses it now.

### `FlagVarStore.IsValid(uint)`

```csharp
public bool IsValid(uint id)
```

Whether the game accepts an ID now, so its accessors record no state rejection for it.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** `true` if the game accepts it.

### `FlagVarStore.IsSaved(uint)`

```csharp
public bool IsSaved(uint id)
```

Whether an ID lives in `SaveBlock1`, and so goes into the GBA save. Temporary IDs do too, although every map load
clears them. The banks the save keeps in sections of their own are `FlagVarKind.SavedExtended`, and this returns
`false` for them.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** `true` if it's in `SaveBlock1`.

### `FlagVarStore.IdOf(string)`

```csharp
public uint IdOf(string name)
```

The ID of one of the build's `FLAG_` or `VAR_` names, checked to be one the game accepts.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The name, such as `FLAG_BADGE01_GET`. |

**Returns:** the ID.

**Warnings.** Throws `ArgumentNullException` if `name` is null, `KeyNotFoundException` if the build has no such name,
and `ArgumentOutOfRangeException` if the name's value is an ID the game refuses.

### `FlagVarStore.Reserve(uint)`

```csharp
public void Reserve(uint id)
```

Claims a free saved ID for your mod, so that no other mod that reserves IDs claims it too. A free ID is one that no
code, script or data of the build uses ([`FlagVarRules.Free`](../Layout/SdkLayout.md#flagvarrulesfree)).

The reservation lasts while your mod is loaded, and goes with it if your mod fails to load. Reserving an ID you've
already reserved does nothing. Reserve in your mod's `Load`, so that a conflict fails your load and names the other
mod.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The free saved ID. |

**Warnings.** Only mods that reserve take part. Game code, and mods that write the ID without reserving it, know
nothing of the reservation. ADMG sets aside no GBA save space for mods
([`FlagVarRules.FreeCaution`](../Layout/SdkLayout.md#flagvarrulesfreecaution)), so whatever you keep in a free ID is in
the player's save at your own risk. Throws `ArgumentOutOfRangeException` if `id` isn't one of the free saved IDs, and
`InvalidOperationException` if another loaded mod has reserved it or your mod isn't loaded.

### `FlagVarStore.Reserve(string)`

```csharp
public uint Reserve(string name)
```

Reserves the free saved ID with this name, such as `FLAG_UNUSED_0x020`, and returns it. See
[`Reserve(uint)`](#flagvarstorereserveuint).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The ID's name. |

**Returns:** the ID.

**Warnings.** Throws `ArgumentNullException` if `name` is null, `KeyNotFoundException` if the build has no such name,
`ArgumentOutOfRangeException` if its ID isn't a free saved ID, and `InvalidOperationException` as `Reserve(uint)` does.

### `FlagVarStore.ReservedBy(uint)`

```csharp
public string? ReservedBy(uint id)
```

Who reserved an ID.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `uint` | The flag or var. |

**Returns:** the ID of the loaded mod that reserved it, or `null` if none did.
