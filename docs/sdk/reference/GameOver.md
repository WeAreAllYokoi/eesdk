# GameOver.cs

Source: `src/EmeraldExpansion.Sdk/GameOver.cs`. Namespace: `EmeraldExpansion.Sdk`.

Full-screen game over sequence replacing the game's whiteout.

### `ExpansionGame.GameOver`

```csharp
public GameOverScreen GameOver { get; }
```

Gets the game over screen service.

Read-only.

**Warnings.** Getting it checks [`Capabilities.GameOver`](Capabilities.md#capabilitiesgameover), until a check passes. It
throws `InvalidOperationException` if the build lacks a required function, symbol or field, and `NotSupportedException` if
the build has no API descriptor.

## `GameOverSpec`

```csharp
public sealed record GameOverSpec
```

What a mod wants shown on a game over screen: optional field message pages shown one at a time on a black screen, followed by
a centred double-size title that waits until the player presses A or START.

### `GameOverSpec(IReadOnlyList<string>, string, Action<GuestContext>)`

```csharp
public GameOverSpec(IReadOnlyList<string> pages, string title, Action<GuestContext> closed)
```

Creates a game over screen specification.

| Parameter | Type | Meaning |
|---|---|---|
| `pages` | `IReadOnlyList<string>` | Message pages shown in order before the title, in the standard field message box on a black screen. Each page is one or two lines in script text syntax ([`ScriptEncoding.EncodeText`](Scripts/ScriptEncoding.md#scriptencodingencodetextstring)), including control codes such as `{PLAYER}`; `\p` is appended if omitted so each page shows the down arrow and waits for A or B like any field message. May be empty to go straight to the title. |
| `title` | `string` | The title drawn centred on black in the game's normal font at twice its size (for example, `"GAME OVER"`), in script text syntax. Must be one line, at most 120 pixels wide in the normal font before doubling (wider text is clipped and line breaks are not supported). |
| `closed` | `Action<GuestContext>` | Callback invoked once on the game thread when the player presses A or START on the title screen. The screen stays as it is afterwards; the mod decides what happens next. |

**Warnings.** Throws `ArgumentNullException` if `pages`, `title`, `closed` or any element of `pages` is null, and
`ArgumentException` if `title` or any element of `pages` is empty.

### `GameOverSpec.Pages`

```csharp
public IReadOnlyList<string> Pages { get; }
```

Message pages shown in order before [`Title`](#gameoverspectitle).

Read-only.

### `GameOverSpec.Title`

```csharp
public string Title { get; }
```

Title drawn centred on black at twice the normal font's size (one line, at most 120 pixels wide in the normal font before doubling).

Read-only.

### `GameOverSpec.Closed`

```csharp
public Action<GuestContext> Closed { get; }
```

Callback invoked once on the game thread when the player presses A or START on the title screen.

Read-only.

## `GameOverScreen`

```csharp
public sealed class GameOverScreen
```

Wraps `CB2_WhiteOut` so that when a request is pending, the next whiteout skips `DoWhiteOut` (no healing, no money lost, no
warp to a Pokémon Center), clears the display to black, prints the spec's message pages one at a time in the standard field
message box (each ending with `\p` so it shows the down arrow and waits for A or B like any field message), clears the box,
and displays the spec's title centred in white with a dark shadow in Emerald's normal font at twice its size. The title
screen never times out; pressing A or START invokes [`GameOverSpec.Closed`](#gameoverspecclosed) once on the game thread and
leaves the screen as it is.

State is shared per running game instance across mods: if several mods call [`Request`](#gameoverscreenrequestguestcontext-gameoverspec)
on the same game instance, the first request wins. A pending request and any active screen state are cleared on
[`GameEvents.SaveLoaded`](Events/GameEvents.md#gameeventssaveloaded),
[`GameEvents.ContinueGame`](Events/GameEvents.md#gameeventscontinuegame) and game reset.

**Example:**

```csharp
var spec = new GameOverSpec(
    pages: ["{PLAYER}'s whole party has fainted...", "This run has ended."],
    title: "GAME OVER",
    closed: _ => mod.Log.Info("Game over acknowledged."));

game.GameOver.Request(context, spec);
```

### `GameOverScreen.Request(GuestContext, GameOverSpec)`

```csharp
public void Request(GuestContext context, GameOverSpec spec)
```

Arms the game over screen so the next whiteout on this game instance shows `spec` instead of running `DoWhiteOut`. If
several mods call this on the same game instance before a whiteout, the first request wins and later calls are ignored.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | Current game-thread context. |
| `spec` | `GameOverSpec` | The pages, title and close callback to show. |

**Warnings.** Throws `ArgumentNullException` if `context` or `spec` is null, `ArgumentException` if any page or the title
cannot be encoded by [`ScriptEncoding`](Scripts/ScriptEncoding.md), and `InvalidOperationException` if called off the game
thread or with a context that is not current.

### `GameOverScreen.ShowNow(GuestContext, GameOverSpec)`

```csharp
public void ShowNow(GuestContext context, GameOverSpec spec)
```

Requests `spec` (first request on this game instance wins) and immediately enters the game over screen by clearing callback 1
(`SetMainCallback1(0)`) and setting callback 2 to `CB2_WhiteOut` (resetting `gMain.state` via `SetMainCallback2`).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | Current game-thread context at an idle field boundary. |
| `spec` | `GameOverSpec` | The pages, title and close callback to show. |

**Warnings.** Valid only at an idle field boundary ([`ExpansionGame.RunAtFieldBoundary`](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext),
[`ExpansionGame.IsFieldIdle`](ExpansionGame.md#expansiongameisfieldidleguestcontext)); throws `InvalidOperationException`
otherwise without arming a pending request. Also throws `ArgumentNullException` if `context` or `spec` is null,
`ArgumentException` if any page or the title cannot be encoded, and `InvalidOperationException` if called off the game thread
or with a context that is not current.

### `GameOverScreen.IsShowing(GuestContext)`

```csharp
public bool IsShowing(GuestContext context)
```

Whether the game over screen is currently showing on this game instance.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | Current context on the game thread. |

**Returns:** `true` once `CB2_WhiteOut` has started the game over screen (until cleared by save load, continue or reset);
`false` otherwise, including while a request is merely pending.

**Warnings.** Throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` if `context` is not
current.
