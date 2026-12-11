# Speakers.cs

Source: `src/EmeraldExpansion.Sdk/Speakers.cs`. Namespace: `EmeraldExpansion.Sdk`.

Names for the name box that mods add, next to the game's own. Get them from
[`ExpansionGame.Speakers`](#expansiongamespeakers).

### `ExpansionGame.Speakers`

```csharp
public GameSpeakers Speakers { get; }
```

Name-box speakers for mods. See [`GameSpeakers`](#gamespeakers).

Read-only.

**Warnings.** Getting it checks [`GameSpeakers.Requirements`](#gamespeakersrequirements), until a check passes, and
throws `InvalidOperationException` naming whatever the build lacks.

## `GameSpeakers`

```csharp
public sealed class GameSpeakers
```

Name-box speakers for mods. The game's own names keep their IDs, below `SP_NAME_COUNT` (3 in build 46: none, Mom and
the player). Mods' names take the IDs after them, up to 255. The game asks `ADMG_GetSpeakerName` for a name wherever
it shows a speaker, and the SDK answers it for mods' IDs:

- the `setspeaker` script command, which [`ScriptBuilder.SetSpeaker(Speaker)`](Scripts/ScriptBuilder.md#scriptbuildersetspeakerspeaker)
  writes;
- the speaker code at the start of a message's text, in field messages and in PokéNav match calls.

Approaching trainers' names come from their trainer data instead, when `OW_NAME_BOX_NPC_TRAINER` is on. It's off by
default. See [GameConfig](GameConfig.md).

The IDs are given out the first time any speaker's [`Id`](#speakerid) or [`Code`](#speakercode) is read, in the order
of the keys of every speaker defined by then. After that, no mod can define a speaker.

Scripts are built as you define them, and `SetSpeaker(Speaker)` and a message holding [`Code`](#speakercode) read the
ID then. So a script that uses a speaker, defined while mods load, gives out the IDs at that moment: mods that load
later can't define speakers. Define all your speakers before any script that uses one.

IDs can change when the set of mods changes, so use [`Speaker.Id`](#speakerid) rather than writing a number down.

**Example:**

```csharp
// While the mod loads: every speaker first, then the scripts
var guide = game.Speakers.Define("guide", "GUIDE");

game.Scripts.Define("guide-hello", script => script
    .LockAll()
    .SetSpeaker(guide)
    .Message("Welcome to the island!")
    .WaitButtonPress()
    .ReleaseAll()
    .End());
```

### `GameSpeakers.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What speakers need from the build: `ADMG_GetSpeakerName` and the constant `SP_NAME_COUNT`. They're checked when you get
[`ExpansionGame.Speakers`](#expansiongamespeakers).

Read-only.

### `GameSpeakers.Define(string, string)`

```csharp
public Speaker Define(string name, string text)
```

Defines a speaker of your mod, keyed `your-mod-id:name`. Define it while your mod loads.

The key always holds your mod's ID, so no other mod can define the same speaker. Defining the same name again in your
mod replaces its text.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The speaker's name in its key. |
| `text` | `string` | The name to show, in game text. Keep it to the name box's width: the SDK doesn't check it. |

**Returns:** the speaker. See [`Speaker`](#speaker).

**Warnings.**

- Throws `ArgumentNullException` if `name` or `text` is null, and `ArgumentException` if `name` is empty or white
  space, or `text` is empty. Text the game's encoding can't write throws before anything is kept.
- Throws `InvalidOperationException` once mods have finished loading, or once the IDs have been given out, from any
  mod: see [`GameSpeakers`](#gamespeakers).
- Speakers stay through a game reset, with the same [`Id`](#speakerid), because mods don't load again after a reset.

### `GameSpeakers.NameAddress(GuestContext, uint)`

```csharp
public uint NameAddress(GuestContext context, uint id)
```

Where the game finds a speaker ID's name, the game's own or a mod's, as it asks for it. A mod's name is placed in
memory the first time the game asks for it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `id` | `uint` | The speaker ID. |

**Returns:** the name's address, or 0 for an ID with no name.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` off the game thread
or with a context that isn't the current one.

### `GameSpeakers.Name(GuestContext, uint)`

```csharp
public string? Name(GuestContext context, uint id)
```

A speaker ID's name as text. It reads the first 64 bytes of the name. Control codes, such as `{PLAYER}`, read as `?`.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `id` | `uint` | The speaker ID. |

**Returns:** the name, or `null` for an ID with no name.

**Warnings.** The same as [`NameAddress`](#gamespeakersnameaddressguestcontext-uint), and `NotSupportedException` if the
build has no text encoding.

## `Speaker`

```csharp
public sealed class Speaker
```

A speaker a mod defined, as [`GameSpeakers.Define`](#gamespeakersdefinestring-string) returns it.

### `Speaker.Key`

```csharp
public string Key { get; }
```

Its key, `mod-id:name`.

Read-only.

### `Speaker.Id`

```csharp
public uint Id { get; }
```

The speaker ID that `setspeaker` and the speaker code carry, from `SP_NAME_COUNT` to 255. The first read of any
speaker's ID gives out every ID. See [`Define`](#gamespeakersdefinestring-string).

Read-only.

**Warnings.** Throws `InvalidOperationException` if mods define more speakers than there are IDs (253 in build 46).

### `Speaker.Code`

```csharp
public string Code { get; }
```

The speaker code for message text, `{SPEAKER n}`. A message that starts with it opens the name box with this name, in
field messages and match calls alike.

Read-only.

**Warnings.** The same as [`Id`](#speakerid).
