# IPresentationImageSource

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Presentation`.

Images a game's adapter supplies by key, for a host renderer.

## `IPresentationImageSource`

```csharp
public interface IPresentationImageSource
```

Images a game's adapter supplies by key, such as tile sheets and sprite sheets, so a renderer can texture what it
builds. The renderer keeps each by key and revision, and lets it go when its scope ends. See
[`PresentationImage`](PresentationImage.md).

### `IPresentationImageSource.TryGetImage(ModKey)`

```csharp
PresentationImage? TryGetImage(ModKey key)
```

An image by key.

| Parameter | Type | Meaning |
|---|---|---|
| `key` | `ModKey` | The image's key. See [`ModKey`](ModKey.md). |

**Returns:** the image, or `null` if the adapter can't supply it now.
