# IPluginContext

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Plugins`.

What the host hands a game SDK plugin at each of its steps. A mod never sees it: the plugin builds its own API from it,
and mods use that API.

## `IPluginContext`

```csharp
public interface IPluginContext
```

What the host gives a plugin at each step: the running game, its build's descriptor, the machine it runs on, and the platform services a game SDK builds its own features from. The same context is passed to every step.

Without a loaded game, as when the launcher asks the host for its mods report, a host can call only
[`Register`](IGamePlugin.md#igamepluginregisteriplugincontext), and a member that needs the game throws
`InvalidOperationException`.

### `IPluginContext.CreateSymbols(GameApiDescriptor?)`

```csharp
IGameSymbols CreateSymbols(GameApiDescriptor? descriptor = null)
```

Symbols for the running game, with `descriptor`'s names and prototypes when given.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor?` | The build's descriptor, or null for the game's own symbols only. |

**Returns:** The symbols.

### `IPluginContext.CreateFunctions(Mod, GameApiDescriptor?)`

```csharp
IGameFunctions CreateFunctions(Mod owner, GameApiDescriptor? descriptor)
```

Hooks and calls on the game's functions by name, owned by `owner`.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | The mod that owns the hooks, so a failing hook is blamed on it. A plugin passes its own [`Mod`](#iplugincontextmod). |
| `descriptor` | `GameApiDescriptor?` | The build's descriptor, whose prototypes check calls, or null to call without checking. |

**Returns:** The functions.

### `IPluginContext.CreateContentRegistry(GameApiDescriptor, IEnumerable<ContentKind>, Func<string, byte[]>, ISaveStore?)`

```csharp
IContentRegistry CreateContentRegistry(GameApiDescriptor descriptor, IEnumerable<ContentKind> kinds, Func<string, byte[]> encodeText, ISaveStore? store)
```

Creates the content registry for the build: `kinds` are the content kinds the plugin defines, `encodeText` turns a string into the game's text encoding, and `store` keeps the ID map.

The registry comes installed: mods can add content to it from then on.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor` | The build's descriptor, which has the tables' row layouts. |
| `kinds` | `IEnumerable<ContentKind>` | The content kinds, one per table mods can add rows to. |
| `encodeText` | `Func<string, byte[]>` | Turns a string into the game's text encoding. |
| `store` | `ISaveStore?` | The save that keeps the IDs added content was given, or null to give new IDs each run. |

**Returns:** The registry.

### `IPluginContext.RegisterCapabilities(CapabilitySet)`

```csharp
void RegisterCapabilities(CapabilitySet capabilities)
```

Registers the capabilities the plugin offers, so the host checks every mod's `requires` block against them before any mod loads. Call it from [`Register`](IGamePlugin.md#igamepluginregisteriplugincontext).

| Parameter | Type | Meaning |
|---|---|---|
| `capabilities` | `CapabilitySet` | The capabilities, under the mod game id they belong to. |

**Warnings.** Throws `ArgumentException`: two capabilities have one id, an id is malformed or one the host offers itself, an id of the set is blank, or a field is listed twice. Throws `FormatException`: a capability's requirements are malformed. Throws `InvalidOperationException`: another game SDK already registered the capabilities of this mod game id.

### `IPluginContext.CreateRequirementChecker(GameApiDescriptor?, bool)`

```csharp
IRequirementChecker CreateRequirementChecker(GameApiDescriptor? descriptor, bool isValidatedBuild)
```

A checker of requirements against the running game, with `descriptor`'s facts when given, and the capabilities registered for it.

| Parameter | Type | Meaning |
|---|---|---|
| `descriptor` | `GameApiDescriptor?` | The build's descriptor, or null to check without descriptor facts. |
| `isValidatedBuild` | `bool` | Whether the build passed its SDK verification, which a compatible result reports. |

**Returns:** The checker.

### `IPluginContext.ManifestRequirements(Mod)`

```csharp
Requirements ManifestRequirements(Mod mod)
```

The `requires` block of `mod`'s `mod.json`, or [`Empty`](Requirements.md#requirementsempty) when it has none.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | The mod. |

**Returns:** Its requirements.

**Warnings.** Throws `FormatException`: the block is malformed; the message names the item.

### `IPluginContext.Info(string)`

```csharp
void Info(string message)
```

Writes a line to the host log.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | The line. |

### `IPluginContext.Warn(string)`

```csharp
void Warn(string message)
```

Writes a warning to the host log.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | The warning. |

### `IPluginContext.Error(string)`

```csharp
void Error(string message)
```

Writes an error to the host log: something the plugin offers doesn't work on this build.

| Parameter | Type | Meaning |
|---|---|---|
| `message` | `string` | The error, saying what doesn't work. |

### `IPluginContext.Mod`

```csharp
Mod Mod { get; }
```

The plugin's own mod: it owns the hooks the plugin adds and provides its services to the game's mods.

Read-only.

### `IPluginContext.GameId`

```csharp
string GameId { get; }
```

The game profile's id, such as `emerald-expansion-1.18.0-d3a8882-admg101-r46`.

Read-only.

### `IPluginContext.RomSha1`

```csharp
string RomSha1 { get; }
```

The SHA-1 of the ROM the game was prepared from, which selects the build's descriptor.

Read-only.

### `IPluginContext.Descriptors`

```csharp
IDescriptorCatalog Descriptors { get; }
```

The descriptors the host carries, and whether this build's has been validated.

Read-only.

### `IPluginContext.Descriptor`

```csharp
GameApiDescriptor? Descriptor { get; }
```

This build's API descriptor, or null when the host carries none for it.

Read-only.

### `IPluginContext.Surface`

```csharp
IGameSurface Surface { get; }
```

The prepared game's functions and data symbols, looked up by name.

Read-only.

### `IPluginContext.Machine`

```csharp
IGuestMachine Machine { get; }
```

The machine the game runs on: its memory, guest calls and relocations.

Read-only.

### `IPluginContext.StoredRom`

```csharp
ReadOnlyMemory<byte>? StoredRom { get; }
```

The validated ROM the game was prepared from, or null when the host has no stored copy. Read it during a step; don't keep it.

Read-only.

### `IPluginContext.StoredGame`

```csharp
GameImage? StoredGame { get; }
```

The same ROM read by the game's addresses: the cartridge, and an extended ROM's data past it. See
[`GameImage`](GameImage.md). Null when the host has no stored copy. Read it during a step; don't keep it. A host that
predates extended ROMs gives the stored file as a cartridge.

Read-only.

### `IPluginContext.DataSymbols`

```csharp
IEnumerable<(string Name, uint Address)> DataSymbols { get; }
```

The prepared game's data symbols, by name and original address.

Read-only.

### `IPluginContext.ContentStore`

```csharp
ISaveStore? ContentStore { get; }
```

The native save that keeps content IDs, or null when the game has no native save.

Read-only.

### `IPluginContext.Mixer`

```csharp
IAudioMixer Mixer { get; }
```

The host's audio mixer, which the plugin provides to mods as a platform service.

Read-only.

### `IPluginContext.AudioRouting`

```csharp
IAudioRouting AudioRouting { get; }
```

The mods' claims on the game's sounds, which the plugin's audio routes.

Read-only.

### `IPluginContext.LinkSession`

```csharp
ILinkSessionSource LinkSession { get; }
```

The host's link session, which the plugin hands to the game's mods.

Read-only.

### `IPluginContext.Netplay`

```csharp
INetplayRoom? Netplay { get; }
```

Online rooms through the player's launcher, when the host offers them; `null` from a host that doesn't. See
[`INetplayRoom`](INetplayRoom.md).

Read-only.
