# EmeraldScenePresentation.cs

Source: `src/EmeraldExpansion.Sdk/Presentation/EmeraldScenePresentation.cs`. Namespace: `EmeraldExpansion.Sdk.Presentation`.

Emerald Expansion's scene source, which a renderer samples to draw the overworld its own way.
[Presentation](https://github.com/WeAreAllYokoi/eesdk/wiki/Presentation) explains how a renderer uses it.

## `EmeraldScenePresentation`

```csharp
public sealed class EmeraldScenePresentation : Gen3ScenePresentation
```

The scene source for Emerald Expansion: the shared Gen III scene source (`Gen3ScenePresentation`, from
`ADMG101.Gen3Field`) reading the game through [`ExpansionGame.Presentation`](../ExpansionGame.Presentation.md#expansiongamepresentation),
under the game's key. Through its base class it implements `IScenePresentationSource` and `IPresentationImageSource`.

Get one from [`ExpansionGame.CreateScenePresentation`](../ExpansionGame.Presentation.md#expansiongamecreatescenepresentation).
Each call makes a new instance, and an instance keeps the world description it last built, so a renderer should sample
every frame through the same instance.

### `EmeraldScenePresentation.GameKey`

```csharp
public static readonly ModKey GameKey
```

The game's key, `game:emerald-expansion`.

Read-only.
