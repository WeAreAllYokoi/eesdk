# Mod

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

Your mod as the host loaded it: its files, settings and log, what it shares with other mods, and the moments the
host tells it about. An Emerald Expansion mod gets it in `Load`, and as `game.Mod`.

## `Mod`

```csharp
public abstract class Mod
```

Your mod as the host loaded it: what its `mod.json` declares, the player's settings for it, the files it ships, its log, and the services it shares with other mods. [`Load`](IMod.md#imodloadmod) receives it. The host implements it.

Hooks on the game's functions go through the game SDK, by function name, never through the prepared game's code.

A mod is a folder or a zip file with a `mod.json` in it. Its code goes in `id.dll` next to it. A mod without a
dll is just files, which the game SDK or other mods can read.

**Events.** What an event handler throws is blamed on your mod. At load, it fails your mod's load; once the game runs,
it stops the game.

| Event | When it fires |
|---|---|
| [`AllModsLoaded`](#modallmodsloaded) | Once every mod has loaded, before content is composed and the save is read. |
| [`SaveLoaded`](#modsaveloaded) | Once the save has been read, right before the game starts. |
| [`FrameFinished`](#modframefinished) | After every frame, on the game thread. |
| [`SaveWritten`](#modsavewritten) | Each time the save is on disk. |
| [`Resetting`](#modresetting) | When the game resets itself, right before it starts over. |
| [`Quitting`](#modquitting) | When the game stops because the player quit or left a game server, normally before the last save write. |

A game reset doesn't load the mods again: they stay loaded, with everything they set up, and the game starts over
under them.

### `Mod.HasFile(string)`

```csharp
public abstract bool HasFile(string name)
```

True when the mod ships `name`. Name a file by its path inside the mod, with forward slashes, such as `graphics/icon.png`.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The file's path from the mod's root, with forward slashes. |

**Returns:** `true` if it has the file.

### `Mod.ReadFile(string)`

```csharp
public abstract byte[] ReadFile(string name)
```

The bytes of a file the mod ships, named as for [`HasFile`](#modhasfilestring).

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The file's path from the mod's root, with forward slashes. |

**Returns:** The file's bytes.

**Warnings.** Throws `FileNotFoundException`: the mod ships no file of that name.

### `Mod.Provide<T>(T)`

```csharp
public abstract void Provide<T>(T service) where T : class
```

Shares something with other mods, or with the host. Usually it's an interface from an assembly they reference, which they get back with [`GetService`](#modgetservicet). More than one mod can provide the same type: they come in the player's order, the mod highest in the list first.

**Warnings.** Throws `ArgumentNullException` if `service` is null.

**Example:**

```csharp
mod.Provide<IMapLoader>(new MapLoader());
```

| Parameter | Type | Meaning |
|---|---|---|
| `service` | `T` | What you share. |

### `Mod.ProvidePlatform<T>(T)`

```csharp
public abstract void ProvidePlatform<T>(T service) where T : class
```

Provides a service the platform owns, such as the host's audio mixer: it comes before every player mod's of the same type, wherever they are in the list. A host lets only a mod built into it, or a plugin, provide one.

**Warnings.** Throws `ArgumentNullException` if `service` is null.

| Parameter | Type | Meaning |
|---|---|---|
| `service` | `T` | The service. |

**Warnings.** Throws `InvalidOperationException`: the mod is neither built into the host nor a plugin.

### `Mod.Provide<T>(ModKey, T)`

```csharp
public abstract void Provide<T>(ModKey key, T provider) where T : class
```

Claims `key` for `provider`, such as one ability's behaviour: a game SDK calls the winning claim of each key through [`Providers`](#modproviders). The mod highest in the player's list wins, and every key two mods claim is reported.

Your mod claiming a key again replaces its earlier claim. See [`ModKeyConflict`](ModKeyConflict.md).

**Warnings.** Throws `ArgumentNullException` if `provider` is null.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The key, such as one ability's. |
| `provider` | `T` | What a game SDK calls for it. |

### `Mod.RankOf(Mod)`

```csharp
public abstract int RankOf(Mod mod)
```

Where `mod` is in the player's list: the mod with the lowest rank wins every conflict.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | A loaded mod. |

**Returns:** Its rank: 0 is the top of the list.

### `Mod.RegisterNativeFunction(string, string, NativeBody, GuestCallingConvention)`

```csharp
public abstract uint RegisterNativeFunction(string name, string signature, NativeBody body, GuestCallingConvention convention = ApcsGnu)
```

Gives a C# function a guest address the game can call through a function pointer, such as a row's callback, a script special or an AI scorer. Arguments arrive as `signature` says and the result goes back the same way. If the body throws, the game stops and your mod is named. The address stays registered until the process ends; once your mod is taken away, a call through it fails instead of running your code.

**Warnings.** Throws `FormatException` for a signature that isn't one, or that takes or returns anything but
integers and pointers, and `NotSupportedException` for a parameter the convention can't place.

**Example:**

```csharp
uint address = mod.RegisterNativeFunction("DoubledLevel", "u8(u8)", call => call[0] * 2);
```

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | A name for messages. |
| `signature` | `string` | Its C signature with descriptor codes, like `u32(u16, s8, ptr)`. |
| `body` | `NativeBody` | What it does. |
| `convention` | `GuestCallingConvention` | The game's calling convention; the GBA decompilations use `apcs-gnu`. |

**Returns:** The guest address, with its Thumb bit set.

### `Mod.GetService<T>()`

```csharp
public abstract T GetService<T>() where T : class
```

What the first `T` loaded mods provide: the platform's, else the mod highest in the player's list.

**Returns:** The service.

**Warnings.** Throws `InvalidOperationException`: no loaded mod provides one.

### `Mod.TryGetService<T>(T?)`

```csharp
public abstract bool TryGetService<T>(out T? service) where T : class
```

What the first `T` loaded mods provide (as [`GetService`](#modgetservicet)), if any does.

| Parameter | Type | Meaning |
|---|---|---|
| `service` | `T?` | The service, when a mod provides one. |

**Returns:** `true` if a mod provides one.

### `Mod.GetServices<T>()`

```csharp
public abstract IReadOnlyList<T> GetServices<T>() where T : class
```

Every `T` loaded mods provide: the platform's first, then in the player's order.

**Returns:** The services, a copy taken now; empty if none.

### `Mod()`

```csharp
protected Mod()
```

For a host, which implements the class. A mod gets its `Mod` from the host and never makes one.

### `Mod.FileName`

```csharp
public abstract string? FileName { get; }
```

The zip file or folder in the player's mods folder that this mod was loaded from, by name. Null when the host carries the mod itself.

Read-only.

### `Mod.IsBuiltIn`

```csharp
public abstract bool IsBuiltIn { get; }
```

Whether the mod is built into the host (the platform): it ranks below every player mod and can't be moved.

Read-only.

### `Mod.Manifest`

```csharp
public abstract IModManifest Manifest { get; }
```

The mod's identity and what it depends on, as its `mod.json` declares them.

See [`IModManifest`](IModManifest.md).

Read-only.

### `Mod.Settings`

```csharp
public abstract IModSettings Settings { get; }
```

The settings the mod declares, with the values the player chose.

See [`IModSettings`](IModSettings.md).

Read-only.

### `Mod.Log`

```csharp
public abstract ModLog Log { get; }
```

Where the mod writes what it wants the player, or whoever helps them, to see.

See [`ModLog`](ModLog.md).

Read-only.

### `Mod.Thumbnail`

```csharp
public abstract byte[]? Thumbnail { get; }
```

The bytes of the mod's `thumb.png`, or null when it ships none.

Read-only.

### `Mod.CacheFolder`

```csharp
public abstract string CacheFolder { get; }
```

A folder for things your mod can make again, like graphics it converts the first time it runs. It's made for you if it isn't there. The player or a launcher can empty it whenever they like, so never keep anything there that can't be made again, like save data.

Read-only.

### `Mod.Providers`

```csharp
public abstract IModProviders Providers { get; }
```

The keyed claims every loaded mod made, which a game SDK calls.

See [`IModProviders`](IModProviders.md).

Read-only.

### `Mod.LoadedMods`

```csharp
public abstract IReadOnlyList<Mod> LoadedMods { get; }
```

The mods loaded for the running game, in the order they loaded.

Read-only.

### `Mod.Resources`

```csharp
public abstract IResourceStore Resources { get; }
```

The game's and mods' resources: add the mod's own, and replace the game's or another mod's.

See [`IResourceStore`](IResourceStore.md).

**Example:**

```csharp
mod.Resources.Replace(mod, ModKey.Parse("game:pokemon/torchic/front"), GbaFormats.Png, () => mod.ReadFile("torchic.png"));
```

Read-only.

### `Mod.Input`

```csharp
public abstract IInputActions Input { get; }
```

Input actions: declare the actions the mod's UI responds to, take and give back focus, read what was pressed. See
[`IInputActions`](IInputActions.md).

Read-only.

### `Mod.Audio`

```csharp
public abstract IAudioRouting Audio { get; }
```

The game's and mods' sounds: replace the game's, add the mod's own, and open the sound files it ships. See
[`IAudioRouting`](IAudioRouting.md).

Read-only.

### `Mod.AllModsLoaded`

```csharp
public abstract event Action? AllModsLoaded
```

Called once every mod has loaded, before the save is read. This is a good place to pick up what other mods [`provide`](#modprovidett). If it throws, your mod didn't load.

### `Mod.SaveLoaded`

```csharp
public abstract event Action<ModSaveFileEventArgs>? SaveLoaded
```

Called once the save has been read, right before the game starts. If there was no save, the game starts with an empty one.

See [`ModSaveFileEventArgs`](ModSaveFileEventArgs.md).

### `Mod.SaveWritten`

```csharp
public abstract event Action<ModSaveFileEventArgs>? SaveWritten
```

Called every time the save is written to disk, on the game's thread. The save is already on disk when you hear about it. If you throw, the player is told the same way as when a hook throws.

The game's save is written once the game has changed it and then left it alone for a few frames, and when the
game quits or crashes. A host that keeps the game's save itself raises it when its own write is done.

### `Mod.FrameFinished`

```csharp
public abstract event Action? FrameFinished
```

Called on the game's thread after every frame.

It fires at the start of each frame's vertical blank, after the save is updated.

### `Mod.Resetting`

```csharp
public abstract event Action? Resetting
```

Called on the game's thread when the game resets itself, right before it starts over.

A soft reset is one. Mods aren't loaded again after it, so what a handler clears stays cleared.

### `Mod.Quitting`

```csharp
public abstract event Action? Quitting
```

Called on the game's thread when the game stops, right before the save is written for the last time. Mods are loaded once for every game in a process, so in one that runs several games it is called each time one of them stops.

A game server loads each mod once for every player's game, so there it fires each time one player's game stops,
as they leave, while the other players' games go on. See [server mods](https://github.com/WeAreAllYokoi/eesdk/wiki/Save-data#server-mods).
