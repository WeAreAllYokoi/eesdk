namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>
/// The specials whose <c>special</c> and <c>specialvar</c> macros add a <c>waitstate</c> (<c>def_special ..., waitstate=1</c> in the
/// build's data/specials.inc). They are assembler constants, not C ones, so the descriptor cannot carry them; the script fixture
/// (tools/sdk-scripts/script-natives-fixture.s) checks this list against the build's assembler.
/// </summary>
internal static class SpecialWaitStates
{
    public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal)
    {
        "ADMG_UseMirror", "AccessHallOfFamePC", "Bag_ChooseBerry", "BattlePyramidChooseMonHeldItems", "BattleSetup_StartLatiBattle",
        "BattleSetup_StartLegendaryBattle", "BattleSetup_StartRematchBattle", "BedroomPC", "CableCar", "ChangePokemonNickname",
        "ChooseItemsToTossFromPyramidBag", "ChooseMonForMoveRelearner", "ChooseMonForMoveTutor",
        "ChooseMonForWirelessMinigame", "ChoosePartyForBattle", "ChoosePartyForBattleFrontier", "ChoosePartyMon", "ChooseSendDaycareMon", "ChooseStarter",
        "CloseBattlePikeCurtain", "ColosseumPlayerSpotTriggered", "DoBerryBlending", "DoCableClubWarp", "DoContestHallWarp",
        "DoDeoxysRockInteraction", "DoFallWarp", "DoInGameTradeScene", "DoMirageTowerCeilingCrumble", "DoSealedChamberShakingEffect_Long",
        "DoSealedChamberShakingEffect_Short", "DoSpecialTrainerBattle", "DoTrainerApproach", "DoWaldaNamingScreen",
        "DoWateringBerryTreeAnim", "EggHatch", "EnterNewlyCreatedSecretBase", "FadeOutOrbEffect", "FieldShowRegionMap", "GameClear",
        "LinkContestWaitForConnection", "LinkRetireStatusWithBattleTowerPartner", "LookThroughPorthole", "MoveElevator",
        "OpenPokeblockCaseForContestLady", "OpenPokeblockCaseOnFeeder", "OpenPokenavForTutorial", "PetalburgGymSlideOpenRoomDoors",
        "PlayRoulette", "PlayerEnteredTradeSeat", "PlayerPC", "QuizLadyGetPlayerAnswer", "QuizLadySetCustomQuestion",
        "QuizLadyShowQuizQuestion", "RecordMixingPlayerSpotTriggered", "ReturnFromLinkRoom", "SaveForBattleTowerLink", "SaveGame",
        "ScriptMenu_CreateLilycoveSSTidalMultichoice", "ScriptMenu_CreatePCMultichoice", "ScriptMenu_CreateStartMenuForPokenavTutorial",
        "Script_DoRayquazaScene", "Script_FadeOutMapMusic", "Script_FavorLadyOpenBagMenu", "Script_QuizLadyOpenBagMenu",
        "Script_ShowLinkTrainerCard", "SetCB2WhiteOut", "ShowBerryCrushRankings", "ShowDaycareLevelMenu", "ShowDodrioBerryPickingRecords",
        "ShowPokemonJumpRecords", "ShowPokemonStorageSystemPC", "ShowScrollableMultichoice", "ShowTrainerHillRecords",
        "ShowWirelessCommunicationScreen", "Special_ShowDiploma", "Special_ViewWallClock", "StartMirageTowerDisintegration",
        "StartMirageTowerFossilFallAndSink", "StartMirageTowerShake", "StartPlayerDescendMirageTower", "StartRegiBattle", "StartWallClock",
        "StartWallyTutorialBattle", "StorytellerStoryListMenu", "TeachMoveRelearnerMove", "TraderMenuGetDecoration",
        "TraderShowDecorationMenu", "TryBattleLinkup", "TryBecomeLinkLeader", "TryBerryBlenderLinkup", "TryContestEModeLinkup",
        "TryContestGModeLinkup", "TryFieldPoisonWhiteOut", "TryJoinLinkGroup", "TryRecordMixLinkup", "TryTradeLinkup",
        "ValidateMixingGameLanguage", "WaitWeather"
    };
}
