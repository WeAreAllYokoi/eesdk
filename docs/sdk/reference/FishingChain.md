# FishingChain.cs

Source: `src/EmeraldExpansion.Sdk/FishingChain.cs`. Namespace: `EmeraldExpansion.Sdk`.

The fishing chain: fishing up Pokémon one after another raises the chance that the next one is shiny.

## `FishingChain`

```csharp
public static class FishingChain
```

The fishing streak. It counts only while the `I_FISHING_CHAIN` switch is on, which is off by default; set it with
[`GameConfig.ConfigureNamed`](GameConfig.md#gameconfigconfigurenamedstring-string).

The game keeps the streak in one byte, `gChainFishingDexNavStreak`, which isn't saved. It goes up by one each time a
fishing encounter is made (`UpdateChainFishingStreak`), and stops at 255. A fished Pokémon gets two extra shiny rolls
per point of the streak, up to 20 points, so at most 40.

The game sets the streak back to 0 when:

- nothing bites;
- the Pokémon gets away;
- a battle with a shiny fished Pokémon ends;
- the player enters another map.

**Example:**

```csharp
FishingChain.OnAdvanced(game, (ctx, streak) => mod.Log.Info($"Fishing streak: {streak}"));
```

### `FishingChain.Streak(ExpansionGame)`

```csharp
public static int Streak(ExpansionGame game)
```

The current streak.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |

**Returns:** the streak, 0 to 255.

**Warnings.** Throws `ArgumentNullException` if `game` is null, and `ArgumentException` if the build has no
`gChainFishingDexNavStreak` symbol.

### `FishingChain.OnAdvanced(ExpansionGame, Action<GuestContext, int>)`

```csharp
public static void OnAdvanced(ExpansionGame game, Action<GuestContext, int> advanced)
```

Runs `advanced` each time the game's `UpdateChainFishingStreak` returns, with the streak it left.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | The running game. |
| `advanced` | `Action<GuestContext, int>` | Gets the call's context and the streak. |

**When it fires:** on the game thread, as each fishing encounter is made. It fires with the switch off too, when the
streak doesn't change, and at 255.

**Warnings.** The resets to 0 are direct writes elsewhere in the game, which no hook sees; read
[`Streak`](#fishingchainstreakexpansiongame) when you need the value then. Throws `ArgumentNullException` if `game` or
`advanced` is null, and `ArgumentException` if the build has no `gChainFishingDexNavStreak` symbol. If `advanced`
throws, the game stops and names your mod, as for any hook.
