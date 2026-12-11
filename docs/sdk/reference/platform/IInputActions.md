# IInputActions

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Input`.

Input actions: what a mod's UI responds to, by name, with controls the player can rebind. A mod gets it as
[`Mod.Input`](Mod.md#modinput).

## `IInputActions`

```csharp
public interface IInputActions
```

Mod input actions: a mod declares the actions its UI responds to, takes and gives back input focus, and reads what the player pressed. Each control held goes to exactly one place: the focused mod's actions first, then the game, then global actions from the controls the game has no button for. Where two actions share a control, the one declared first (mods in the player's order) gets it. A mod gets it as [`Input`](Mod.md#modinput).

See [UI and input](https://github.com/WeAreAllYokoi/eesdk/wiki/UI-and-input) for a worked example.

**Example:**

```csharp
var open = ModKey.Of(mod.Manifest.Id, "open");
mod.Input.Declare(mod, new InputAction(open, "Open the map", [new InputControl("key:F6")], Global: true));
long seen = 0;
mod.FrameFinished += () =>
{
    // A frame can span several polls, so count presses rather than asking about the latest poll
    long presses = mod.Input.PressCount(open);
    if (presses != seen)
    {
        seen = presses;
        mod.Input.RequestFocus(mod, exclusive: false);
    }
};
```

### `IInputActions.Declare(Mod, InputAction)`

```csharp
void Declare(Mod owner, InputAction action)
```

Declares an action of `owner`'s.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | Your mod. |
| `action` | `InputAction` | The action, keyed in your mod's namespace. |

**Warnings.** Throws `ArgumentException`: the action is not in the mod's namespace.

### `IInputActions.Controls(InputAction)`

```csharp
IReadOnlyList<InputControl> Controls(InputAction action)
```

The controls an action uses now: the player's, or its defaults.

| Parameter | Type | Meaning |
|---|---|---|
| `action` | `InputAction` | The action. |

**Returns:** Its controls now.

### `IInputActions.RequestFocus(Mod, bool)`

```csharp
void RequestFocus(Mod owner, bool exclusive)
```

Gives `owner`'s UI focus. The last request wins; the host shows only one focused UI.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | The mod whose UI takes focus. |
| `exclusive` | `bool` | True when the UI takes every control while it has focus (a full-screen menu): the game gets no input at all. False when it takes only the controls of its own actions (a small panel): the game keeps the rest. |

### `IInputActions.ReleaseFocus(Mod)`

```csharp
void ReleaseFocus(Mod owner)
```

Gives focus back to the game, if `owner` has it.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | Your mod. |

### `IInputActions.HasFocus(Mod)`

```csharp
bool HasFocus(Mod owner)
```

Whether `owner`'s UI has focus now. Another mod's request, or the host retiring a layer of the mod's that failed, takes it away.

| Parameter | Type | Meaning |
|---|---|---|
| `owner` | `Mod` | Your mod. |

**Returns:** `true` if its UI has focus.

### `IInputActions.IsDown(ModKey)`

```csharp
bool IsDown(ModKey action)
```

Whether `action` is held in the latest poll.

| Parameter | Type | Meaning |
|---|---|---|
| `action` | `ModKey` | The action's key. |

**Returns:** `true` if it is held.

### `IInputActions.WasPressed(ModKey)`

```csharp
bool WasPressed(ModKey action)
```

Whether `action` went down in the latest poll.

| Parameter | Type | Meaning |
|---|---|---|
| `action` | `ModKey` | The action's key. |

**Returns:** `true` if it went down.

### `IInputActions.PressCount(ModKey)`

```csharp
long PressCount(ModKey action)
```

How many times `action` has gone down since the host started routing. Code that runs at its own pace (a game-frame handler, which can see fewer polls than the host makes) compares it with the count it saw last, so no press is missed or seen twice.

| Parameter | Type | Meaning |
|---|---|---|
| `action` | `ModKey` | The action's key. |

**Returns:** The count.
