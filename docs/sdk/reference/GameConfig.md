# GameConfig.cs

Source: `src/EmeraldExpansion.Sdk/GameConfig.cs`. Namespace: `EmeraldExpansion.Sdk`.

Setting Emerald Expansion's configuration from a mod, by the option names and values of `include/config/*.h`. Get it
from [`ExpansionGame.Config`](#expansiongameconfig). [Configuration](https://github.com/WeAreAllYokoi/eesdk/wiki/Configuration) explains how the
game's switches work.

## `ConfigOption`

```csharp
public sealed record ConfigOption
```

What an option is: its source name, how the game reads it, whether this build can switch it (and why not), and the
values it takes, where the build describes them. [`GameConfig.Describe`](#gameconfigdescribestring) returns one.

### `ConfigOption(string, ConfigOptionKind, bool, string?, string?, string?, IReadOnlyList<ConfigOptionValue>, uint?, uint?)`

```csharp
public ConfigOption(string Name, ConfigOptionKind Kind, bool IsSelectable, string? Reason, string? DisplayName, string? Description, IReadOnlyList<ConfigOptionValue> Values, uint? Minimum, uint? Maximum)
```

Describes an option. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Name` | `string` | The option's source name. |
| `Kind` | `ConfigOptionKind` | How the game reads it. |
| `IsSelectable` | `bool` | Whether this build can switch it. |
| `Reason` | `string?` | Why it can't, or `null`. |
| `DisplayName` | `string?` | A name for players, or `null`. |
| `Description` | `string?` | What it does, or `null`. |
| `Values` | `IReadOnlyList<ConfigOptionValue>` | The named values it takes. |
| `Minimum` | `uint?` | The smallest value it takes, or `null`. |
| `Maximum` | `uint?` | The largest value it takes, or `null`. |

### `ConfigOption.Name`

```csharp
public string Name { get; init; }
```

The option's source name, such as `B_CRIT_CHANCE`.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.Kind`

```csharp
public ConfigOptionKind Kind { get; init; }
```

How the game reads the option, which decides the values it takes. See [`ConfigOptionKind`](#configoptionkind-1).

Set when the object is created (`init`), read-only after that.

### `ConfigOption.IsSelectable`

```csharp
public bool IsSelectable { get; init; }
```

Whether selecting a value applies everywhere the game reads the option, in this build.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.Reason`

```csharp
public string? Reason { get; init; }
```

Why the option can't be selected in this build, or `null` when it can. The reasons are:

- a `GetConfig` option the build lists as fixed, whose value is also baked into data tables, header constants or
  battle script assembly, so selecting it would apply only partly. This reason applies only to a fixed option with no
  measured data; on build 46, every fixed option has measured data, so it never appears;
- for an option with measured data, data the build can't write: data it would place in a table with no content
  registry, or a pointer to a symbol the build doesn't define, or a build without content registries at all;
- a switch with no native selector, or a binding with no reserved storage.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.DisplayName`

```csharp
public string? DisplayName { get; init; }
```

A name to show players, where the build gives one: settings have them. `null` for the other kinds.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.Description`

```csharp
public string? Description { get; init; }
```

What the option does, where the SDK knows. For an option that changes compiled data, it says how many table rows its
values change. Otherwise it may be `null`.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.Values`

```csharp
public IReadOnlyList<ConfigOptionValue> Values { get; init; }
```

The named values the option takes: `FALSE` and `TRUE` for a switch or binding, and a setting's own values. It's empty
for a table or data option, which takes a generation constant or a number.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.Minimum`

```csharp
public uint? Minimum { get; init; }
```

The smallest value the option takes, where the build describes a range: 0 for a switch or binding, the smallest
measured value of an option that changes compiled data, or a setting's range. `null` otherwise.

Set when the object is created (`init`), read-only after that.

### `ConfigOption.Maximum`

```csharp
public uint? Maximum { get; init; }
```

The largest value the option takes, where the build describes a range, as for [`Minimum`](#configoptionminimum).
For a plain table option, [`GameConfig.MaximumOf`](#gameconfigmaximumofguestcontext-string) reads the limit from the
game.

Set when the object is created (`init`), read-only after that.

## `ConfigOptionKind`

```csharp
public enum ConfigOptionKind
```

How the game reads an option. It decides which values the option takes.

| Value | Number | Meaning |
|---|---|---|
| `Table` | 0 | Emerald Expansion's `GetConfig` table: a generation (`GEN_*`) or a number, such as `B_CRIT_CHANCE`. The build also routes some `include/config` options the game reads directly through the same table, such as `OW_FOLLOWERS_ENABLED`. |
| `Switch` | 1 | An on/off option, `TRUE` or `FALSE`, such as `OW_BERRY_MOISTURE`. |
| `Setting` | 2 | A choice among named values, or a number in a range, such as `OW_BERRY_GROWTH_RATE`. |
| `Binding` | 3 | A flag or var option (`B_FLAG_*`, `B_VAR_*`). `TRUE` binds it to the flag or var the build reserves for it; `FALSE` leaves it 0, off. |
| `Data` | 4 | An option the game reads only in compiled data, such as `I_GEM_BOOST_POWER`, gem items' power. Selecting a value writes the data the build measured for that value as the game starts, so it takes only the measured values. |

## `ConfigOptionValue`

```csharp
public sealed record ConfigOptionValue
```

A named value an option takes.

### `ConfigOptionValue(string, uint, string)`

```csharp
public ConfigOptionValue(string Constant, uint Value, string DisplayName)
```

Describes a value. The SDK makes these; one a mod makes itself describes nothing in the game.

| Parameter | Type | Meaning |
|---|---|---|
| `Constant` | `string` | The value's source constant. |
| `Value` | `uint` | Its number. |
| `DisplayName` | `string` | A name for players. |

### `ConfigOptionValue.Constant`

```csharp
public string Constant { get; init; }
```

The value's source constant, such as `TRUE`, as [`GameConfig.ConfigureNamed`](#gameconfigconfigurenamedstring-string)
takes it.

Set when the object is created (`init`), read-only after that.

### `ConfigOptionValue.Value`

```csharp
public uint Value { get; init; }
```

The value's number, as [`GameConfig.Configure`](#gameconfigconfigurestring-uint) takes it.

Set when the object is created (`init`), read-only after that.

### `ConfigOptionValue.DisplayName`

```csharp
public string DisplayName { get; init; }
```

A name for players, such as `On` or `Off`.

Set when the object is created (`init`), read-only after that.

### `ExpansionGame.Config`

```csharp
public GameConfig Config { get; }
```

Emerald Expansion's configuration, by the names and values of `include/config/*.h`. See [`GameConfig`](#gameconfig).

Read-only.

**Warnings.** Throws `NotSupportedException` if the build has no API descriptor, or lists configuration tags without
describing its configuration catalog.

## `GameConfig`

```csharp
public sealed class GameConfig
```

Emerald Expansion's configuration, set from a mod the way a romhack sets `include/config/*.h`: by the option's source
name and its source value, without recompiling.

Every place the game reads an option goes through a native selector, so a selection applies everywhere at once.
Without a selection, an option keeps its compiled value. Select values while mods load.

When several mods select the same option, the mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins, and
the conflict is reported in [`Conflicts`](#gameconfigconflicts).

An option that this build can't switch at run time is refused, with the reason [`Describe`](#gameconfigdescribestring)
gives.

**Example:**

```csharp
game.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_5");
game.Config.ConfigureNamed("OW_BERRY_MOISTURE", "TRUE");
game.Config.ConfigureNamed("P_BALL_INHERITANCE", "GEN_6");
game.Config.ConfigureNamed("B_FLAG_INVERSE_BATTLE", "TRUE");
```

### `GameConfig.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What table options need from the build: the native functions of the `GetConfig` table, `ADMG_GetConfig`,
`ADMG_GetConfigDefault`, `ADMG_GetConfigMaximum` and `ADMG_IsConfigKnown`.

Read-only.

### `GameConfig.TrainerRequirements`

```csharp
public static Requirements TrainerRequirements { get; }
```

What setting a table option for one trainer's battles needs from the build: the `GetConfig` functions, and the battle
globals the selector reads to tell whose battle is running (`gTrainerBattleParameter`'s `opponentA` and `opponentB`,
`gMain`'s `inBattle`, `gBattleTypeFlags` with `BATTLE_TYPE_TRAINER` and `BATTLE_TYPE_LINK`).

Read-only.

### `GameConfig.Options`

```csharp
public IReadOnlyList<string> Options { get; }
```

Every option this build describes, by source name, sorted, selectable or not.

Read-only.

### `GameConfig.FixedOptions`

```csharp
public IReadOnlyList<string> FixedOptions { get; }
```

The table options the build lists as fixed, sorted: options whose value is also baked into data tables, header
constants or battle script assembly.

**Warnings.** A fixed option with measured data is judged by its data instead, so it can still be selectable. On
build 46, all 56 fixed options have measured data, so check [`IsSelectable`](#gameconfigisselectablestring) rather
than this list.

Read-only.

### `GameConfig.IsSelectable(string)`

```csharp
public bool IsSelectable(string option)
```

Whether selecting an option applies everywhere the game reads it, in this build.

| Parameter | Type | Meaning |
|---|---|---|
| `option` | `string` | The option's source name. |

**Returns:** [`Describe`](#gameconfigdescribestring)'s `IsSelectable`.

**Warnings.** The same exceptions as `Describe`.

### `GameConfig.Describe(string)`

```csharp
public ConfigOption Describe(string option)
```

What an option is, the values it takes, and whether this build can switch it.

| Parameter | Type | Meaning |
|---|---|---|
| `option` | `string` | The option's source name. |

**Returns:** the option. See [`ConfigOption`](#configoption).

**Warnings.** Throws `ArgumentException` if `option` is null or empty, and `NotSupportedException` if this build has no
such run-time option. For a switch, binding or setting, it also throws `InvalidOperationException` if the build lacks
the natives of that kind's selector, and `InvalidDataException` if the build describes the selector inconsistently.

### `GameConfig.RequirementsFor(string)`

```csharp
public Requirements RequirementsFor(string option)
```

What one option needs from the build, without requiring other options.

| Parameter | Type | Meaning |
|---|---|---|
| `option` | `string` | The option's source name. |

**Returns:** for a table option, the `GetConfig` functions and the option's tag constant; for a switch, binding or
setting, what its selector needs; for a data option, nothing.

**Warnings.** The same exceptions as [`Describe`](#gameconfigdescribestring).

### `GameConfig.Configure(string, uint)`

```csharp
public void Configure(string option, uint value)
```

Selects a value for an option, by number. Call it while your mod loads.

A table option's selection is clamped to what its storage holds ([`MaximumOf`](#gameconfigmaximumofguestcontext-string)).
A table or data option that also changes compiled data writes the data the build measured for the winning value as
the game starts: into the composed content tables, as a patch; into the loaded game image, for a table with no
content kind, once every mod has loaded; and, for the type chart, into the loaded chart as composition begins. The ROM
file isn't changed.

| Parameter | Type | Meaning |
|---|---|---|
| `option` | `string` | The option's source name. |
| `value` | `uint` | The value: a generation's number, a number, or 1 or 0 for `TRUE` or `FALSE`. |

**Warnings.** Throws:

- `NotSupportedException` if this build has no such option, or can't switch it at run time;
- `ArgumentOutOfRangeException` if the option doesn't take the value: a switch or binding takes only 0 and 1, a
  setting only its named values or range, and an option that changes compiled data only its measured values;
- `InvalidOperationException` once mods have finished loading, or, for a table option, if the build lacks the
  `GetConfig` functions ([`Requirements`](#gameconfigrequirements)).

### `GameConfig.ConfigureNamed(string, string)`

```csharp
public void ConfigureNamed(string option, string constant)
```

Selects a value for an option by its source constant, such as `GEN_5`, `TRUE`, or one of the option's own named
values, then works as [`Configure`](#gameconfigconfigurestring-uint). A table or data option takes any constant the
build names with a value that isn't negative.

| Parameter | Type | Meaning |
|---|---|---|
| `option` | `string` | The option's source name. |
| `constant` | `string` | The value's source constant. |

**Warnings.** Throws `ArgumentException` if `constant` is null or empty, and `ArgumentOutOfRangeException` if the
option doesn't take that constant in this build, plus `Configure`'s exceptions.

### `GameConfig.ConfigureForTrainer(ContentRef, string, uint)`

```csharp
public void ConfigureForTrainer(ContentRef trainer, string option, uint value)
```

Selects a value for a table option during one trainer's battles only, by number. Call it while your mod loads.

While a battle with `trainer` as `opponentA` or `opponentB` is running (a trainer battle, not a link battle), the
selector answers `value`, clamped to what the option's storage holds. At any other time the option reads as it would
without this call: the mod-wide selection from [`Configure`](#gameconfigconfigurestring-uint), or the compiled value.
Nothing is written to the game, so there is nothing to restore when the battle ends, and a reset or a rolled-back save
can't leave the value behind. When both opponents have a value for the option, `opponentA`'s is used. When several mods
set the same option for the same trainer, the load order decides, as for `Configure`.

Only table options can be set this way: switches, bindings, settings and data options are read elsewhere or baked into
data. Use it to give one trainer sharper AI tuning, such as `PREDICT_SWITCH_CHANCE`, without changing any other trainer.

| Parameter | Type | Meaning |
|---|---|---|
| `trainer` | `ContentRef` | The trainer, a base trainer or one a mod added. |
| `option` | `string` | The option's source name. |
| `value` | `uint` | The value: a generation's number, a number, or 1 or 0 for `TRUE` or `FALSE`. |

**Warnings.** Throws `NotSupportedException` if this build has no such option, can't switch it, or it isn't a table
option, and `InvalidOperationException` once mods have finished loading or if the build lacks what
[`TrainerRequirements`](#gameconfigtrainerrequirements) lists.

**Example:**

```csharp
var boss = ContentRef.Base("TRAINER_CALVIN_1");
game.Config.ConfigureForTrainer(boss, "PREDICT_SWITCH_CHANCE", 100);
game.Config.ConfigureNamedForTrainer(boss, "SMART_SWITCHING_OMNISCIENT", "TRUE");
```

### `GameConfig.ConfigureNamedForTrainer(ContentRef, string, string)`

```csharp
public void ConfigureNamedForTrainer(ContentRef trainer, string option, string constant)
```

Selects a value for a table option during one trainer's battles by its source constant, such as `TRUE`, then works as
[`ConfigureForTrainer`](#gameconfigconfigurefortrainercontentref-string-uint).

| Parameter | Type | Meaning |
|---|---|---|
| `trainer` | `ContentRef` | The trainer, a base trainer or one a mod added. |
| `option` | `string` | The option's source name. |
| `constant` | `string` | The value's source constant. |

**Warnings.** Throws `ArgumentException` if `constant` is null or empty, and `ArgumentOutOfRangeException` if the
option doesn't take that constant in this build, plus `ConfigureForTrainer`'s exceptions.

### `GameConfig.Current(GuestContext, string)`

```csharp
public uint Current(GuestContext context, string option)
```

The option's effective value, with the winning selection applied.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `option` | `string` | The option's source name. |

**Returns:** a generation's number or a number; 1 or 0 for `TRUE` or `FALSE`; or, for a binding, the flag or var ID
it's bound to, 0 when it's off.

**Warnings.** The same exceptions as [`Describe`](#gameconfigdescribestring). Reading the value can also fail for
every kind: it throws `NotSupportedException` when the running game can't answer for the option (a table option it
doesn't know, a switch or setting it has no selector for, a binding with no storage, or a data option whose compiled
value the build didn't measure), `InvalidOperationException` when a table option's `GetConfig` functions are missing,
and `InvalidDataException` when the game returns a value the option can't have.

### `GameConfig.Default(GuestContext, string)`

```csharp
public uint Default(GuestContext context, string option)
```

The option's compiled value, whatever mods selected.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `option` | `string` | The option's source name. |

**Returns:** the value, in the same form as [`Current`](#gameconfigcurrentguestcontext-string).

**Warnings.** The same exceptions as `Current`.

### `GameConfig.MaximumOf(GuestContext, string)`

```csharp
public uint MaximumOf(GuestContext context, string option)
```

The largest value a table option's storage holds, or the largest measured value of a data option. A larger selection
is clamped to it.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `option` | `string` | The option's source name. |

**Returns:** the largest value.

**Warnings.** Throws `NotSupportedException` for an option that isn't a table or data option, plus the exceptions of
[`Current`](#gameconfigcurrentguestcontext-string).

### `GameConfig.SlotOf(string)`

```csharp
public ushort SlotOf(string option)
```

The flag or var the build reserves for a binding option, which it uses when the option is bound.

| Parameter | Type | Meaning |
|---|---|---|
| `option` | `string` | The binding option's source name, such as `B_FLAG_INVERSE_BATTLE`. |

**Returns:** the flag or var ID.

**Warnings.** Throws `NotSupportedException` for an option that isn't a binding, or a binding the build reserves no
slot for, plus the exceptions of [`Describe`](#gameconfigdescribestring).

### `GameConfig.Conflicts`

```csharp
public static IReadOnlyList<ModKeyConflict> Conflicts { get; }
```

The options that two or more mods select, and which mod's selection is used, across table,
data, switch, binding and setting options.

Read-only.
