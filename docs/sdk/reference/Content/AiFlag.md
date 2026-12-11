# AiFlag.cs

Source: `src/EmeraldExpansion.Sdk/Content/AiFlag.cs`. Namespace: `EmeraldExpansion.Sdk.Content`.

The AI options a trainer can have, as C# flags.

## `AiFlag`

```csharp
public enum AiFlag : ulong
```

A trainer's AI options: the bits of `Trainer.aiFlags`, which upstream defines as `AI_FLAG_*` in
`include/constants/battle_ai.h`. Combine them with `|` and add them to a trainer with
[`TrainerRows.WithAiFlags`](TrainerRows.md#trainerrowswithaiflagsirowwriter-aiflag). What each option does is
upstream's AI, described there.

Bits 38 to 59 have no upstream option. They're the flags a mod can claim for an AI behaviour of its own, with
[`AiBehaviours.Claim`](TrainerAi.md#aibehavioursclaimexpansiongame-string-funcaiscorequery-int-int).

**Warnings.** No build descriptor measures these bits, so the values are taken from the pinned Expansion source,
not from the running build.

**Example:**

```csharp
game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base("TRAINER_ROXANNE_1"),
    row => row.WithAiFlags(AiFlag.SmartTrainer | AiFlag.AcePokemon));
```

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | No options. |
| `CheckBadMove` | 1 | `AI_FLAG_CHECK_BAD_MOVE`: avoids moves likely to fail. |
| `TryToFaint` | 2 | `AI_FLAG_TRY_TO_FAINT`: prioritises a knockout. |
| `CheckViability` | 4 | `AI_FLAG_CHECK_VIABILITY`: weighs moves and effects for the situation. |
| `ForceSetupFirstTurn` | 8 | `AI_FLAG_FORCE_SETUP_FIRST_TURN`. |
| `Risky` | 16 | `AI_FLAG_RISKY`. |
| `TryTo2Hko` | 32 | `AI_FLAG_TRY_TO_2HKO`. |
| `PreferBatonPass` | 64 | `AI_FLAG_PREFER_BATON_PASS`. |
| `DoubleBattle` | 128 | `AI_FLAG_DOUBLE_BATTLE`: set by the game for double battles. |
| `HpAware` | 256 | `AI_FLAG_HP_AWARE`. |
| `PowerfulStatus` | 512 | `AI_FLAG_POWERFUL_STATUS`. |
| `NegateUnaware` | 1024 | `AI_FLAG_NEGATE_UNAWARE`. |
| `WillSuicide` | 2048 | `AI_FLAG_WILL_SUICIDE`. |
| `PreferStatusMoves` | 4096 | `AI_FLAG_PREFER_STATUS_MOVES`. |
| `Stall` | 8192 | `AI_FLAG_STALL`. |
| `SmartSwitching` | 16384 | `AI_FLAG_SMART_SWITCHING`. |
| `AcePokemon` | 32768 | `AI_FLAG_ACE_POKEMON`: the last party member is held back until it is the last one left. |
| `Omniscient` | 65536 | `AI_FLAG_OMNISCIENT`. |
| `SmartMonChoices` | 131072 | `AI_FLAG_SMART_MON_CHOICES`. |
| `Conservative` | 262144 | `AI_FLAG_CONSERVATIVE`. |
| `SequenceSwitching` | 524288 | `AI_FLAG_SEQUENCE_SWITCHING`. |
| `DoubleAcePokemon` | 1048576 | `AI_FLAG_DOUBLE_ACE_POKEMON`: the last two party members are held back. |
| `WeighAbilityPrediction` | 2097152 | `AI_FLAG_WEIGH_ABILITY_PREDICTION`. |
| `PreferHighestDamageMove` | 4194304 | `AI_FLAG_PREFER_HIGHEST_DAMAGE_MOVE`. |
| `PredictSwitch` | 8388608 | `AI_FLAG_PREDICT_SWITCH`. |
| `PredictIncomingMon` | 16777216 | `AI_FLAG_PREDICT_INCOMING_MON`. |
| `PpStallPrevention` | 33554432 | `AI_FLAG_PP_STALL_PREVENTION`. |
| `PredictMove` | 67108864 | `AI_FLAG_PREDICT_MOVE`. |
| `SmartTera` | 134217728 | `AI_FLAG_SMART_TERA`. |
| `AssumeStab` | 268435456 | `AI_FLAG_ASSUME_STAB`. |
| `AssumeStatusMoves` | 536870912 | `AI_FLAG_ASSUME_STATUS_MOVES`. |
| `AttacksPartner` | 1073741824 | `AI_FLAG_ATTACKS_PARTNER`. |
| `KnowOpponentParty` | 2147483648 | `AI_FLAG_KNOW_OPPONENT_PARTY`. |
| `RandomizeSwitchin` | 4294967296 | `AI_FLAG_RANDOMIZE_SWITCHIN`. |
| `RandomizePartyIndices` | 8589934592 | `AI_FLAG_RANDOMIZE_PARTY_INDICES`. |
| `AbilityOmniscience` | 17179869184 | `AI_FLAG_ABILITY_OMNISCIENCE`. |
| `ItemOmniscience` | 34359738368 | `AI_FLAG_ITEM_OMNISCIENCE`. |
| `MoveOmniscience` | 68719476736 | `AI_FLAG_MOVE_OMNISCIENCE`. |
| `DeepPartnerThinking` | 137438953472 | `AI_FLAG_DEEP_PARTNER_THINKING`. |
| `DynamicFunc` | 1152921504606846976 | `AI_FLAG_DYNAMIC_FUNC`: the battle runs `AI_DynamicFunc` on every move's score. |
| `Roaming` | 2305843009213693952 | `AI_FLAG_ROAMING`. |
| `Safari` | 4611686018427387904 | `AI_FLAG_SAFARI`. |
| `FirstBattle` | 9223372036854775808 | `AI_FLAG_FIRST_BATTLE`. |
| `BasicTrainer` | 7 | `AI_FLAG_BASIC_TRAINER`. |
| `SmartTrainer` | 4462952455 | `AI_FLAG_SMART_TRAINER`. |
