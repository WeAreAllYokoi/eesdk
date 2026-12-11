# IUiLayer

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.UI`.

What a mod implements to draw its own UI over the game, natively. [UI and input](https://github.com/WeAreAllYokoi/eesdk/wiki/UI-and-input) has the
steps.

## `IUiLayer`

```csharp
public interface IUiLayer
```

A mod's UI, drawn over the game. Provide one with [`mod.Provide`](Mod.md#modprovidett). Layers draw from the bottom of
the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) up, so the layer of the mod highest in it is on top. No game SDK is
needed, and a layer changes no game state while it draws.

A layer gets input only while its mod has [focus](IInputActions.md#iinputactionsrequestfocusmod-bool), through the actions
its mod declared, so a control never reaches both the layer and the game.

Each layer draws into a canvas of its own first, which is put over the others only when its `Draw` returns, so a layer
that throws partway leaves nothing behind. A layer that throws in any call is retired, with the fault recorded against
its mod, and its mod's focus is released, so the game gets its controls back.

**Example:**

```csharp
sealed class Clock : IUiLayer
{
    public UiSpace Space => UiSpace.Window;
    public bool IsVisible => true;

    public void Draw(UiCanvas canvas)
    {
        canvas.Fill(new UiRect(8, 8, 120, 20), new UiColor(0, 0, 0, 160));
        canvas.Text(UiCanvas.DefaultFont, 18, DateTime.Now.ToString("HH:mm"), 12, 10, new UiColor(255, 255, 255));
    }

    public void Input(IReadOnlySet<ModKey> actions) { }
}

mod.Provide<IUiLayer>(new Clock());
```

### `IUiLayer.Draw(UiCanvas)`

```csharp
void Draw(UiCanvas canvas)
```

Draws the layer for this picture.

| Parameter | Type | Meaning |
|---|---|---|
| `canvas` | `UiCanvas` | What to draw with, in the layer's [space](#iuilayerspace). |

**When it fires:** once for each picture, while the layer is [visible](#iuilayerisvisible).

### `IUiLayer.Input(IReadOnlySet<ModKey>)`

```csharp
void Input(IReadOnlySet<ModKey> actions)
```

Receives the actions of the layer's mod that were pressed in this poll.

| Parameter | Type | Meaning |
|---|---|---|
| `actions` | `IReadOnlySet<ModKey>` | The actions pressed. |

**When it fires:** in each input poll where one of its mod's actions went down, with those actions, only while the
layer's mod has focus and the layer is visible.

### `IUiLayer.Space`

```csharp
UiSpace Space { get; }
```

Which space the layer draws in: the window, or the game screen. See [`UiSpace`](UiSpace.md#uispace).

Read-only.

### `IUiLayer.IsVisible`

```csharp
bool IsVisible { get; }
```

Whether the layer has anything to draw now. A hidden layer isn't drawn and gets no input.

Read-only.
