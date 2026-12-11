# SceneSample

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Presentation`.

One frame of what a game shows, from its scene adapter. See [`IScenePresentationSource`](IScenePresentationSource.md).

## `SceneSample`

```csharp
public sealed record SceneSample
```

One frame of what the game shows, from its adapter, taken at the game's frame boundary so it pairs with the game's
picture of the same frame. Its readiness says whether it can be presented, and its content says what the game shows.
Neither decides by itself what's on screen: the host's presentation does.

### `SceneSample(long, SceneContent, ModKey, SceneReadiness, string, WorldDescription?, SceneCamera?, IReadOnlyList<SceneActor>, SceneTransition, NativeLayers)`

```csharp
public SceneSample(long Frame, SceneContent Content, ModKey ContentKind, SceneReadiness Readiness, string Reason, WorldDescription? World, SceneCamera? Camera, IReadOnlyList<SceneActor> Actors, SceneTransition Transition, NativeLayers Interface)
```

Describes a frame. A game's adapter makes these.

| Parameter | Type | Meaning |
|---|---|---|
| `Frame` | `long` | The frame. |
| `Content` | `SceneContent` | What the game shows. |
| `ContentKind` | `ModKey` | What it is, by key. |
| `Readiness` | `SceneReadiness` | Whether it can be presented. |
| `Reason` | `string` | Why it isn't ready, or why the content is the game's own. |
| `World` | `WorldDescription?` | The static world. |
| `Camera` | `SceneCamera?` | The view. |
| `Actors` | `IReadOnlyList<SceneActor>` | The actors. |
| `Transition` | `SceneTransition` | The change of scene under way. |
| `Interface` | `NativeLayers` | The game's layers that carry menus. |

### `SceneSample.Pending(long, ModKey, string, SceneTransition?)`

```csharp
public static SceneSample Pending(long frame, ModKey kind, string reason, SceneTransition? transition = null)
```

A sample for a frame the adapter can't describe yet.

| Parameter | Type | Meaning |
|---|---|---|
| `frame` | `long` | The frame. |
| `kind` | `ModKey` | What it is, by key. |
| `reason` | `string` | Why it can't be described. |
| `transition` | `SceneTransition?` | The change of scene under way, or `null`. |

**Returns:** the sample.

**Default:** `transition` is `null`.

### `SceneSample.NativeContent(long, ModKey, string, SceneTransition?)`

```csharp
public static SceneSample NativeContent(long frame, ModKey kind, string reason, SceneTransition? transition = null)
```

A sample for content the adapter leaves to the game's own picture, such as a battle.

| Parameter | Type | Meaning |
|---|---|---|
| `frame` | `long` | The frame. |
| `kind` | `ModKey` | What it is, by key. |
| `reason` | `string` | Why it's left to the game. |
| `transition` | `SceneTransition?` | The change of scene under way, or `null`. |

**Returns:** the sample.

**Default:** `transition` is `null`.

### `SceneSample.Frame`

```csharp
public long Frame { get; init; }
```

The game frame it describes.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Content`

```csharp
public SceneContent Content { get; init; }
```

What the game shows.

Set when the object is created (`init`), read-only after that.

### `SceneSample.ContentKind`

```csharp
public ModKey ContentKind { get; init; }
```

What it is, by key, for messages and providers, such as `game:scene/overworld` or `game:scene/battle`.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Readiness`

```csharp
public SceneReadiness Readiness { get; init; }
```

Whether it can be presented.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Reason`

```csharp
public string Reason { get; init; }
```

Why it isn't ready, or why the content is left to the game.

Set when the object is created (`init`), read-only after that.

### `SceneSample.World`

```csharp
public WorldDescription? World { get; init; }
```

The static world, the same instance while it doesn't change, or `null` when it isn't ready.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Camera`

```csharp
public SceneCamera? Camera { get; init; }
```

The view, or `null` when it isn't ready.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Actors`

```csharp
public IReadOnlyList<SceneActor> Actors { get; init; }
```

The actors, in the game's drawing order.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Transition`

```csharp
public SceneTransition Transition { get; init; }
```

The change of scene under way.

Set when the object is created (`init`), read-only after that.

### `SceneSample.Interface`

```csharp
public NativeLayers Interface { get; init; }
```

The game's picture layers that carry menus and messages, drawn over the world.

Set when the object is created (`init`), read-only after that.

### `SceneSample.IsPresentableWorld`

```csharp
public bool IsPresentableWorld { get; }
```

Whether it can be presented as a world: its content is the world, it's ready, and it has a world and a camera.

Read-only.
