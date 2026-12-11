# Followers.cs

Source: `src/EmeraldExpansion.Sdk/World/Followers.cs`. Namespace: `EmeraldExpansion.Sdk.World`.

Turning on Emerald Expansion's own following Pokémon: a party Pokémon walking behind the player. Get it from
[`ExpansionGame.Followers`](../ExpansionGame.World.md#expansiongamefollowers).

## `GamePokemonFollowers`

```csharp
public sealed class GamePokemonFollowers
```

The game's following Pokémon, off by default.

The game decides whether there's a follower in its `UpdateFollowingPokemon` (`src/event_object_movement.c`), which
every caller goes through: map loads, returning to the field, field poison, the `updatefollowingmon` script command,
removing the follower NPC, and moving a held item or swapping Pokémon in the party menu.

The follower is the first party Pokémon the game's `GetFirstLiveMon` accepts: one that has HP, isn't an Egg or a Bad
Egg, and matches the species, met level and met location vars that the `OW_FOLLOWERS_ALLOWED_*` options are bound to,
if any are. A fainted lead is skipped.
Build 46 reads `OW_FOLLOWERS_ENABLED` while the game runs, so [`Enable`](#gamepokemonfollowersenable) only selects
it, and the game's own function does the rest. On a build without that option, `Enable` replaces
`UpdateFollowingPokemon` with build 46's body, written in C#, which calls the game's own functions for each step, as
the follower-pokemon-sdk example does.

Either way, the rest of what a follower does is the game's own code, which runs once the follower object exists. That
covers following the player, the Poké Ball animations, its graphics and palettes, talking to it, and how it handles
surfing, stairs, doors and warps.

**Example:**

```csharp
// While the mod loads
game.Followers.Enable();
```

### `GamePokemonFollowers.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What replacing `UpdateFollowingPokemon` needs from the build: the game functions the body calls, with their
prototypes, the symbols `gObjectEvents` and `gSprites`, and the struct members and constants it reads. A build that
selects `OW_FOLLOWERS_ENABLED` doesn't need them.

Read-only.

### `GamePokemonFollowers.Current`

```csharp
public ObjectEvent? Current { get; }
```

The following Pokémon's object, or `null` while there's none. It's the same object as
[`ObjectEventTable.Follower`](ObjectEvents.md#objecteventtablefollower).

Read-only.

### `GamePokemonFollowers.Enable()`

```csharp
public void Enable()
```

Turns the game's following Pokémon on. Call it while your mod loads. Calling it again from the same mod does nothing.

On a build that can select `OW_FOLLOWERS_ENABLED` while the game runs (build 46), it selects `TRUE`, as
[`GameConfig.ConfigureNamed`](../GameConfig.md#gameconfigconfigurenamedstring-string) does. The game's own
function then runs, with all its checks.

On any other build, it replaces `UpdateFollowingPokemon` with build 46's body. That body checks, in the game's order:

1. `OW_POKEMON_OBJECT_EVENTS` is on, and the flag that `B_FLAG_FOLLOWERS_DISABLED` is bound to isn't set
   (`FlagGet(0)` when it's unbound, as the game calls it);
2. there's a Pokémon to follow (as `GetFirstLiveMon` picks it), it has overworld graphics, and they're no bigger than
   32×32 on an indoor map;
3. `FLAG_TEMP_HIDE_FOLLOWER` isn't set, and the player has no follower NPC.

If any check fails, it removes the follower. Otherwise it spawns one at the player's position if there's none, and it
moves the follower to the player and hides it until it steps out when the Pokémon to follow has changed.

**Warnings.** On build 46, it throws what `ConfigureNamed` throws, including `InvalidOperationException` once mods
have finished loading. On other builds:

- it throws `InvalidOperationException` naming what the build lacks of
  [`Requirements`](#gamepokemonfollowersrequirements), or of what `OW_POKEMON_OBJECT_EVENTS` and
  `B_FLAG_FOLLOWERS_DISABLED` need;
- it throws `NotSupportedException` if the build doesn't have `OW_POKEMON_OBJECT_EVENTS` or
  `B_FLAG_FOLLOWERS_DISABLED` as run-time options at all;
- it throws `InvalidDataException` if `ObjectEvent.invisible` isn't a one-bit field;
- only one mod can replace `UpdateFollowingPokemon`, and none can if the project patches it. A second replacement
  throws `InvalidDataException`, naming the mod that already replaces it.

### `GamePokemonFollowers.Remove(GuestContext)`

```csharp
public void Remove(GuestContext ctx)
```

Removes the following Pokémon now, through the game's `RemoveFollowingPokemon`. If followers are on, it comes back the
next time the game runs `UpdateFollowingPokemon`, such as at the next map load.

| Parameter | Type | Meaning |
|---|---|---|
| `ctx` | `GuestContext` | The game thread's current context. |

**Warnings.** Throws `ArgumentNullException` if `ctx` is null. Calling the game function throws
`InvalidOperationException` off the game thread or with a context that isn't the current one.
