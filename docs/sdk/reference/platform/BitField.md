# BitField

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

Where a bit field is, in a build's state layout. See [`StateLayout`](StateLayout.md).

## `BitField`

```csharp
public readonly record struct BitField
```

Where a bit field is: the load that holds it, and its bits in that load.

### `BitField(int, int, int, int)`

```csharp
public BitField(int Offset, int Width, int Shift, int Bits)
```

Describes a bit field. The state layout makes these when it's read.

| Parameter | Type | Meaning |
|---|---|---|
| `Offset` | `int` | The load's offset. |
| `Width` | `int` | The load's size. |
| `Shift` | `int` | Where its lowest bit is. |
| `Bits` | `int` | How many bits wide it is. |

### `BitField.Offset`

```csharp
public int Offset { get; init; }
```

The offset of the load that holds the bit field, in bytes from the start of its struct.

Set when the object is created (`init`), read-only after that.

### `BitField.Width`

```csharp
public int Width { get; init; }
```

The size of that load, in bytes.

Set when the object is created (`init`), read-only after that.

### `BitField.Shift`

```csharp
public int Shift { get; init; }
```

Where the bit field's lowest bit is in the load, read little-endian.

Set when the object is created (`init`), read-only after that.

### `BitField.Bits`

```csharp
public int Bits { get; init; }
```

How many bits wide it is.

Set when the object is created (`init`), read-only after that.

### `BitField.Mask`

```csharp
public uint Mask { get; }
```

The bit field's bits in the load: [`Bits`](#bitfieldbits) ones, shifted up by [`Shift`](#bitfieldshift).

Read-only.
