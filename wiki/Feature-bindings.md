Some of Emerald Expansion's features are switched on by a flag or a var rather than a fixed setting. Inverse battles are
the classic case: the game checks `B_FLAG_INVERSE_BATTLE`, and if that names a flag and the flag is set, the type chart
turns around. In the source headers, a romhack picks which flag by writing its ID into the option, or leaves it at 0 to
leave the feature out.

A binding is one of those options, `B_FLAG_*`, `B_VAR_*` and the like, as ADMG-101's build runs it. Every binding has a
slot of its own, a flag or var set aside for it, so no mod has to find a free one. Binding the option points the
feature at that slot; the slot then decides, from moment to moment, whether the feature is on.

## Binding an option

Bindings are [configuration](Configuration) options of the `Binding` kind, set through `game.Config` while your mod
loads:

```csharp
game.Config.ConfigureNamed("B_FLAG_INVERSE_BATTLE", "TRUE");
uint flag = game.Config.SlotOf("B_FLAG_INVERSE_BATTLE");
```

- `TRUE` binds the option to its reserved slot. [`SlotOf`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/GameConfig.md#gameconfigslotofstring) gives the
  slot's flag or var ID.
- `FALSE` leaves it 0, so the feature is off, whatever any flag says.
- With no selection, the option keeps the value the build was compiled with.

Binding only says which flag or var the game checks. It doesn't set the flag, start a battle or open a menu: after
binding `B_FLAG_INVERSE_BATTLE`, battles are inverse while its flag is set, and normal while it's clear. Set and read the
slot as any other flag or var, with [`game.Flags` and `game.Vars`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md).

**The slots are saved with the game.** When the game saves, each binding's value goes into the platform's
feature-state section, `platform/feature-state`, by the binding's name, and it comes back when the save loads. A new
game clears them all. So a difficulty the player chose, or DexNav marked as obtained, is still there when they continue
the save.

When several mods bind the same option, the usual rule holds: the mod higher in the [load order](Load-order) wins.

## Every binding

Each binding is a flag or a var, as its slot is. Unless the table says otherwise, its compiled value is 0, so the
feature is off until a mod binds it.

| Option | Slot | What it controls |
|---|---|---|
| `B_EV_CAP_VARIABLE` | var | The var the EV cap comes from, when `B_EV_CAP_TYPE` is `EV_CAP_VARIABLE`. Compiled as 8. |
| `B_FLAG_AI_VS_AI_BATTLE` | flag | While set, the AI controls the player's Pokémon in the next battle. |
| `B_FLAG_BADGE_BOOST_ATTACK` | flag | While set, and `B_BADGE_BOOST` is `GEN_3`, the player's Pokémon get more Attack. Compiled as `FLAG_BADGE01_GET`. |
| `B_FLAG_BADGE_BOOST_DEFENSE` | flag | The same, for Defense. Compiled as `FLAG_BADGE05_GET`. |
| `B_FLAG_BADGE_BOOST_SPATK` | flag | The same, for Sp. Atk. Compiled as `FLAG_BADGE07_GET`. |
| `B_FLAG_BADGE_BOOST_SPDEF` | flag | The same, for Sp. Def. Compiled as `FLAG_BADGE07_GET`. |
| `B_FLAG_BADGE_BOOST_SPEED` | flag | The same, for Speed. Compiled as `FLAG_BADGE03_GET`. |
| `B_FLAG_DYNAMAX_BATTLE` | flag | While set, the player can Dynamax, with the Dynamax Band. Opponents aren't held to it. |
| `B_FLAG_FOLLOWERS_DISABLED` | flag | While set, follower Pokémon are off. |
| `B_FLAG_INVERSE_BATTLE` | flag | While set, battles use the type chart inverted. |
| `B_FLAG_NO_WHITEOUT` | flag | While set, the player can't white out against trainers. The party isn't healed. |
| `B_FLAG_SKY_BATTLE` | flag | While set, scripted Sky Battles can be fought. |
| `B_FLAG_SLEEP_CLAUSE` | flag | While set, the sleep clause holds: a side with a Pokémon asleep can't have another put to sleep. |
| `B_FLAG_TERA_ORB_CHARGED` | flag | Whether the Tera Orb is charged. Healing sets it, and Terastallizing clears it. |
| `B_FLAG_TERA_ORB_NO_COST` | flag | While set, Terastallizing doesn't use up the Tera Orb's charge. |
| `B_FLAG_VICTORY_CATCH_GUARANTEED` | flag | While set, after defeating a wild Pokémon the player is offered a catch that always succeeds, and can't catch it any other way. |
| `B_FLAG_VICTORY_CATCH_RANDOM` | flag | The same, with the usual catch chance. |
| `B_LEVEL_CAP_VARIABLE` | var | The var the level cap comes from, when `B_LEVEL_CAP_TYPE` is `LEVEL_CAP_VARIABLE`. |
| `B_VAR_DIFFICULTY` | var | Which difficulty's version of each trainer battles. Set it after a new game's data is set up. |
| `B_VAR_NO_BAG_USE` | var | 1 stops the bag in trainer battles; 2 in wild battles too. |
| `B_VAR_SKY_BATTLE` | var | Where the game remembers the positions of the Pokémon used in a Sky Battle. |
| `B_VAR_WILD_AI_FLAGS` | var | AI flags added to wild Pokémon's, up to `1 << 15`. |
| `DN_FLAG_DETECTOR_MODE` | flag | While set, DexNav finds hidden Pokémon. See [DexNav](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/DexNav.md). |
| `DN_FLAG_DEXNAV_GET` | flag | While set, DexNav is in the start menu. |
| `DN_FLAG_SEARCHING` | flag | Set while DexNav searches for a Pokémon. |
| `DN_VAR_SPECIES` | var | The species registered to DexNav. |
| `DN_VAR_STEP_COUNTER` | var | DexNav's steps toward finding a hidden Pokémon. |
| `FLAG_TEXT_SPEED_INSTANT` | flag | While set, text prints at once. |
| `FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE` | flag | While set, the party is healed after every battle with a following partner. |
| `FNPC_FLAG_PARTNER_WILD_BATTLES` | flag | While set, a following partner joins wild battles. |
| `I_EXP_SHARE_FLAG` | flag | While set, every party Pokémon gains experience, whether it battled or not. |
| `I_ORAS_DOWSING_FLAG` | flag | While set, the Dowsing Machine works as in ORAS. |
| `I_VS_SEEKER_CHARGING` | flag | Bound, it switches the VS Seeker on, and the flag is set while trainers wait for a rematch. See [Rematches](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Rematches.md). |
| `OW_FLAG_MOVE_UNION_ROOM_CHECK` | flag | While set, the game checks the Union Room only when healing, not on entering a Pokémon Center. |
| `OW_FLAG_NO_COLLISION` | flag | While set, the player walks through anything. It's meant for debugging. |
| `OW_FLAG_NO_TRAINER_SEE` | flag | While set, trainers battle only when spoken to. |
| `OW_FLAG_PAUSE_TIME` | flag | While set, and the game uses its own clock, the clock's seconds stand still. |
| `OW_FLAG_POKE_RIDER` | flag | While set, pressing R on the region map flies to the place under the cursor. |
| `OW_FLAG_SUPPRESS_NAME_BOX` | flag | While set, no name box shows. |
| `OW_FOLLOWERS_ALLOWED_MET_LOC` | var | When set, only Pokémon met at this location follow. |
| `OW_FOLLOWERS_ALLOWED_MET_LVL` | var | When set, only Pokémon met at this level follow. |
| `OW_FOLLOWERS_ALLOWED_SPECIES` | var | When set, only Pokémon of this species follow. |
| `P_FLAG_EGG_MOVES` | flag | While set, the move relearner offers egg moves. |
| `P_FLAG_FORCE_NO_SHINY` | flag | While set, no wild or gift Pokémon is shiny. |
| `P_FLAG_FORCE_SHINY` | flag | While set, every wild and gift Pokémon is shiny. |
| `P_FLAG_SUMMARY_SCREEN_IV_EV_INFO` | flag | While set, the summary's skills page cycles through stats, IVs and EVs. |
| `P_FLAG_TUTOR_MOVES` | flag | While set, the move relearner offers tutor moves. |
| `P_POKERUS_FLAG_INFECTION` | flag | Pokérus can infect only while it's set. Spreading isn't affected. |
| `VAR_LAST_REPEL_LURE_USED` | var | Where the game remembers the last Repel or Lure used, to offer it again. |
| `WE_FLAG_FORCE_DOUBLE_WILD` | flag | While set, wild battles on land and water are double battles. |
| `WE_FLAG_NO_CATCHING` | flag | While set, wild Pokémon can't be caught. |
| `WE_FLAG_NO_ENCOUNTER` | flag | While set, there are no wild encounters. |
| `WE_FLAG_NO_RUNNING` | flag | While set, the player can't run from wild battles, and Roar, Whirlwind and, before Gen 8, Teleport fail. |
| `WE_OWE_FLAG_DISABLED` | flag | While set, generated overworld encounters are off. See [overworld encounters](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/OverworldEncounters.md). |
| `WE_SMART_WILD_AI_FLAG` | flag | While set, wild Pokémon use every AI flag. |

The descriptions come from the build's own `include/config` headers; the features themselves are Emerald Expansion's.
