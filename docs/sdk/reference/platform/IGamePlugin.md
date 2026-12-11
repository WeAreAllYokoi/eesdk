# IGamePlugin

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Plugins`.

What a game SDK implements so the host can start it. The Emerald Expansion SDK's
[`ExpansionSdkPlugin`](../ExpansionSdkPlugin.md) is one; a mod doesn't implement it.

## `IGamePlugin`

```csharp
public interface IGamePlugin
```

A game SDK: the code that teaches the host one game's data, scripts, assets and audio, and that the game's mods build on. A plugin is a mod package whose assembly declares a single public, non-abstract class implementing this interface; the host creates it through its parameterless constructor. A host loads plugins before mods, and every mod binds to the same loaded copy.

A host calls the steps in order: [`Register`](#igamepluginregisteriplugincontext) once the game's build is known, [`Install`](#igameplugininstalliplugincontext) before mods load, [`ModsLoaded`](#igamepluginmodsloadediplugincontext) once they have, [`Freezing`](#igamepluginfreezingiplugincontext) as relocations freeze, and [`Prepared`](#igamepluginpreparediplugincontext) once the game is prepared.

### `IGamePlugin.Register(IPluginContext)`

```csharp
bool Register(IPluginContext context)
```

Registers the plugin for the running build: its API descriptor, chosen by the ROM's SHA-1, and the capabilities mods may require. Returns false when the host carries no descriptor for this build; a host logs [`Describe`](#igameplugindescribe)'s line as a warning then, not as information.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context, the same at every step. |

**Returns:** `true` if it has what this build needs.

### `IGamePlugin.Install(IPluginContext)`

```csharp
void Install(IPluginContext context)
```

Sets up what has to exist before mods load: behaviours, scripts, assets and audio.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context, the same at every step. |

### `IGamePlugin.ModsLoaded(IPluginContext)`

```csharp
void ModsLoaded(IPluginContext context)
```

Called once every mod has loaded, as the relocations freeze, right before [`Freezing`](#igamepluginfreezingiplugincontext).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context, the same at every step. |

### `IGamePlugin.Freezing(IPluginContext)`

```csharp
void Freezing(IPluginContext context)
```

Called as the relocations freeze, right after [`ModsLoaded`](#igamepluginmodsloadediplugincontext), before the game is prepared.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context, the same at every step. |

### `IGamePlugin.Prepared(IPluginContext)`

```csharp
void Prepared(IPluginContext context)
```

Called once the game is prepared: every mod has loaded and everything that composes as the relocations freeze has, so the game's ROM and tables are final.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `IPluginContext` | The host's context, the same at every step. |

### `IGamePlugin.Describe()`

```csharp
string Describe()
```

A one-line description of what the plugin registered, for the host log.

**Returns:** The line.

### `IGamePlugin.GameId`

```csharp
string GameId { get; }
```

The mod game id this plugin serves, such as `emerald-expansion`.

Read-only.

### `IGamePlugin.ApiVersion`

```csharp
SemanticVersion ApiVersion { get; }
```

The ModApi version the plugin was built against. A host refuses a plugin outside the range it supports.

Read-only.
