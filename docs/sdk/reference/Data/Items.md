# Items.cs

Source: `src/EmeraldExpansion.Sdk/Data/Items.cs`. Namespace: `EmeraldExpansion.Sdk.Data`.

Entries of the item, ability and nature tables: `game.Items`, `game.Abilities` and `game.Natures`. Each is read from
the cartridge in place, so a value is always what the game has now.

Every entry's `Name` is decoded from the game's character encoding, which comes from the state layout the SDK carries
for the build. On a build without one, reading a name throws `NotSupportedException`. An ability's name is always
there to read. An item's or nature's name is behind a pointer, and when that pointer is null, `Name` is `null`
without reading anything.

## `AbilityInfo`

```csharp
public readonly struct AbilityInfo
```

One ability of the build, `gAbilitiesInfo[id]`. Every member of the C struct is on [`View`](#abilityinfoview).

### `AbilityInfo.Id`

```csharp
public int Id { get; }
```

The ability's ID. `ABILITY_STENCH` is 1.

Read-only.

### `AbilityInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `AbilityInfo.View`

```csharp
public AbilityInfoView View { get; }
```

Every member of `struct AbilityInfo`, as [`AbilityInfoView`](AbilityInfoView.md#abilityinfoview).

Read-only.

### `AbilityInfo.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `ABILITY_OVERGROW`, or `null` if the source names none.

Read-only.

### `AbilityInfo.Name`

```csharp
public string Name { get; }
```

The name the game shows.

Read-only.

### `AbilityInfo.AiRating`

```csharp
public int AiRating { get; }
```

How the AI rates the ability.

Read-only.

### `AbilityInfo.CantBeCopied`

```csharp
public bool CantBeCopied { get; }
```

Whether Role Play and similar moves can't copy it.

Read-only.

### `AbilityInfo.CantBeSwapped`

```csharp
public bool CantBeSwapped { get; }
```

Whether Skill Swap can't swap it.

Read-only.

### `AbilityInfo.CantBeTraced`

```csharp
public bool CantBeTraced { get; }
```

Whether Trace can't trace it.

Read-only.

### `AbilityInfo.CantBeSuppressed`

```csharp
public bool CantBeSuppressed { get; }
```

Whether Gastro Acid and similar moves can't suppress it.

Read-only.

### `AbilityInfo.CantBeOverwritten`

```csharp
public bool CantBeOverwritten { get; }
```

Whether Worry Seed and similar moves can't overwrite it.

Read-only.

### `AbilityInfo.Breakable`

```csharp
public bool Breakable { get; }
```

Whether Mold Breaker ignores it.

Read-only.

### `AbilityInfo.FailsOnImposter`

```csharp
public bool FailsOnImposter { get; }
```

Whether Imposter fails against it.

Read-only.

### `AbilityInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.

## `ItemInfo`

```csharp
public readonly struct ItemInfo
```

One item of the build, `gItemsInfo[id]`. Every member of the C struct is on [`View`](#iteminfoview).

### `ItemInfo.Id`

```csharp
public int Id { get; }
```

The item's ID, such as the value of `ITEM_POTION`.

Read-only.

### `ItemInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `ItemInfo.View`

```csharp
public ItemInfoView View { get; }
```

Every member of `struct ItemInfo`, as [`ItemInfoView`](ItemInfoView.md#iteminfoview).

Read-only.

### `ItemInfo.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `ITEM_POTION`, or `null` if the source names none.

Read-only.

### `ItemInfo.Name`

```csharp
public string? Name { get; }
```

The name the game shows, or `null` when the item has none.

Read-only.

### `ItemInfo.Price`

```csharp
public uint Price { get; }
```

The item's price in a Poké Mart.

Read-only.

### `ItemInfo.HoldEffect`

```csharp
public int HoldEffect { get; }
```

The hold effect, a `HOLD_EFFECT_` value.

Read-only.

### `ItemInfo.HoldEffectParam`

```csharp
public int HoldEffectParam { get; }
```

The hold effect's parameter.

Read-only.

### `ItemInfo.Pocket`

```csharp
public int Pocket { get; }
```

The bag pocket, an `enum Pocket` value. An item whose pocket is `POCKETS_COUNT` or more can't go in the bag.

Read-only.

### `ItemInfo.Importance`

```csharp
public int Importance { get; }
```

How important the item is, a 2-bit value. Key items are at least 1.

Read-only.

### `ItemInfo.NotConsumed`

```csharp
public bool NotConsumed { get; }
```

Whether using the item doesn't use it up.

Read-only.

### `ItemInfo.Type`

```csharp
public int Type { get; }
```

The item type, which says how the bag uses it.

Read-only.

### `ItemInfo.BattleUsage`

```csharp
public int BattleUsage { get; }
```

How the item is used in battle, an `EFFECT_ITEM_` kind, or 0 when it can't be.

Read-only.

### `ItemInfo.SecondaryId`

```csharp
public int SecondaryId { get; }
```

A second ID that some items carry, such as a TM's move.

Read-only.

### `ItemInfo.FlingPower`

```csharp
public int FlingPower { get; }
```

Fling's power with the item.

Read-only.

### `ItemInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.

## `NatureInfo`

```csharp
public readonly struct NatureInfo
```

One nature of the build, `gNaturesInfo[id]`. Every member of the C struct is on [`View`](#natureinfoview).

### `NatureInfo.Id`

```csharp
public int Id { get; }
```

The nature's ID. `NATURE_HARDY` is 0.

Read-only.

### `NatureInfo.Address`

```csharp
public uint Address { get; }
```

Where the entry is.

Read-only.

### `NatureInfo.View`

```csharp
public NatureInfoView View { get; }
```

Every member of `struct NatureInfo`, as [`NatureInfoView`](NatureInfoView.md#natureinfoview).

Read-only.

### `NatureInfo.ConstantName`

```csharp
public string? ConstantName { get; }
```

The build's name for the ID, such as `NATURE_ADAMANT`, or `null` if the source names none.

Read-only.

### `NatureInfo.Name`

```csharp
public string? Name { get; }
```

The name the game shows, or `null` when the nature has none.

Read-only.

### `NatureInfo.StatUp`

```csharp
public int StatUp { get; }
```

The stat the nature raises by 10%, as a game stat index: `STAT_ATK` is 1, up to `STAT_SPDEF`, 5.

Read-only.

### `NatureInfo.StatDown`

```csharp
public int StatDown { get; }
```

The stat the nature lowers by 10%, in the same numbering.

Read-only.

### `NatureInfo.IsNeutral`

```csharp
public bool IsNeutral { get; }
```

Whether the nature changes no stat, because it raises and lowers the same one.

Read-only.

### `NatureInfo.ToString()`

```csharp
public override string ToString()
```

The entry, for logs.

**Returns:** its constant name, or its ID if it has none, followed by its address.
