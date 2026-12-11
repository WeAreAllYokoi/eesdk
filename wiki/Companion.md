A companion is a character who walks behind the player for part of the story, the way companions follow the player in
Diamond and Pearl. Emerald Expansion calls it the NPC follower. It can fight beside the player as a battle partner, and
it limits what the player can do while it's there. A mod gives the player a companion from a script, and reads it
through [`game.Companion`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Companion.md#gamecompanion).

This is a person following the player. Following Pokémon are a separate feature; see
[world state](World-state#following-pokémon).

## Turn the feature on

Companions are off in build 46. Turn them on while your mod loads:

```csharp
game.Config.ConfigureNamed("FNPC_ENABLE_NPC_FOLLOWERS", "TRUE");
```

## Give the player a companion

A script starts and ends the following, with the follower commands of the [script builder](Event-scripts):

```csharp
game.Scripts.Define("join-me", s => s
    .Lock()
    .MsgBox("I'll come with you!")
    .SetFollowerNpc(1, (int)(CompanionAbilities.AllLand | CompanionAbilities.ClearOnWhiteOut), "companion-talk")
    .Release()
    .End());
```

- [`SetFollowerNpc`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/ScriptBuilder.md#scriptbuildersetfollowernpcint-int-string-int) turns an
  object on the map, by local ID, into the companion.
  [`CreateFollowerNpc`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/ScriptBuilder.md#scriptbuildercreatefollowernpcint-int-string-int) makes
  one from graphics alone.
- The script key is what runs when the player talks to the companion.
- The battle partner number makes it fight beside the player in battles.
- [`DestroyFollowerNpc`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Scripts/ScriptBuilder.md#scriptbuilderdestroyfollowernpc) sends it away;
  `HideFollowerNpc`, `FaceFollowerNpc` and `ChangeFollowerBattler` do what they say.

Once it follows, the game moves it with the player, through steps, doors, Surf and warps. Movement commands address it
as `OBJ_EVENT_ID_NPC_FOLLOWER`.

## Decide what the player may do

The flags are [`CompanionAbilities`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Companion.md#companionabilities). Without a flag, the game refuses
that action while the companion follows: riding the Bike, leaving by Fly or an Escape Rope, Surf, Waterfall, Dive. With
`ClearOnWhiteOut`, the companion leaves if the player whites out; without it, it stays with the player.

Bind `FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE` or `FNPC_FLAG_PARTNER_WILD_BATTLES` to heal the party after its battles,
or have it join wild battles; see [feature bindings](Feature-bindings).

## Read the companion from C#

From a game callback:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    if (game.Companion.Current(ctx) is { } companion)
        mod.Log.Info($"A companion is following, battle partner {companion.BattlePartner}.");
});
```

[`Current`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Companion.md#gamecompanioncurrentguestcontext) is `null` when no one follows.
[`Dismiss`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Companion.md#gamecompaniondismissguestcontext) sends the companion away from C#. The game saves
the companion, so it's still following when the player continues.
