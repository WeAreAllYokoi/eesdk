# ScriptRegistry.cs

Source: `src/EmeraldExpansion.Sdk/Scripts/ScriptRegistry.cs`. Namespace: `EmeraldExpansion.Sdk.Scripts`.

Where every mod's scripts are collected and, as the game starts, placed and linked. A mod works through
[`GameScripts`](GameScripts.md#gamescripts); this page explains what happens underneath.

## `ScriptComposition`

```csharp
public sealed class ScriptComposition
```

What composing the mods' scripts did. Read it from [`ScriptRegistry.Composition`](#scriptregistrycomposition).

### `ScriptComposition.Placed`

```csharp
public required IReadOnlyDictionary<ContentKey, uint> Placed { get; init; }
```

Each placed script's address, by key.

Set when the object is created (`init`), read-only after that.

### `ScriptComposition.Missing`

```csharp
public required IReadOnlyDictionary<ContentKey, string> Missing { get; init; }
```

The scripts that weren't placed, each with the reason. A script isn't placed if:

- it's empty;
- it calls a game function or game script the running game can't give it, or this host resolves no game functions;
- it names an item, map or trainer that doesn't resolve, or an item that's `ITEM_NONE`;
- it refers to a script no loaded mod defines, or to one that wasn't placed itself.

Set when the object is created (`init`), read-only after that.

### `ScriptComposition.Bytes`

```csharp
public required int Bytes { get; init; }
```

The total size of the placed scripts, in bytes, not counting the allocator's alignment.

Set when the object is created (`init`), read-only after that.

## `ScriptRegistry`

```csharp
public sealed class ScriptRegistry
```

The scripts every mod defines, keyed `mod-id:name`.

When every mod has loaded, and before the game starts (`Relocations.Freezing`), they're composed all at once:

- In key order, so the result depends only on which scripts there are, not on the order mods loaded in.
- Only scripts of mods that are loaded at that point. A mod that failed to load after defining scripts takes them with
  it.
- Each in its own keyed native allocation, with its texts.
- With every reference to another script, of the same mod or another, written as that script's address.

A script that can't be linked isn't placed, and neither is any script that refers to it. Each is logged as a warning,
the other scripts are placed as usual, and running one that wasn't placed says why. Nothing changes after that.

**Warnings.** If composition itself fails, every allocation it made is freed and the exception escapes, so the game
doesn't start. [`AddressOf`](#scriptregistryaddressofcontentkey) then reports that failure.

### `ScriptRegistry.Functions`

```csharp
public ScriptGameFunctions? Functions { get; }
```

The running game's functions, which scripts call with `callnative` and `special`, or `null` when the host gave none.
Without them, a script that calls a game function or game script isn't placed.

Read-only.

### `ScriptRegistry.Current`

```csharp
public static ScriptRegistry? Current { get; }
```

The scripts of the running game, once the host has installed them; otherwise `null`.

Read-only.

### `ScriptRegistry.Encoding`

```csharp
public ScriptEncoding Encoding { get; }
```

The build's script facts.

Read-only.

### `ScriptRegistry.Composition`

```csharp
public ScriptComposition? Composition { get; }
```

What composition did, or `null` before it.

Read-only.

### `ScriptRegistry.Install(ScriptEncoding, Action<string>, Action<string>, ScriptGameFunctions?)`

```csharp
public static ScriptRegistry Install(ScriptEncoding encoding, Action<string> log, Action<string> warn, ScriptGameFunctions? functions = null)
```

Makes scripts available to the running game's mods. The host calls this, before mods load, for a build whose
descriptor has the script opcodes. A mod doesn't call it.

| Parameter | Type | Meaning |
|---|---|---|
| `encoding` | `ScriptEncoding` | The build's script facts. |
| `log` | `Action<string>` | Receives the composition's totals. |
| `warn` | `Action<string>` | Receives each script that wasn't placed. |
| `functions` | `ScriptGameFunctions?` | The game's functions, for scripts that call them. |

**Returns:** the registry, which is also `Current` from then on.

**When it fires:** composition runs as the game starts (`Relocations.Freezing`).

**Default:** `functions` is `null`, so scripts that call the game's own functions aren't placed.

**Warnings.** Throws `ArgumentNullException` if `encoding` is null.

### `ScriptRegistry.Reset()`

```csharp
public static void Reset()
```

Forgets the running registry, so `Current` is `null`. It's for tests, and for a host that starts over.

### `ScriptRegistry.AddressOf(ContentKey)`

```csharp
public uint AddressOf(ContentKey key)
```

The address of a placed script.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ContentKey` | The script's key. |

**Returns:** its address in native memory.

**Warnings.** Throws `InvalidOperationException` before scripts are composed, if composing them failed, or if this one
wasn't placed; the message says which, and why. Throws `KeyNotFoundException` if no mod defines it.

### `ScriptRegistry.ScriptAt(uint)`

```csharp
public ContentKey? ScriptAt(uint address)
```

Which placed script's code or text holds an address.

| Parameter | Type | Meaning |
|---|---|---|
| `address` | `uint` | The address. |

**Returns:** the script's key, or `null` if no placed script holds it.
