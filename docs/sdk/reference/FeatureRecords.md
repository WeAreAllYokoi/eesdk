# FeatureRecords.cs

Source: `src/EmeraldExpansion.Sdk/FeatureRecords.cs`. Namespace: `EmeraldExpansion.Sdk`.

Two read-only questions for the game's own records: which form a Pokémon would change into, given the facts you pass,
and what one of the game's fixed mass outbreaks is. Neither changes anything. Get it from
[`ExpansionGame.FeatureRecords`](#expansiongamefeaturerecords). To change a Pokémon's form, use
[`GameForms`](Forms.md#gameforms); for outbreaks in play, [`GameOutbreaks`](Outbreaks.md#gameoutbreaks).

### `ExpansionGame.FeatureRecords`

```csharp
public GameFeatureRecords FeatureRecords { get; }
```

Form and outbreak record queries. See [`GameFeatureRecords`](#gamefeaturerecords). Each query checks its own
requirements when it runs.

Read-only.

## `FormChangeQuery`

```csharp
public sealed record FormChangeQuery
```

The facts the game's form-change decision reads, for
[`GameFeatureRecords.FormChangeTarget`](#gamefeaturerecordsformchangetargetguestcontext-formchangequery). It's the
build's `struct FormChangeContext`. IDs are the build's full-width IDs. Set the ones the trigger checks; the rest can
stay 0.

### `FormChangeQuery.Method`

```csharp
public ushort Method { get; init; }
```

The trigger to decide for, as its `FORM_CHANGE_*` number. Only the species' form-change rows with this trigger are
considered. [`GameForms.Value`](Forms.md#gameformsvalueformchangemethod) gives the number of a
[`FormChangeMethod`](Forms.md#formchangemethod).

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.Species`

```csharp
public uint Species { get; init; }
```

The Pokémon's current species. Its rows are the ones considered, and a row whose target is this same species is
skipped.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.PartyItemUsed`

```csharp
public uint PartyItemUsed { get; init; }
```

The item being used on the Pokémon, for `ITEM_USE` and `ITEM_USE_MULTICHOICE`.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.MultichoiceSelection`

```csharp
public ushort MultichoiceSelection { get; init; }
```

The menu entry the player picked, counting from 0, for `ITEM_USE_MULTICHOICE`.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.HeldItem`

```csharp
public uint HeldItem { get; init; }
```

The item the Pokémon holds, for the triggers that check one, such as `ITEM_HOLD`.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.Ability`

```csharp
public uint Ability { get; init; }
```

The Pokémon's ability, for the triggers that check one.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.LearnedMove`

```csharp
public uint LearnedMove { get; init; }
```

Copied into the record's `learnedMove` member, but build 46's decision doesn't read it: the `MOVE` trigger looks at
[`Moves`](#formchangequerymoves) instead.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.Status`

```csharp
public uint Status { get; init; }
```

The Pokémon's status bits, for `STATUS` and the status check of `ITEM_USE`.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.Moves`

```csharp
public IReadOnlyList<uint> Moves { get; init; }
```

The Pokémon's moves, for the `MOVE` and `BATTLE_MEGA_EVOLUTION_MOVE` triggers. It must have exactly as many entries as
the build has move slots, 4 in build 46.

**Default:** four zeros.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.Hp`

```csharp
public ushort Hp { get; init; }
```

Current HP, for the HP-percentage triggers.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.MaxHp`

```csharp
public ushort MaxHp { get; init; }
```

Max HP, for the HP-percentage triggers.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.GigantamaxFactor`

```csharp
public bool GigantamaxFactor { get; init; }
```

Whether the Pokémon has the Gigantamax Factor, for `BATTLE_GIGANTAMAX`.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.TeraType`

```csharp
public uint TeraType { get; init; }
```

The Pokémon's Tera type, for `BATTLE_TERASTALLIZATION`.

Set when the object is created (`init`), read-only after that.

### `FormChangeQuery.Level`

```csharp
public byte Level { get; init; }
```

The Pokémon's level, for the minimum level of `BATTLE_HP_PERCENT_TURN_END` and `BATTLE_HP_PERCENT_SEND_OUT`. The
record keeps it in 7 bits, so it can be 0 to 127.

Set when the object is created (`init`), read-only after that.

## `GameFeatureRecords`

```csharp
public sealed class GameFeatureRecords
```

Read-only queries of the game's form-change rules and fixed outbreak table. Each copies its record onto the game's
stack, so nothing is left behind.

**Example:**

```csharp
// Would this Arceus change form if it held a Zap Plate?
uint target = game.FeatureRecords.FormChangeTarget(ctx, new FormChangeQuery
{
    Method = (ushort)game.Forms.Value(FormChangeMethod.ItemHold),
    Species = (uint)game.Ids.Species["SPECIES_ARCEUS_NORMAL"],
    HeldItem = (uint)game.Ids.Items["ITEM_ZAP_PLATE"],
    Ability = (uint)game.Ids.Abilities["ABILITY_MULTITYPE"],
});
```

### `GameFeatureRecords.FormChangeRequirements`

```csharp
public static Requirements FormChangeRequirements { get; }
```

What [`FormChangeTarget`](#gamefeaturerecordsformchangetargetguestcontext-formchangequery) needs from the build: the
function `ADMG_GetFormChangeTargetSpecies`, and the members of `FormChangeContext` with their types.

Read-only.

### `GameFeatureRecords.OutbreakRequirements`

```csharp
public static Requirements OutbreakRequirements { get; }
```

What [`StaticOutbreak`](#gamefeaturerecordsstaticoutbreakguestcontext-uint) needs from the build: the function
`ADMG_CopyStaticOutbreak`, and the members of `MassOutbreak` with their types.

Read-only.

### `GameFeatureRecords.FormChangeTarget(GuestContext, FormChangeQuery)`

```csharp
public uint FormChangeTarget(GuestContext context, FormChangeQuery query)
```

Asks the game's form-change rules which species the query's Pokémon would change into
(`GetFormChangeTargetSpecies_Internal`). It doesn't change any Pokémon.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `query` | `FormChangeQuery` | The facts to decide on. |

**Returns:** the species it would change into. When no row applies, or the species has no form-change rows, that's
`Species` itself, not 0.

**Warnings.** Throws:

- `ArgumentNullException` if `query` or its `Moves` is null;
- `ArgumentException` if `Moves` doesn't have exactly the build's number of move slots;
- `ArgumentOutOfRangeException` for a value too big for its member, such as a `Level` above 127;
- `InvalidOperationException` if the build lacks [`FormChangeRequirements`](#gamefeaturerecordsformchangerequirements);
- `InvalidDataException` if a member's layout isn't an unsigned number the SDK can write.

Calling the game function throws `ArgumentNullException` if `context` is null, and `InvalidOperationException` off
the game thread or with a context that isn't the current one.

### `GameFeatureRecords.StaticOutbreak(GuestContext, uint)`

```csharp
public StaticOutbreak? StaticOutbreak(GuestContext context, uint index)
```

Copies one of the game's fixed mass outbreaks, from the table `StartStaticMassOutbreak` starts outbreaks from. It
doesn't start an outbreak or change the save.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game thread's current context. |
| `index` | `uint` | The outbreak, an `OUTBREAK_ID_*` value, from 0 to `OUTBREAK_COUNT` − 1. |

**Returns:** the outbreak, or `null` for an index outside the table. See [`StaticOutbreak`](#staticoutbreak).

**Warnings.** Throws `InvalidOperationException` if the build lacks
[`OutbreakRequirements`](#gamefeaturerecordsoutbreakrequirements), and `InvalidDataException` if the game returns an
answer the SDK doesn't know. Throws the same context exceptions as `FormChangeTarget`.

## `StaticOutbreak`

```csharp
public sealed record StaticOutbreak
```

A copy of one of the game's fixed mass outbreaks, as
[`GameFeatureRecords.StaticOutbreak`](#gamefeaturerecordsstaticoutbreakguestcontext-uint) returns it.

### `StaticOutbreak(uint, IReadOnlyList<uint>, byte, byte, byte, uint)`

```csharp
public StaticOutbreak(uint Species, IReadOnlyList<uint> Moves, byte Level, byte Probability, byte Duration, uint Location)
```

Describes an outbreak. The SDK makes these from the game's table; one a mod makes itself describes nothing in the
game.

| Parameter | Type | Meaning |
|---|---|---|
| `Species` | `uint` | The species that appears. |
| `Moves` | `IReadOnlyList<uint>` | Its moves. |
| `Level` | `byte` | Its level. |
| `Probability` | `byte` | How often it appears. |
| `Duration` | `byte` | How many days it lasts. |
| `Location` | `uint` | The map it's on. |

### `StaticOutbreak.Species`

```csharp
public uint Species { get; init; }
```

The species that appears, such as `SPECIES_SEEDOT`.

Set when the object is created (`init`), read-only after that.

### `StaticOutbreak.Moves`

```csharp
public IReadOnlyList<uint> Moves { get; init; }
```

The moves the outbreak's Pokémon know, one per move slot; an unused slot is 0.

Set when the object is created (`init`), read-only after that.

### `StaticOutbreak.Level`

```csharp
public byte Level { get; init; }
```

The outbreak's Pokémon's level.

Set when the object is created (`init`), read-only after that.

### `StaticOutbreak.Probability`

```csharp
public byte Probability { get; init; }
```

The outbreak's probability, 0 to 100, which starting the outbreak copies into the save's
`outbreakPokemonProbability`.

Set when the object is created (`init`), read-only after that.

### `StaticOutbreak.Duration`

```csharp
public byte Duration { get; init; }
```

How many days the outbreak lasts once it starts.

Set when the object is created (`init`), read-only after that.

### `StaticOutbreak.Location`

```csharp
public uint Location { get; init; }
```

The map the outbreak is on, as the build's map ID, such as `MAP_ROUTE102`.

Set when the object is created (`init`), read-only after that.
