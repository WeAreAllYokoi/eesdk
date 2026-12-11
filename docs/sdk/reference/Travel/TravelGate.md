# TravelGate.cs

Source: `src/EmeraldExpansion.Sdk/Travel/TravelGate.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

Rules that decide whether a fast-travel destination is open when the player talks to its Captain.

## `TravelGate`

```csharp
public abstract record TravelGate
```

A rule for [`TravelDestination.Opens`](TravelDestination.md#traveldestinationopens). Evaluated on the game thread inside
the Captain's script each time the player talks to them.

### `TravelGate.Always`

```csharp
public static TravelGate Always { get; }
```

Always open.

Read-only.

### `TravelGate.Never`

```csharp
public static TravelGate Never { get; }
```

Never open.

Read-only.

### `TravelGate.Champion`

```csharp
public static TravelGate Champion { get; }
```

Open once the player is a Pokémon League Champion (`FLAG_SYS_GAME_CLEAR` in Hoenn or
`ADMG_KANTO_FLAG_SYS_GAME_CLEAR` in Kanto).

Read-only.

### `TravelGate.Badges(int)`

```csharp
public static TravelGate Badges(int count)
```

Open once the player has at least `count` badges in Hoenn (`FLAG_BADGE01_GET` to `FLAG_BADGE08_GET`) or in Kanto
(`ADMG_KANTO_FLAG_BADGE01_GET` to `ADMG_KANTO_FLAG_BADGE08_GET`). Each region is counted on its own.

| Parameter | Type | Meaning |
|---|---|---|
| `count` | `int` | The number of badges required, from 1 to 8. |

**Returns:** the gate.

**Warnings.** Throws `ArgumentOutOfRangeException` if `count` is outside 1 to 8.

### `TravelGate.Flag(string)`

```csharp
public static TravelGate Flag(string flag)
```

Open while a flag is set. Accepts any flag name in the build's main flag table or Kanto's regional flag bank.

| Parameter | Type | Meaning |
|---|---|---|
| `flag` | `string` | The flag's name, such as `FLAG_SYS_GAME_CLEAR` or `ADMG_KANTO_FLAG_SYS_GAME_CLEAR`. |

**Returns:** the gate.

**Warnings.** Throws `ArgumentNullException` if `flag` is null, and `ArgumentException` if it is empty or white space.

### `TravelGate.When(Func<ScriptCall, bool>)`

```csharp
public static TravelGate When(Func<ScriptCall, bool> check)
```

Open when `check` returns `true`. It runs on the game thread inside the Captain's script.

| Parameter | Type | Meaning |
|---|---|---|
| `check` | `Func<ScriptCall, bool>` | The rule to evaluate. |

**Returns:** the gate.

**Warnings.** Throws `ArgumentNullException` if `check` is null.
