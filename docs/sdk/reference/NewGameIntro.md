# NewGameIntro.cs

Source: `src/EmeraldExpansion.Sdk/NewGameIntro.cs`. Namespace: `EmeraldExpansion.Sdk`.

Asking questions during Professor Birch's new-game intro.

### `ExpansionGame.NewGameIntro`

```csharp
public NewGameIntro NewGameIntro { get; }
```

Gets the new-game intro prompt service.

Read-only.

**Warnings.** Getting it checks [`Capabilities.NewGameIntro`](Capabilities.md#capabilitiesnewgameintro), until a check
passes. It throws `InvalidOperationException` if the build lacks a required function, symbol or field, and
`NotSupportedException` if the build has no API descriptor.

## `IntroQuestion`

```csharp
public sealed record IntroQuestion
```

A question asked during Professor Birch's new-game intro, after `gText_Birch_YourePlayer` ("I get it now!") and before
`Task_NewGameBirchSpeech_AreYouReady`, while Birch and Lotad are on screen.

### `IntroQuestion(string, Action<GuestContext, bool>)`

```csharp
public IntroQuestion(string question, Action<GuestContext, bool> answered)
```

Creates a question to ask in the new-game intro.

| Parameter | Type | Meaning |
|---|---|---|
| `question` | `string` | The question text printed in the intro's window before the YES/NO menu opens. |
| `answered` | `Action<GuestContext, bool>` | Callback invoked on the game thread once the player answers YES or NO (after any confirmation). Runs before the new game is set up (`NewGameInitData` clears every flag and var afterwards, and the player can still soft-reset and choose Continue), so a mod should keep the answer itself and apply it at [`GameEvents.NewGame`](Events/GameEvents.md#gameeventsnewgame) or record it outside the game. |

**Warnings.** Throws `ArgumentException` if `question` is null or empty, and `ArgumentNullException` if `answered` is
null.

### `IntroQuestion.Pages`

```csharp
public IReadOnlyList<string> Pages { get; init; }
```

Optional message pages printed in order before [`Question`](#introquestionquestion) (each one or two lines; `\p` is appended if omitted so each page waits for A or B with the game's arrow, like Birch's lines).

**Default:** `[]`.

### `IntroQuestion.Question`

```csharp
public string Question { get; }
```

The question text printed before the YES/NO menu opens.

Read-only.

### `IntroQuestion.Answered`

```csharp
public Action<GuestContext, bool> Answered { get; }
```

Callback invoked on the game thread once the player answers (after any [`ConfirmQuestion`](#introquestionconfirmquestion)).
Runs before the new game is set up (`NewGameInitData` clears every flag and var afterwards, and the player can still
soft-reset and choose Continue), so a mod should keep the answer itself and apply it at
[`GameEvents.NewGame`](Events/GameEvents.md#gameeventsnewgame) or record it outside the game.

Read-only.

### `IntroQuestion.ConfirmQuestion`

```csharp
public string? ConfirmQuestion { get; init; }
```

Optional confirmation question asked only when the player answers YES to [`Question`](#introquestionquestion).

**Default:** `null`.

### `IntroQuestion.YesReply`

```csharp
public string? YesReply { get; init; }
```

Optional reply page printed after a final YES answer (`\p` is appended if omitted so it waits for A or B).

**Default:** `null`.

### `IntroQuestion.NoReply`

```csharp
public string? NoReply { get; init; }
```

Optional reply page printed after a final NO answer (`\p` is appended if omitted so it waits for A or B).

**Default:** `null`.

### `IntroQuestion.DefaultYes`

```csharp
public bool DefaultYes { get; init; }
```

Whether the YES/NO cursor starts on YES instead of NO.

**Default:** `false` (cursor starts on NO).

## `NewGameIntro`

```csharp
public sealed class NewGameIntro
```

Wraps `Task_NewGameBirchSpeech_WaitForSpriteFadeInAndTextPrinter` to print registered pages and YES/NO prompts in the
intro's own window with the game's text speed; each page and reply waits for A or B with the game's arrow, like Birch's
lines. When no questions are registered, the wrapper passes straight through so the intro behaves identically to the base
game. When several mods register questions, each mod's questions run in registration order before passing through to the
next mod or the base intro. If the player resets during the intro, state resets when the intro fades in again without
invoking [`IntroQuestion.Answered`](#introquestionanswered).

[`IntroQuestion.Answered`](#introquestionanswered) runs during the intro before `CB2_NewGame` calls `NewGameInitData`.
That function clears every flag and var afterwards, and the player can still soft-reset and choose Continue instead of
starting a new game. Keep the answer in the mod and apply it at
[`GameEvents.NewGame`](Events/GameEvents.md#gameeventsnewgame), or record it outside the game.

**Example:**

```csharp
game.NewGameIntro.Ask(new IntroQuestion("Take on the challenge?", (_, yes) => mod.Log.Info($"Choice: {yes}"))
{
    Pages = ["Some trainers play by\nstricter rules."],
    ConfirmQuestion = "Are you sure?",
    YesReply = "Good luck!",
});
```

### `NewGameIntro.Ask(IntroQuestion)`

```csharp
public void Ask(IntroQuestion question)
```

Registers a question to ask during the new-game intro. Questions registered by the same mod run in registration order.

| Parameter | Type | Meaning |
|---|---|---|
| `question` | `IntroQuestion` | The question, optional pages/confirmation/replies, and callback. |

**Warnings.** Throws `ArgumentNullException` if `question` or `question.Pages` is null, and `ArgumentException` if any
text string is empty or contains characters or control codes the game cannot encode.
