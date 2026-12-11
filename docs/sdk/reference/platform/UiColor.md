# UiColor

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.UI`.

A colour a [UI layer](IUiLayer.md#iuilayer) draws with.

## `UiColor`

```csharp
public readonly record struct UiColor
```

A colour, 8 bits per channel, with straight alpha: the colour channels aren't multiplied by the alpha.

### `UiColor(byte, byte, byte, byte)`

```csharp
public UiColor(byte R, byte G, byte B, byte A = 255)
```

Makes a colour.

| Parameter | Type | Meaning |
|---|---|---|
| `R` | `byte` | Red. |
| `G` | `byte` | Green. |
| `B` | `byte` | Blue. |
| `A` | `byte` | Opacity: 0 is clear, 255 opaque. |

**Default:** `A` is 255.

### `UiColor.R`

```csharp
public byte R { get; init; }
```

Red.

Set when the object is created (`init`), read-only after that.

### `UiColor.G`

```csharp
public byte G { get; init; }
```

Green.

Set when the object is created (`init`), read-only after that.

### `UiColor.B`

```csharp
public byte B { get; init; }
```

Blue.

Set when the object is created (`init`), read-only after that.

### `UiColor.A`

```csharp
public byte A { get; init; }
```

Opacity: 0 is clear, 255 opaque.

Set when the object is created (`init`), read-only after that.
