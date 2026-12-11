# ExpansionGame.Presentation.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Presentation.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a renderer that draws the field itself gets what it reads.

### `ExpansionGame.Presentation`

```csharp
public FieldPresentation Presentation { get; }
```

Readers of the field, for a renderer that draws it itself: an `ADMG101.Gen3Field` `FieldPresentation`, with readers for
the loaded map (`Map`), the camera (`Camera`), the objects on the field (`Actors`) and screen transitions
(`Transitions`).

Read-only.

**Warnings.** Getting it checks [`Capabilities.World`](Capabilities.md#capabilitiesworld), until a check passes. It
throws
`InvalidOperationException` if the build lacks something it needs, and `NotSupportedException` if the build has no API
descriptor.

### `ExpansionGame.CreateScenePresentation()`

```csharp
public EmeraldScenePresentation CreateScenePresentation()
```

A new scene source for this game. See [`EmeraldScenePresentation`](Presentation/EmeraldScenePresentation.md#emeraldscenepresentation).
Each call makes a new one. A source keeps the world description it last built, so sample every frame through the same
instance.

A world renderer normally finds the one the SDK provides from its own mod as the game starts instead.

**Returns:** the new source.

**Warnings.** The same capability check as [`Presentation`](#expansiongamepresentation).
