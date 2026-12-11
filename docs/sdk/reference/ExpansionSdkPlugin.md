# ExpansionSdkPlugin.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionSdkPlugin.cs`. Namespace: `EmeraldExpansion.Sdk`.

The SDK as the host starts it: a game SDK plugin. Mods never use it; they [`Attach`](ExpansionSdk.md#expansionsdkattachmod)
to the game, and this page is for whoever works on the SDK or a host.

## `ExpansionSdkPlugin`

```csharp
public sealed class ExpansionSdkPlugin : IGamePlugin
```

The Emerald Expansion SDK as a game SDK plugin: the host starts it before mods load and calls its steps in order. It selects the build's descriptor and registers the SDK's capabilities, installs the content registry, the game's graphics and sounds, behaviour dispatch and event scripts; once mods have loaded it provides the link session, the audio mixer, the scene presentation and the maps' clashes; and once the game is prepared its asset catalog reads the ROM the game holds. The game's graphics, sounds and event scripts are each installed on their own: one that fails is logged and the others are installed. A failure in the content registry or behaviour dispatch stops the plugin.

The host carries the SDK as a plugin package, `emerald-expansion-sdk.zip`: its `mod.json` and the SDK's assembly.
The package is the SDK's mod in the player's list, built into the host.

### `ExpansionSdkPlugin.GameId`

```csharp
public string GameId { get; }
```

The mod game id the SDK serves: `emerald-expansion`.

Read-only.

### `ExpansionSdkPlugin.ApiVersion`

```csharp
public SemanticVersion ApiVersion { get; }
```

The ModApi version the SDK is built against.

Read-only.

### `ExpansionSdkPlugin.Register(IPluginContext)`

```csharp
public bool Register(IPluginContext context)
```

Binds the SDK to the host, selects the running build's API descriptor by its ROM's SHA-1, and registers the SDK's capabilities.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context. |

**Returns:** `true` if the host carries a descriptor for the build. Without one, the SDK still registers, and features that need the build's facts refuse.

**Warnings.** Throws `InvalidDataException`: the build's carried descriptor is malformed; nothing was registered.

### `ExpansionSdkPlugin.Install(IPluginContext)`

```csharp
public void Install(IPluginContext context)
```

Installs the content registry, the game's graphics, behaviour dispatch, event scripts and the game's sounds, before mods load.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context. |

### `ExpansionSdkPlugin.ModsLoaded(IPluginContext)`

```csharp
public void ModsLoaded(IPluginContext context)
```

Does nothing: the SDK's work at this point is in [`Freezing`](#expansionsdkpluginfreezingiplugincontext).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context. |

### `ExpansionSdkPlugin.Freezing(IPluginContext)`

```csharp
public void Freezing(IPluginContext context)
```

Provides the link session, the host's audio mixer, the scene presentation and the maps' clashes as platform services.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context. |

### `ExpansionSdkPlugin.Prepared(IPluginContext)`

```csharp
public void Prepared(IPluginContext context)
```

Points the SDK's asset catalog at the ROM the game holds, so the process keeps one copy of the ROM. If the two differ, it logs a warning and the catalog keeps its own copy.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context. |

### `ExpansionSdkPlugin.Describe()`

```csharp
public string Describe()
```

The line the host logs once the SDK registered: its version, the build, and whether the build is validated.

**Returns:** The line.
