# IResourceConverter

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Resources`.

What a mod implements to teach the [resource store](IResourceStore.md#iresourcestore) a new conversion between two
formats.

## `IResourceConverter`

```csharp
public interface IResourceConverter
```

Converts resources from one format to another, such as `png` to `gba-4bpp`.

The runtime has its own converters for GBA graphics (see [`GbaFormats`](GbaFormats.md#gbaformats)), and the
Emerald Expansion SDK adds none. To convert another pair, or to convert a pair differently, implement this interface
and provide it with [`mod.Provide`](Mod.md#modprovidett). A provided converter is used ahead of the runtime's own
for the same pair; see [`Resolve`](IResourceStore.md#iresourcestoreresolvemodkey-string).

A result is kept on disk and reused in later runs, looked up by the source's bytes and the converter's
[`Id`](#iresourceconverterid). So a conversion must depend only on the source bytes and the converter itself: not on
the key, the time, settings or the game's state.

**Example:**

```csharp
// Footprints from a 16x16 PNG: any pixel that isn't index 0 is drawn
sealed class FootprintFromPng : IResourceConverter
{
    public string SourceFormat => GbaFormats.Png;
    public string TargetFormat => GameAssets.Footprint1bpp;
    public string Id => "my-mod/png-to-footprint/1";

    public byte[] Convert(ReadOnlySpan<byte> source, ModKey key)
    {
        var image = Png.Decode(source);
        if (image.Width != 16 || image.Height != 16)
            throw new InvalidDataException($"{key}: a footprint is 16x16, not {image.Width}x{image.Height}.");
        var bytes = new byte[GameAssets.FootprintBytes];
        for (int tile = 0; tile < 4; tile++)
            for (int row = 0; row < 8; row++)
                for (int column = 0; column < 8; column++)
                {
                    int x = (tile % 2) * 8 + column, y = (tile / 2) * 8 + row;
                    if (image.Indices[y * 16 + x] != 0)
                        bytes[tile * 8 + row] |= (byte)(1 << column);
                }
        return bytes;
    }
}

mod.Provide<IResourceConverter>(new FootprintFromPng());
```

### `IResourceConverter.Convert(ReadOnlySpan<byte>, ModKey)`

```csharp
byte[] Convert(ReadOnlySpan<byte> source, ModKey key)
```

Converts one resource. It's called only when the cache has no result for these bytes and this `Id`.

| Parameter | Type | Meaning |
|---|---|---|
| `source` | `ReadOnlySpan<byte>` | The resource's bytes, in [`SourceFormat`](#iresourceconvertersourceformat). |
| `key` | `ModKey` | The resource's key, for error messages. Don't let it change the result. |

**Returns:** the bytes in [`TargetFormat`](#iresourceconvertertargetformat).

**Warnings.** Throw `InvalidDataException` when the source can't be converted, with a message that says why. The
store passes it on to whoever asked for the resource.

### `IResourceConverter.SourceFormat`

```csharp
string SourceFormat { get; }
```

The format it reads, in lower case, such as `png`.

Read-only.

### `IResourceConverter.TargetFormat`

```csharp
string TargetFormat { get; }
```

The format it writes, in lower case, such as `gba-4bpp`.

Read-only.

### `IResourceConverter.Id`

```csharp
string Id { get; }
```

A name and version for the conversion, such as `png-to-gba-4bpp/1`. Cached results are filed under it, so change it
whenever the output would change, or old results will keep being used. Make it unique to your converter: start it
with your mod's ID.

Read-only.
