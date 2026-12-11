# TypeChart.cs

Source: `src/EmeraldExpansion.Sdk/Data/TypeChart.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

Entries of the type table, `game.Types`. The type chart itself is read through
[`ExpansionGame.TypeEffectiveness`](../ExpansionGame.Data.md#expansiongametypeeffectivenessint-int).

## `TypeInfo`

```csharp
public readonly struct TypeInfo
```

One type of the build, `gTypesInfo[id]`, read from the cartridge in place. Every member of the C struct is on
[`View`](#typeinfoview).

### `TypeInfo.Id`

```csharp
public int Id { get; }
```

The type's ID. `TYPE_NORMAL` is 1.

Read-only.

### `TypeInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `TypeInfo.View`

```csharp
public TypeInfoView View { get; }
```

Every member of `struct TypeInfo`, as [`TypeInfoView`](TypeInfoView.md#typeinfoview).

Read-only.

### `TypeInfo.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `TYPE_FIRE`, or `null` if the source names none.

Read-only.

### `TypeInfo.Name`

```csharp
public string Name { get; }
```

The name the game shows. It's decoded from the game's character encoding, so on a build without a state layout in
the SDK, reading it throws `NotSupportedException`.

Read-only.

### `TypeInfo.ZMove`

```csharp
public int ZMove { get; }
```

The type's Z-Move, a `MOVE_` ID.

Read-only.

### `TypeInfo.MaxMove`

```csharp
public int MaxMove { get; }
```

The type's Max Move, a `MOVE_` ID.

Read-only.

### `TypeInfo.DamageCategory`

```csharp
public int DamageCategory { get; }
```

The damage category that moves of this type had before the physical/special split.

Read-only.

### `TypeInfo.IsSpecialCaseType`

```csharp
public bool IsSpecialCaseType { get; }
```

Whether the type is one of the game's special-case types (`isSpecialCaseType`).

Read-only.

### `TypeInfo.IsHiddenPowerType`

```csharp
public bool IsHiddenPowerType { get; }
```

Whether Hidden Power can be this type.

Read-only.

### `TypeInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.
