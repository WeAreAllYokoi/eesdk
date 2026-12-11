# BridgeSymbols

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.GameState`.

The symbols a host's live bridge uses, from a build's state layout. Get them from
[`StateLayout.Bridge`](StateLayout.md#statelayoutbridge).

## `BridgeSymbols`

```csharp
public sealed record BridgeSymbols
```

The `bridge` section of a build's state layout: the globals and functions a host's live bridge uses, for builds whose
names differ from the Expansion's, such as retail Emerald. The layout tool checks each one is in the prepared build at
the address the build's ELF gives, and writes no layout when one isn't.

### `BridgeSymbols(IReadOnlyDictionary<string, uint>, IReadOnlyDictionary<string, string>)`

```csharp
public BridgeSymbols(IReadOnlyDictionary<string, uint> Globals, IReadOnlyDictionary<string, string> Functions)
```

Describes a bridge section. The state layout makes these when it's read.

| Parameter | Type | Meaning |
|---|---|---|
| `Globals` | `IReadOnlyDictionary<string, uint>` | The globals' addresses, by role. |
| `Functions` | `IReadOnlyDictionary<string, string>` | The functions, by name. |

### `BridgeSymbols.Globals`

```csharp
public IReadOnlyDictionary<string, uint> Globals { get; init; }
```

The globals' addresses, by the role the bridge gives each, such as `main` for `gMain` and `saveBlock1Ptr` for
`gSaveBlock1Ptr`.

Set when the object is created (`init`), read-only after that.

### `BridgeSymbols.Functions`

```csharp
public IReadOnlyDictionary<string, string> Functions { get; init; }
```

The functions the bridge calls, such as `CB2_Overworld` and `AddBagItem`: each one's pret or Expansion name, with the
build's own name for it. The bridge refuses a function that isn't here.

Set when the object is created (`init`), read-only after that.
