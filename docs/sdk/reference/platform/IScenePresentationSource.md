# IScenePresentationSource

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Presentation`.

A game's adapter from its state to scene samples, which a host renderer draws.

## `IScenePresentationSource`

```csharp
public interface IScenePresentationSource
```

A game's adapter from its state to scene samples. A game SDK provides it as a service; see
[`Mod.Provide<T>(T)`](Mod.md#modprovidett).

[`Sample`](#iscenepresentationsourcesamplelong) runs on the game thread at the frame boundary, between frames. It reads
the game's memory without running game code or changing state, and it must be cheap, so it uses its world descriptions
again until they change.

### `IScenePresentationSource.Sample(long)`

```csharp
SceneSample Sample(long frame)
```

The scene of the frame just finished.

| Parameter | Type | Meaning |
|---|---|---|
| `frame` | `long` | The frame. |

**Returns:** the sample. See [`SceneSample`](SceneSample.md).

### `IScenePresentationSource.Game`

```csharp
ModKey Game { get; }
```

Which game it describes, by key, such as `game:emerald-expansion`. It's for messages only.

Read-only.
