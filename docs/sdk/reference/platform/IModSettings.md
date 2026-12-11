# IModSettings

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

The settings a mod declares in its `mod.json`, with the values the player chose in the launcher. A mod gets its
own as [`Mod.Settings`](Mod.md#modsettings).

## `IModSettings`

```csharp
public interface IModSettings
```

The settings a mod declares in its `mod.json`, with the values the player chose.

### `IModSettings.GetEnum(string)`

```csharp
uint GetEnum(string id)
```

The position, counted from 0, of the choice the player made for a choice setting.

**Warnings.** Throws `KeyNotFoundException` if the mod has no setting `id`, and `InvalidOperationException` if the
setting is of another kind.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `string` | The setting's id in `mod.json`. |

**Returns:** The choice's position.

### `IModSettings.GetNumber(string)`

```csharp
double GetNumber(string id)
```

The value of a number setting.

**Warnings.** Throws `KeyNotFoundException` if the mod has no setting `id`, and `InvalidOperationException` if the
setting is of another kind.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `string` | The setting's id in `mod.json`. |

**Returns:** The number.

### `IModSettings.GetString(string)`

```csharp
string GetString(string id)
```

The value of a text setting.

**Warnings.** Throws `KeyNotFoundException` if the mod has no setting `id`, and `InvalidOperationException` if the
setting is of another kind.

| Parameter | Type | Meaning |
|---|---|---|
| `id` | `string` | The setting's id in `mod.json`. |

**Returns:** The text.

### `IModSettings.Changed`

```csharp
event Action<string>? Changed
```

Raised with a setting's id whenever its value changes.

