# Multichoice.cs

Source: `src/EmeraldExpansion.Sdk/Multichoice.cs`. Namespace: `EmeraldExpansion.Sdk`.

Menus of choices built at run time and shown by the game's own dynamic multichoice menu, the one the `dynmultipush`
and `dynmultistack` script commands show. Get it from [`ExpansionGame.Multichoice`](#expansiongamemultichoice).

### `ExpansionGame.Multichoice`

```csharp
public GameMultichoice Multichoice { get; }
```

Dynamic multichoice menus. See [`GameMultichoice`](#gamemultichoice). Getting it checks nothing;
[`Prepare`](#gamemultichoiceprepare) does.

Read-only.

## `GameMultichoice`

```csharp
public sealed class GameMultichoice
```

Dynamic multichoice menus, through the game's own menu code.

1. Call [`Prepare`](#gamemultichoiceprepare) while your mod loads. It defines your mod's runner script: `lockall`, a
   call that opens the menu, `waitstate` while the menu is open, then `releaseall`.
2. Call [`Open`](#gamemultichoiceopenmultichoicemenu) once the game runs. The request waits for an idle field, and for
   any other mod's menu to close.
3. The runner pushes the options with `ADMG_DynamicMultichoice_Push` and shows them with
   `ADMG_DynamicMultichoice_ShowStack`, the code `dynmultipush` and `dynmultistack` run.
4. The game's menu copies the labels, handles input, draws the preview, and frees everything when it closes. Then it
   resumes the runner, which releases the field and finishes the request.

One menu is open at a time, across all mods.

**Example:**

```csharp
// While the mod loads
game.Multichoice.Prepare();

// Later, from any thread
var request = game.Multichoice.Open(new MultichoiceMenu(
[
    new MultichoiceOption("Red", 1),
    new MultichoiceOption("Blue", 2),
    new MultichoiceOption("Yellow", 3),
])
{
    Closed = e => mod.Log.Info($"The cursor was on {e.HighlightedId}."),
});
```

### `GameMultichoice.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What the menus need from the build: the `ADMG_DynamicMultichoice_*` functions, `ListMenuInit`,
`ListMenu_ProcessInput`, `ListMenuGetScrollAndRow`, `FuncIsActiveTask` and `Task_HandleScrollingMultichoiceInput`,
the symbol `gTasks`, and constants such as the `DYN_MULTICHOICE_CB_*` sets, `MULTI_B_PRESSED` and the list input codes.
They're checked by [`Prepare`](#gamemultichoiceprepare).

Read-only.

### `GameMultichoice.Prepare()`

```csharp
public void Prepare()
```

Defines your mod's runner script, and installs the SDK's wraps of `ListMenuInit` and `ListMenu_ProcessInput`. Call it
while your mod loads: scripts are placed as the game starts, and none can be added afterwards. Calling it again does
nothing.

**Warnings.** Throws `InvalidOperationException` if the build lacks [`Requirements`](#gamemultichoicerequirements) or
what the field boundary needs, or if the game has already started. Throws `NotSupportedException` if the field
boundary needs the build's API descriptor and there's none.

### `GameMultichoice.Open(MultichoiceMenu)`

```csharp
public MultichoiceRequest Open(MultichoiceMenu menu)
```

Shows a menu at the next idle field boundary. While another mod's menu is open, the request keeps waiting. You can
call this from any thread.

The request ends `Selected` or `Cancelled` only once the game's menu has closed and the runner has released the field.

| Parameter | Type | Meaning |
|---|---|---|
| `menu` | `MultichoiceMenu` | The menu. |

**Returns:** the request, `Queued`. See [`MultichoiceRequest`](#multichoicerequest).

**Warnings.** Throws `ArgumentNullException` if `menu` is null, `InvalidOperationException` if
[`Prepare`](#gamemultichoiceprepare) wasn't called, and the exceptions of
[`Validate`](#multichoicemenuvalidatescriptencoding) for a menu that breaks one of the game's limits.

## `MultichoiceEvent`

```csharp
public sealed record MultichoiceEvent
```

What a menu's event saw, for [`MultichoiceMenu.Opened`](#multichoicemenuopened),
[`SelectionChanged`](#multichoicemenuselectionchanged) and [`Closed`](#multichoicemenuclosed).

### `MultichoiceEvent(int, int)`

```csharp
public MultichoiceEvent(int HighlightedId, int WindowId)
```

Describes an event. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `HighlightedId` | `int` | The ID of the option under the cursor. |
| `WindowId` | `int` | The menu's window. |

### `MultichoiceEvent.HighlightedId`

```csharp
public int HighlightedId { get; init; }
```

The ID of the option under the cursor. For `Closed`, it's the one the cursor was on when the menu closed.

Set when the object is created (`init`), read-only after that.

### `MultichoiceEvent.WindowId`

```csharp
public int WindowId { get; init; }
```

The game's window that holds the menu.

Set when the object is created (`init`), read-only after that.

## `MultichoiceMenu`

```csharp
public sealed record MultichoiceMenu
```

A dynamic multichoice menu: the options, and how the game's menu shows them. The defaults are the script macro's.

### `MultichoiceMenu(IReadOnlyList<MultichoiceOption>)`

```csharp
public MultichoiceMenu(IReadOnlyList<MultichoiceOption> Options)
```

Describes a menu. The other members are set with `init`.

| Parameter | Type | Meaning |
|---|---|---|
| `Options` | `IReadOnlyList<MultichoiceOption>` | The options, 1 to 255, each with its own ID. |

### `MultichoiceMenu.Options`

```csharp
public IReadOnlyList<MultichoiceOption> Options { get; init; }
```

The options, in the order shown unless [`SortById`](#multichoicemenusortbyid) is set: 1 to
[`MaxOptions`](#multichoicemenumaxoptions), each with an ID no other option has.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.MaxOptions`

```csharp
public const int MaxOptions = 255
```

The most options a menu can have: the game counts them in a byte.

### `MultichoiceMenu.MaxLabelBytes`

```csharp
public const int MaxLabelBytes = 100
```

The longest label in bytes, including its end-of-text byte: the game copies each label into a 100-byte buffer.

### `MultichoiceMenu.MaxPreviewId`

```csharp
public const int MaxPreviewId = 65535
```

The highest option ID a preview can show: the preview gets the ID as a 16-bit number.

### `MultichoiceMenu.Left`

```csharp
public int Left { get; init; }
```

The window's left tile column, 0 to 26. The game moves the window left if it wouldn't fit.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.Top`

```csharp
public int Top { get; init; }
```

The window's top tile row, 0 to 19.

**Default:** 0.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.AllowCancel`

```csharp
public bool AllowCancel { get; init; }
```

Whether B closes the menu as a cancellation.

**Default:** `true`.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.MaxVisible`

```csharp
public int MaxVisible { get; init; }
```

How many rows show before the menu scrolls, 1 to 254.

**Default:** 6, the game's own default (`DYN_MULTICHOICE_DEFAULT_MAX_BEFORE_SCROLL`).

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.SortById`

```csharp
public bool SortById { get; init; }
```

Whether the game sorts the options by ID, smallest first. Otherwise they keep their order.

**Default:** `false`.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.InitialId`

```csharp
public int? InitialId { get; init; }
```

The ID of the option the cursor starts on, or `null` for the first row, after any sorting.

**Default:** `null`.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.Preview`

```csharp
public MultichoicePreview Preview { get; init; }
```

What the game shows beside the menu for the option under the cursor. See [`MultichoicePreview`](#multichoicepreview).

**Default:** `None`.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.Opened`

```csharp
public Action<MultichoiceEvent>? Opened { get; init; }
```

Runs once the game's menu is set up: its window, list, scroll arrows, and the preview's setup and first drawing.

**When it fires:** on the game thread, inside the runner's call that opened the menu.

**Warnings.** If it throws, the menu stays open; the request ends `Faulted` once the menu has closed.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.SelectionChanged`

```csharp
public Action<MultichoiceEvent>? SelectionChanged { get; init; }
```

Runs when the player moves the cursor to another option, once the game's menu has handled it, the preview included.

**When it fires:** on the game thread, inside the SDK's wrap of `ListMenu_ProcessInput`.

**Warnings.** Nothing catches what it throws: it stops the game and names your mod, as for any hook.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.Closed`

```csharp
public Action<MultichoiceEvent>? Closed { get; init; }
```

Runs once the game's menu has torn down (the preview, labels, list and window) and the runner has resumed, before the
request reports its result.

**When it fires:** on the game thread, inside the runner's last call.

**Warnings.** If it throws, the request ends `Faulted`.

Set when the object is created (`init`), read-only after that.

### `MultichoiceMenu.Validate(ScriptEncoding)`

```csharp
public void Validate(ScriptEncoding encoding)
```

Checks what can be checked without the game: the count, IDs, labels and position. A label from the game is checked
only when the menu opens. [`Open`](#gamemultichoiceopenmultichoicemenu) calls this.

| Parameter | Type | Meaning |
|---|---|---|
| `encoding` | `ScriptEncoding` | The game's text encoding, as [`GameScripts.Encoding`](Scripts/GameScripts.md#gamescriptsencoding) gives. |

**Warnings.** Throws `ArgumentNullException` if `encoding` or an option is null. Throws `ArgumentException` for:

- no options, or more than 255;
- a negative ID, an ID used twice, or, with a preview, an ID above 65535;
- a label longer than 99 bytes, or one with a placeholder or a line control;
- an option with neither a label nor game text;
- an `InitialId` that isn't one of the options.

Throws `ArgumentOutOfRangeException` for a `Left`, `Top` or `MaxVisible` out of range.

## `MultichoiceOption`

```csharp
public sealed record MultichoiceOption
```

One choice in a menu: its label, and the ID the menu returns for it. The label is your own text, or a string the game
already has, such as an item or species name. Either way, the game copies it into a buffer the menu owns, as
`dynmultipush` does.

### `MultichoiceOption(string, int)`

```csharp
public MultichoiceOption(string label, int id)
```

An option labelled with your own text.

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `string` | The text shown, in the script text syntax of [`ScriptEncoding.EncodeText`](Scripts/ScriptEncoding.md#scriptencodingencodetextstring), with no placeholders or line controls. |
| `id` | `int` | The ID the menu returns, 0 or more. |

**Warnings.** Throws `ArgumentNullException` if `label` is null. The rest is checked by
[`MultichoiceMenu.Validate`](#multichoicemenuvalidatescriptencoding).

### `MultichoiceOption.FromGameText(uint, int)`

```csharp
public static MultichoiceOption FromGameText(uint text, int id)
```

An option labelled with a string the game has, such as one `GetItemName` or `GetSpeciesName` returns.

| Parameter | Type | Meaning |
|---|---|---|
| `text` | `uint` | The string's address. |
| `id` | `int` | The ID the menu returns, 0 or more. |

**Returns:** the option.

**Warnings.** The string is read when the menu opens. One with no end-of-text byte within 100 bytes, or with a
placeholder or line control, makes the request end `Faulted`.

### `MultichoiceOption.Label`

```csharp
public string? Label { get; }
```

Your own label, or `null` for a game string.

Read-only.

### `MultichoiceOption.GameText`

```csharp
public uint GameText { get; }
```

The game string's address, or 0 for your own label.

Read-only.

### `MultichoiceOption.Id`

```csharp
public int Id { get; }
```

The ID the menu returns for this option. It must be 0 or more: the game's list uses negative values as input codes.
With a preview, it's also the item or species the preview shows.

Read-only.

## `MultichoicePreview`

```csharp
public enum MultichoicePreview
```

What the game shows beside the menu for the option under the cursor: the build's `DYN_MULTICHOICE_CB_*` callback sets.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | Nothing (`DYN_MULTICHOICE_CB_NONE`). |
| `Item` | 1 | An item's icon (`DYN_MULTICHOICE_CB_SHOW_ITEM`). Each option's ID is the item it shows, and must be an item of the build. |
| `Pokemon` | 2 | A Pokémon's icon (`DYN_MULTICHOICE_CB_SHOW_PKMN`). Each option's ID is the species it shows, and must be a species the build has enabled. |

## `MultichoiceRejection`

```csharp
public enum MultichoiceRejection
```

Why the game wouldn't open a menu.

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | Not rejected. |
| `MenuBusy` | 1 | A scrolling multichoice is already open. |
| `StackBusy` | 2 | A script has pushed `dynmultipush` options it hasn't shown yet. |
| `UnsupportedPreviewId` | 3 | An option's ID is one the preview can't draw: 0, or not a valid item or enabled species (`ADMG_DynamicMultichoice_CanPreview`). |
| `NativeRefused` | 4 | `ScriptMenu_MultichoiceDynamic` refused, because another multichoice's input is running. |

## `MultichoiceRequest`

```csharp
public sealed class MultichoiceRequest
```

A request to show a menu, as [`GameMultichoice.Open`](#gamemultichoiceopenmultichoicemenu) returns it. Its result is
set only after the game's menu has closed. Every property reads its current state, from any thread.

### `MultichoiceRequest.Menu`

```csharp
public MultichoiceMenu Menu { get; }
```

The menu asked for.

Read-only.

### `MultichoiceRequest.State`

```csharp
public MultichoiceState State { get; }
```

Where the request is. See [`MultichoiceState`](#multichoicestate).

Read-only.

### `MultichoiceRequest.SelectedId`

```csharp
public int? SelectedId { get; }
```

For `Selected`, the chosen option's ID; otherwise `null`.

Read-only.

### `MultichoiceRequest.Rejection`

```csharp
public MultichoiceRejection Rejection { get; }
```

For `Rejected`, why. See [`MultichoiceRejection`](#multichoicerejection).

Read-only.

### `MultichoiceRequest.Failure`

```csharp
public Exception? Failure { get; }
```

For `Faulted`, what went wrong; otherwise `null`.

Read-only.

### `MultichoiceRequest.IsDone`

```csharp
public bool IsDone { get; }
```

Whether the request has finished: it's no longer `Queued`, `Opening` or `Open`.

Read-only.

### `MultichoiceRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. A menu that's opening or open closes only through the player.

**Returns:** `true` if it was `Queued`, and now no script will run for it.

## `MultichoiceState`

```csharp
public enum MultichoiceState
```

Where a menu request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field, and for no other mod's menu to be open. |
| `Opening` | 1 | The runner script has started, and is making the game's menu. |
| `Open` | 2 | The game's menu is open, and has the player's input. |
| `Selected` | 3 | The player chose an option. See [`SelectedId`](#multichoicerequestselectedid). |
| `Cancelled` | 4 | The player closed the menu with B. |
| `Withdrawn` | 5 | Withdrawn while waiting, or dropped by a game reset; no script ran for it, or it was cut short. |
| `Rejected` | 6 | The game wouldn't open the menu. See [`Rejection`](#multichoicerequestrejection). |
| `Faulted` | 7 | Something failed, or the game broke an expectation the SDK checks. See [`Failure`](#multichoicerequestfailure). |
