# ExpansionGame.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.cs`. Namespace: `EmeraldExpansion.Sdk`.

The running game, as one mod sees it, and its core members: the build's facts, symbols and functions, and running
work at the field boundary. `ExpansionGame` is a partial class; the `ExpansionGame.*.md` pages beside this one cover
its other members, one page per source file.

## `ExpansionGame`

```csharp
public sealed class ExpansionGame
```

The running Emerald Expansion build, as one mod sees it. Get it from [`ExpansionSdk.Attach`](ExpansionSdk.md#expansionsdkattachmod)
in your mod's `Load`. Everything it installs, such as hooks, wrappers and field boundary work, belongs to that mod.

Symbols, functions and hooks work on every build. Everything else needs the build's facts (struct layouts, names and
prototypes), which come from its game API descriptor. On a build without one ([`HasDescriptor`](#expansiongamehasdescriptor)
is `false`), those features refuse with a message saying the build has no API descriptor.

Each feature checks what it needs from the build the first time you use it, and refuses with the exact item the build
lacks. Most features throw `InvalidOperationException` then, including for a missing descriptor. A few throw
`NotSupportedException` when the descriptor is missing: [`Layout`](#expansiongamelayout), [`Ids`](#expansiongameids),
and the features checked through [`RequireCapability`](#expansiongamerequirecapabilitystring), such as
[`Flags`](ExpansionGame.Flags.md#expansiongameflags), [`Vars`](ExpansionGame.Flags.md#expansiongamevars) and the
[`Events`](ExpansionGame.Events.md#expansiongameevents) that need facts. A feature that failed its check throws
again each time you get it.

**Example:**

```csharp
public void Load(Mod mod)
{
    var game = ExpansionSdk.Attach(mod);
    if (!game.HasDescriptor)
    {
        mod.Log.Info("No API descriptor for this build: only symbols, functions and hooks work.");
        return;
    }

    game.RunAtFieldBoundary(ctx => mod.Log.Info($"In the field on {game.Location}"));
}
```

### `ExpansionGame.Mod`

```csharp
public Mod Mod { get; }
```

The mod this game belongs to. See [`Mod`](platform/Mod.md).

Read-only.

### `ExpansionGame.HasDescriptor`

```csharp
public bool HasDescriptor { get; }
```

Whether the running build has a game API descriptor, so the features that need its facts work.

Read-only.

### `ExpansionGame.IsValidatedBuild`

```csharp
public bool IsValidatedBuild { get; }
```

Whether the running build passed the SDK's verification, as recorded in ADMG-101's
`target-profiles/api-descriptors/validated.json`. A build that isn't validated still runs; this says only whether the
SDK was checked against it.

Read-only.

### `ExpansionGame.Layout`

```csharp
public SdkLayout Layout { get; }
```

The build's layout: struct offsets, constants, tables, flag and var rules, names and prototypes. See
[`SdkLayout`](Layout/SdkLayout.md#sdklayout).

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no API descriptor.

### `ExpansionGame.Identity`

```csharp
public ApiDescriptorIdentity Identity { get; }
```

Which build is running: the descriptor's provenance, such as its game ID, recipe number, ROM SHA-1 and size, ELF
hash and compiler.

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no API descriptor.

### `ExpansionGame.Ids`

```csharp
public GameIds Ids { get; }
```

The build's names for species, moves, items, flags, maps and the rest. See [`GameIds`](Ids/GameIds.md#gameids).

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no API descriptor.

### `ExpansionGame.Symbols`

```csharp
public IGameSymbols Symbols { get; }
```

The addresses of the build's symbols, resolved in the loaded game. It works on every build. See
[`GameSymbols`](platform/IGameSymbols.md).

Read-only.

### `ExpansionGame.Functions`

```csharp
public IGameFunctions Functions { get; }
```

The build's functions, by name: hook, wrap, replace and call them. It works on every build. `Call` needs the
descriptor, for the function's prototype; `CallUnvalidated` doesn't. See [`GameFunctions`](platform/IGameFunctions.md).

Read-only.

### `ExpansionGame.RequireCapability(string)`

```csharp
public void RequireCapability(string capability)
```

Checks an SDK capability's requirements against the running build. The SDK's own features call it before they hook
anything; a mod can call it to fail early, with the exact item, before relying on a feature. A capability that passes
isn't checked again for this mod.

| Parameter | Type | Meaning |
|---|---|---|
| `capability` | `string` | The capability's ID, one of the [`Capabilities`](Capabilities.md#capabilities) constants. |

**Warnings.** Throws `ArgumentNullException` if `capability` is null. Throws `InvalidOperationException` if a
requirement doesn't hold; the message names each one. Throws `NotSupportedException` if the capability needs the
build's API descriptor and there's none.

### `ExpansionGame.RunAtFieldBoundary(Action<GuestContext>)`

```csharp
public void RunAtFieldBoundary(Action<GuestContext> work)
```

Runs `work` at the next moment it's safe to change gameplay state from the overworld.

That moment is the start of a frame, before any of the frame's callbacks, tasks or scripts run, when the field is idle
([`IsFieldIdle`](#expansiongameisfieldidleguestcontext)). Until then the work waits, across as many frames as it
takes. Work queued earlier runs first. A game reset drops work that's still waiting.

You can call this from any thread. The work runs on the game thread, inside your mod's hook, so whatever it throws is
blamed on your mod.

| Parameter | Type | Meaning |
|---|---|---|
| `work` | `Action<GuestContext>` | What to run, given the game thread's context. |

**When it fires:** `work` runs once, at the first idle field boundary.

**Warnings.** Throws `ArgumentNullException` if `work` is null. Until a check passes, each call checks
[`Capabilities.FieldBoundary`](Capabilities.md#capabilitiesfieldboundary): it throws `InvalidOperationException` if
the build lacks something the field boundary needs, and `NotSupportedException` if the build has no API descriptor.

**Example:**

```csharp
game.RunAtFieldBoundary(ctx => game.Functions.Call(ctx, "HealPlayerParty"));
```

### `ExpansionGame.IsFieldIdle(GuestContext)`

```csharp
public bool IsFieldIdle(GuestContext context)
```

Whether the field is idle: the main callback is `CB2_Overworld`, no script is running, field controls aren't locked,
and no battle is on. It calls game functions, so it needs the current context on the game thread.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |

**Returns:** `true` if the field is idle.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread
or with a context that isn't the current one. Throws the same capability exceptions as
[`RunAtFieldBoundary`](#expansiongamerunatfieldboundaryactionguestcontext).
