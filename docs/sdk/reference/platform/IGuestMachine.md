# IGuestMachine

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Guest`.

The running game's machine: its memory, the memory outside it, its relocatable data, and which thread and machine
the caller is on. Get it from `Guest.Machine`, or a plugin's `IPluginContext.Machine`.

## `IGuestMachine`

```csharp
public interface IGuestMachine
```

One running game's machine. A process may run several games (the game server does), so `Machine` is the one running on the calling thread.

### `IGuestMachine.Memory`

```csharp
IGuestMemory Memory { get; }
```

The machine's memory map.

Read-only.

### `IGuestMachine.NativeMemory`

```csharp
INativeMemory NativeMemory { get; }
```

Memory outside the game's own map, which plugins and mods allocate.

Read-only.

### `IGuestMachine.Relocations`

```csharp
IRelocations Relocations { get; }
```

The game's relocatable data symbols.

Read-only.

### `IGuestMachine.IsUnwinding`

```csharp
bool IsUnwinding { get; }
```

True while recompiled code unwinds to the caller that resumes at a jump's target, rather than returning normally. A hook that runs on the way out should do nothing.

Read-only.

### `IGuestMachine.IsGameThread`

```csharp
bool IsGameThread { get; }
```

Whether the calling thread is the game's thread.

Read-only.

### `IGuestMachine.Current`

```csharp
object Current { get; }
```

An object that stands for the machine the calling thread runs: the same object on every call for one machine, another for another machine, so a game SDK can keep a value per machine (a `ConditionalWeakTable` key). A process of one game has one.

Read-only.

**Warnings.** Throws `InvalidOperationException`: the process runs several games and the calling thread has none bound.
