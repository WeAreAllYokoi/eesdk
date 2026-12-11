namespace EmeraldExpansion.Sdk.Content;

/// <summary>
/// A trainer's AI options (<c>AI_FLAG_*</c> in <c>include/constants/battle_ai.h</c>), the bits of <c>Trainer.aiFlags</c>. No
/// descriptor measures them, so the values are the pinned source's. Combine them with <c>|</c> and write them with
/// <see cref="TrainerRows.WithAiFlags"/>.
/// </summary>
[Flags]
public enum AiFlag : ulong
{
    /// <summary>No options.</summary>
    None = 0,
    /// <summary><c>AI_FLAG_CHECK_BAD_MOVE</c>: avoids moves likely to fail.</summary>
    CheckBadMove = 1UL << 0,
    /// <summary><c>AI_FLAG_TRY_TO_FAINT</c>: prioritises a knockout.</summary>
    TryToFaint = 1UL << 1,
    /// <summary><c>AI_FLAG_CHECK_VIABILITY</c>: weighs moves and effects for the situation.</summary>
    CheckViability = 1UL << 2,
    /// <summary><c>AI_FLAG_FORCE_SETUP_FIRST_TURN</c>.</summary>
    ForceSetupFirstTurn = 1UL << 3,
    /// <summary><c>AI_FLAG_RISKY</c>.</summary>
    Risky = 1UL << 4,
    /// <summary><c>AI_FLAG_TRY_TO_2HKO</c>.</summary>
    TryTo2Hko = 1UL << 5,
    /// <summary><c>AI_FLAG_PREFER_BATON_PASS</c>.</summary>
    PreferBatonPass = 1UL << 6,
    /// <summary><c>AI_FLAG_DOUBLE_BATTLE</c>: set by the game for double battles.</summary>
    DoubleBattle = 1UL << 7,
    /// <summary><c>AI_FLAG_HP_AWARE</c>.</summary>
    HpAware = 1UL << 8,
    /// <summary><c>AI_FLAG_POWERFUL_STATUS</c>.</summary>
    PowerfulStatus = 1UL << 9,
    /// <summary><c>AI_FLAG_NEGATE_UNAWARE</c>.</summary>
    NegateUnaware = 1UL << 10,
    /// <summary><c>AI_FLAG_WILL_SUICIDE</c>.</summary>
    WillSuicide = 1UL << 11,
    /// <summary><c>AI_FLAG_PREFER_STATUS_MOVES</c>.</summary>
    PreferStatusMoves = 1UL << 12,
    /// <summary><c>AI_FLAG_STALL</c>.</summary>
    Stall = 1UL << 13,
    /// <summary><c>AI_FLAG_SMART_SWITCHING</c>.</summary>
    SmartSwitching = 1UL << 14,
    /// <summary><c>AI_FLAG_ACE_POKEMON</c>: the last party member is held back until it is the last one left.</summary>
    AcePokemon = 1UL << 15,
    /// <summary><c>AI_FLAG_OMNISCIENT</c>.</summary>
    Omniscient = 1UL << 16,
    /// <summary><c>AI_FLAG_SMART_MON_CHOICES</c>.</summary>
    SmartMonChoices = 1UL << 17,
    /// <summary><c>AI_FLAG_CONSERVATIVE</c>.</summary>
    Conservative = 1UL << 18,
    /// <summary><c>AI_FLAG_SEQUENCE_SWITCHING</c>.</summary>
    SequenceSwitching = 1UL << 19,
    /// <summary><c>AI_FLAG_DOUBLE_ACE_POKEMON</c>: the last two party members are held back.</summary>
    DoubleAcePokemon = 1UL << 20,
    /// <summary><c>AI_FLAG_WEIGH_ABILITY_PREDICTION</c>.</summary>
    WeighAbilityPrediction = 1UL << 21,
    /// <summary><c>AI_FLAG_PREFER_HIGHEST_DAMAGE_MOVE</c>.</summary>
    PreferHighestDamageMove = 1UL << 22,
    /// <summary><c>AI_FLAG_PREDICT_SWITCH</c>.</summary>
    PredictSwitch = 1UL << 23,
    /// <summary><c>AI_FLAG_PREDICT_INCOMING_MON</c>.</summary>
    PredictIncomingMon = 1UL << 24,
    /// <summary><c>AI_FLAG_PP_STALL_PREVENTION</c>.</summary>
    PpStallPrevention = 1UL << 25,
    /// <summary><c>AI_FLAG_PREDICT_MOVE</c>.</summary>
    PredictMove = 1UL << 26,
    /// <summary><c>AI_FLAG_SMART_TERA</c>.</summary>
    SmartTera = 1UL << 27,
    /// <summary><c>AI_FLAG_ASSUME_STAB</c>.</summary>
    AssumeStab = 1UL << 28,
    /// <summary><c>AI_FLAG_ASSUME_STATUS_MOVES</c>.</summary>
    AssumeStatusMoves = 1UL << 29,
    /// <summary><c>AI_FLAG_ATTACKS_PARTNER</c>.</summary>
    AttacksPartner = 1UL << 30,
    /// <summary><c>AI_FLAG_KNOW_OPPONENT_PARTY</c>.</summary>
    KnowOpponentParty = 1UL << 31,
    /// <summary><c>AI_FLAG_RANDOMIZE_SWITCHIN</c>.</summary>
    RandomizeSwitchin = 1UL << 32,
    /// <summary><c>AI_FLAG_RANDOMIZE_PARTY_INDICES</c>.</summary>
    RandomizePartyIndices = 1UL << 33,
    /// <summary><c>AI_FLAG_ABILITY_OMNISCIENCE</c>.</summary>
    AbilityOmniscience = 1UL << 34,
    /// <summary><c>AI_FLAG_ITEM_OMNISCIENCE</c>.</summary>
    ItemOmniscience = 1UL << 35,
    /// <summary><c>AI_FLAG_MOVE_OMNISCIENCE</c>.</summary>
    MoveOmniscience = 1UL << 36,
    /// <summary><c>AI_FLAG_DEEP_PARTNER_THINKING</c>.</summary>
    DeepPartnerThinking = 1UL << 37,
    /// <summary><c>AI_FLAG_DYNAMIC_FUNC</c>: the battle runs <c>AI_DynamicFunc</c> on every move's score.</summary>
    DynamicFunc = 1UL << 60,
    /// <summary><c>AI_FLAG_ROAMING</c>.</summary>
    Roaming = 1UL << 61,
    /// <summary><c>AI_FLAG_SAFARI</c>.</summary>
    Safari = 1UL << 62,
    /// <summary><c>AI_FLAG_FIRST_BATTLE</c>.</summary>
    FirstBattle = 1UL << 63,

    /// <summary><c>AI_FLAG_BASIC_TRAINER</c>.</summary>
    BasicTrainer = CheckBadMove | TryToFaint | CheckViability,
    /// <summary><c>AI_FLAG_SMART_TRAINER</c>.</summary>
    SmartTrainer = BasicTrainer | Omniscient | SmartSwitching | SmartMonChoices | PpStallPrevention | SmartTera | RandomizeSwitchin,
}
