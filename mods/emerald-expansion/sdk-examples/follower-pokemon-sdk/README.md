# Follower Pokémon

`follower-pokemon-sdk` makes your lead Pokémon follow you in the overworld. It's an example of replacing a game
function with the Emerald Expansion SDK.

## What it does

Emerald Expansion has its own follower Pokémon, and `OW_FOLLOWERS_ENABLED` leaves them off by default. While they're
off, `UpdateFollowingPokemon`, the function that creates the follower, removes it instead. The mod replaces that
function with its body without the check. The body calls the game's own functions to find, spawn, move and remove the
follower. Movement, animation, Poké Ball effects, sprites, talking to the follower, surfing, warps and battles are the
game's own code too.

A mod that only wants followers on can call `game.Followers.Enable` instead.

The mod holds no addresses or offsets of its own:

| What it needs | Where it comes from |
| --- | --- |
| A check that the build has what it uses | `ExpansionSdk.Attach` checks the `requires` block of `mod.json`: each function with its prototype, and the symbols, members, constants and `sdk.world` capability it uses |
| The replacement | `Functions.Replace("UpdateFollowingPokemon", ...)` |
| Calls to the game's functions | `Functions.Call(ctx, "X", ...)`, which checks the call against the build's prototype and puts every register back afterwards |
| Addresses and struct members | `Symbols.Address("gObjectEvents")` and `gSprites`, and the SDK's views of the game's structs |
| Constants | The build's layout and its name tables |

The body writes two members, `objEvent->invisible` and `sprite->data[6]`, at the offsets of the running build's
layout, through the callback's `GuestContext`.

## Using it

The mod depends on the SDK (`emerald-expansion-sdk:^0.2.0`), which the game host carries. A host without it refuses
the mod.

Build it with the other examples:

```powershell
dotnet build mods\emerald-expansion\sdk-examples\follower-pokemon-sdk\FollowerPokemonSdk.csproj -c Release
```

The package is `bin\Release\net10.0\package\follower-pokemon-sdk-1.0.0.zip`, with `mod.json` and
`follower-pokemon-sdk.dll` in it. Install it from the launcher's mods page.

## Verification

ADMG-101's `scripts/sdk/Invoke-SdkVerification.ps1` has three scenarios for it: `FollowerWithMod` plays the game with
the mod installed, `FollowerModRemoved` continues that save without it, and `FollowerReenabled` continues it with the
mod back. Run them in that order. They are in `mods/emerald-expansion/follower-pokemon/verification` there.
