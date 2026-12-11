# ExpansionSdk.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionSdk.cs`. Namespace: `EmeraldExpansion.Sdk`.

The SDK's entry point. A mod calls [`Attach`](#expansionsdkattachmod) to get the running game; the host calls the
rest to set the SDK up.

## `ExpansionSdk`

```csharp
public static class ExpansionSdk
```

The Emerald Expansion mod SDK.

Your mod attaches to the running game in `Load`, and declares `"dependencies": ["emerald-expansion-sdk:^0.2.0"]` in
its `mod.json`. That dependency is what lets a host without the SDK refuse the mod cleanly, instead of the mod failing
inside its own code.

The SDK runs on every Emerald Expansion build, and never refuses one for being a different build. It gets the running
build's facts (struct offsets, names and prototypes) from the game API descriptor whose ROM SHA-1 matches the running
ROM. A build without a descriptor still gets symbols, functions and hooks; only the features that need the build's
facts refuse, with a message saying the build has no API descriptor. Whether your mod can run is checked against its
`requires` block, and then by each feature as you use it
([`ExpansionGame.RequireCapability`](ExpansionGame.md#expansiongamerequirecapabilitystring)).

**Example:**

```csharp
public sealed class MyMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        int pikachu = game.Ids.Species["SPECIES_PIKACHU"];
        game.Functions.Hook("FlagSet", ctx => mod.Log.Info($"FlagSet(0x{ctx.Argument(0):X})"));
    }
}
```

### `ExpansionSdk.ModId`

```csharp
public const string ModId = "emerald-expansion-sdk"
```

The ID of the SDK's built-in mod. Mods that use the SDK depend on it.

Read-only.

### `ExpansionSdk.ModGameId`

```csharp
public const string ModGameId = "emerald-expansion"
```

The game ID that Emerald Expansion mods name in their `mod.json` (`game_id`).

Read-only.

### `ExpansionSdk.Dependency`

```csharp
public const string Dependency = "emerald-expansion-sdk:^0.2.0"
```

The dependency entry a mod's `mod.json` carries: any 0.2.x version of the SDK.

Read-only.

### `ExpansionSdk.Version`

```csharp
public static SemanticVersion Version { get; }
```

The SDK's version, which is also its built-in mod's version: 0.2.11. Mods depend on it through `Dependency`.

Read-only.

### `ExpansionSdk.DescribedGameIds`

```csharp
public static IReadOnlyList<string> DescribedGameIds { get; }
```

The game IDs of the Emerald Expansion builds whose API descriptor the platform carries, including descriptors carried
at run time. It says which builds the SDK has facts for, not which builds it runs on.

Read-only.

### `ExpansionSdk.Layout`

```csharp
public static SdkLayout? Layout { get; }
```

The layout of the build the host registered, or that [`Attach`](#expansionsdkattachmod) selected from the ROM in
memory. It's `null` when neither has happened, or the build has no descriptor. A mod uses
[`ExpansionGame.Layout`](ExpansionGame.md#expansiongamelayout) instead.

Read-only.

### `ExpansionSdk.Attach(Mod)`

```csharp
public static ExpansionGame Attach(Mod mod)
```

Attaches your mod to the running build. Call it in your mod's `Load`. Calling it again for the same mod returns the
same game. It doesn't refuse a build for being a different one.

Everything you install through the game it returns (hooks, wrappers, field boundary work) belongs to your mod.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | Your mod, as `Load` receives it. |

**Returns:** the running game, as your mod sees it. See [`ExpansionGame`](ExpansionGame.md#expansiongame).

**Warnings.** Throws `ArgumentNullException` if `mod` is null, and `InvalidDataException` if the descriptor the
platform carries for the build is malformed. Throws `InvalidOperationException` if:

- no game assembly is loaded, or more than one is;
- your `mod.json` doesn't depend on [`ModId`](#expansionsdkmodid);
- its `requires` block is malformed, or a requirement in it doesn't hold on this build. The message names the item.

