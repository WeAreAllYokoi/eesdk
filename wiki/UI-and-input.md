A mod can draw its own UI over the game, natively, and take the player's input for it without the game seeing those
presses: a minimap, a menu, a hotkey. Drawing is a UI layer, [`IUiLayer`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IUiLayer.md#iuilayer), and
input is actions, [`mod.Input`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IInputActions.md#iinputactions). No game SDK is needed.

## Declare an action

An action is something the player does, with the controls it uses until they bind others:

```csharp
var open = ModKey.Of(mod.Manifest.Id, "open");
mod.Input.Declare(mod, new InputAction(open, "Open the map", [new InputControl("key:F6")], Global: true));
```

Controls are written `key:` and the key's name, such as `key:F6`, or `pad:` and a gamepad control, such as
`pad:leftshoulder` ([`InputControl`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/InputControl.md#inputcontrol)).

A **global** action works at any time, as a hotkey does, but only from controls the game doesn't use: it never takes a
game button. A non-global action works only while your mod has focus.

Read presses with [`PressCount`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IInputActions.md#iinputactionspresscountmodkey), which misses none:

```csharp
long seen = 0;
mod.FrameFinished += () =>
{
    for (long presses = mod.Input.PressCount(open); seen < presses; seen++)
        showMap = !showMap;
};
```

## Draw a layer

A layer draws into a canvas each picture:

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

- **Space:** `Window` draws at the window's resolution, on top of everything; `GameScreen` draws in the game's pixels,
  scaled with the picture ([`UiSpace`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/UiSpace.md#uispace)).
- **Drawing:** [`UiCanvas`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/UiCanvas.md#uicanvas) fills rectangles, draws images and text, and clips.
  Images are `png` resources; fonts are the built-in one, a `png` glyph sheet or a `ttf`
  ([`UiCanvas.DefaultFont`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/UiCanvas.md#uicanvasdefaultfont) for the built-in one). Register yours in the
  [resource store](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IResourceStore.md#iresourcestore).
- **Order:** the layers of the mod highest in the [load order](Load-order) draw on top.

The canvas is drawn in software and uploaded every picture, so keep layers small.

## Take input for your UI

While your UI is open, give it focus:

```csharp
mod.Input.RequestFocus(mod, exclusive: true);   // a full-screen menu: the game gets nothing
// ...
mod.Input.ReleaseFocus(mod);                     // back to the game
```

With focus, your mod's actions take their controls ahead of the game, and your layers' `Input` receives the actions
pressed. With exclusive focus, the game gets no input at all; without it, the game keeps every control your actions
don't use. A control taken from the game stays away from it until the player lets go, so closing your UI never presses
a game button.

Focus can go without your asking: the last mod to ask for it has it, and a layer that fails loses its mod's. Check with
[`HasFocus`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IInputActions.md#iinputactionshasfocusmod) before you act as if your UI had the
controls.

When two actions share a control, the action of the mod higher in the [load order](Load-order)
wins (of one mod's actions, the one declared first), and the conflict is logged.

## When a layer fails

A layer that throws is retired, with the fault recorded against your mod. Nothing it drew in that call is shown, and
your mod's focus is released, so the player gets the game's controls back.

To draw with a shader instead, see [render passes](Render-passes).
