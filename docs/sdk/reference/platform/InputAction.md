# InputAction

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Input`.

An action a mod declares with [`mod.Input.Declare`](IInputActions.md#iinputactionsdeclaremod-inputaction).

## `InputAction`

```csharp
public sealed record InputAction
```

An action of a mod's, such as "open the map", with the controls it uses until the player binds others.

### `InputAction(ModKey, string, IReadOnlyList<InputControl>, bool)`

```csharp
public InputAction(ModKey Id, string DisplayName, IReadOnlyList<InputControl> Defaults, bool Global = false)
```

Describes an action.

| Parameter | Type | Meaning |
|---|---|---|
| `Id` | `ModKey` | Its key, in your mod's namespace, such as `minimap:toggle`. |
| `DisplayName` | `string` | What the player sees when binding it. |
| `Defaults` | `IReadOnlyList<InputControl>` | Its controls until the player binds others. |
| `Global` | `bool` | Whether it works without your mod having focus. |

**Default:** `Global` is `false`.

### `InputAction.Id`

```csharp
public ModKey Id { get; init; }
```

The action's key, in your mod's namespace.

Set when the object is created (`init`), read-only after that.

### `InputAction.DisplayName`

```csharp
public string DisplayName { get; init; }
```

What the player sees when binding the action.

Set when the object is created (`init`), read-only after that.

### `InputAction.Defaults`

```csharp
public IReadOnlyList<InputControl> Defaults { get; init; }
```

The controls the action uses until the player binds others.

Set when the object is created (`init`), read-only after that.

### `InputAction.Global`

```csharp
public bool Global { get; init; }
```

Whether the action works without your mod having focus, as a hotkey that opens your mod's menu does. A global action
still never takes a control the game uses: it fires only from controls the game has no button for. A non-global action
fires only while your mod has focus.

Set when the object is created (`init`), read-only after that.
