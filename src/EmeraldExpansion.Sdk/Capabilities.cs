using EmeraldExpansion.Sdk.Battles;
using EmeraldExpansion.Sdk.Data;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// The SDK's features as capabilities, each with what it needs from the running build: functions with the prototypes the SDK
/// calls or hooks them with, symbols and struct members. Using a feature checks its requirements first, so a build that lacks
/// one refuses the feature with the exact item before anything is hooked or called; a mod that lists the capability in its
/// <c>requires</c> gets the same check from the host before the game starts. Prototypes are pinned only where the SDK calls the
/// function or reads its arguments; hooks that read no argument need only the function.
/// </summary>
public static class Capabilities
{
    /// <summary>Work at the gameplay-safe field boundary (<see cref="ExpansionGame.RunAtFieldBoundary"/>, <see cref="ExpansionGame.IsFieldIdle"/>).</summary>
    public const string FieldBoundary = "sdk.field-boundary";

    /// <summary>The game's own save on the host's request (<see cref="IGameSaveRequests"/>), which a game server autosaves with.</summary>
    public const string GameSave = "sdk.game-save";

    /// <summary>The moments worth saving at once (<see cref="IGameSaveMoments"/>), which a game server saves at: a battle's end and a badge.</summary>
    public const string GameSaveMoments = "sdk.game-save-moments";

    /// <summary>Link trades started from the overworld (<see cref="IGameLinkTrades"/>), which a game server runs between its players.</summary>
    public const string LinkTrades = "sdk.link-trades";

    /// <summary>Link battles started from the overworld (<see cref="IGameLinkBattles"/>), which a game server runs between its players.</summary>
    public const string LinkBattles = "sdk.link-battles";

    /// <summary>Battle records for a game server (<see cref="GameBattleRecords"/>).</summary>
    public const string BattleRecords = "sdk.battle-records";

    /// <summary>Checked flag and var access through the game's accessors (<see cref="ExpansionGame.Flags"/>, <see cref="ExpansionGame.Vars"/>).</summary>
    public const string Flags = "sdk.flags";

    /// <summary><see cref="GameEvents.NewGame"/>.</summary>
    public const string EventsNewGame = "sdk.events.new-game";

    /// <summary><see cref="GameEvents.ContinueGame"/>.</summary>
    public const string EventsContinue = "sdk.events.continue";

    /// <summary><see cref="GameEvents.SaveLoaded"/> and <see cref="GameEvents.Saving"/>.</summary>
    public const string EventsSave = "sdk.events.save";

    /// <summary><see cref="GameEvents.MapEntered"/>.</summary>
    public const string EventsMap = "sdk.events.map";

    /// <summary><see cref="GameEvents.BattleStarted"/> and <see cref="GameEvents.BattleEnded"/>.</summary>
    public const string EventsBattle = "sdk.events.battle";

    /// <summary><see cref="GameEvents.PokemonFainted"/>.</summary>
    public const string EventsPokemonFainted = "sdk.events.pokemon-fainted";

    /// <summary><see cref="GameEvents.MonCreated"/>.</summary>
    public const string EventsMonCreated = "sdk.events.mon-created";

    /// <summary><see cref="GameEvents.FlagChanged"/> and <see cref="GameEvents.VarChanged"/>.</summary>
    public const string EventsFlags = "sdk.events.flags";

    /// <summary>The live parties (<see cref="ExpansionGame.Party"/>, <see cref="ExpansionGame.EnemyParty"/>).</summary>
    public const string Party = "sdk.party";

    /// <summary>Live world state: save blocks, location, gMain, object events, map header.</summary>
    public const string World = "sdk.world";

    /// <summary>The read-only data tables (species, moves, items, abilities, types, natures, trainers, wild encounters, move effects).</summary>
    public const string Data = "sdk.data";

    /// <summary>Event scripts for mods (<see cref="ExpansionGame.Scripts"/>): the script builder, script functions and running scripts.</summary>
    public const string Scripts = "sdk.scripts";

    /// <summary>Battle scripts and their C# functions for the move effects mods add (<see cref="ExpansionGame.BattleScripts"/>).</summary>
    public const string BattleScripts = "sdk.battle-scripts";

    /// <summary>The game's link workflows (<see cref="ExpansionLink.TradeCompleted"/>, <see cref="ExpansionLink.BattleEnded"/>, <see cref="ExpansionLink.LinkError"/>).</summary>
    public const string Link = "sdk.link";

    /// <summary>Refusing Poké Ball throws for one battle with a custom message (<see cref="ExpansionGame.Catching"/>).</summary>
    public const string Catching = "sdk.catching";

    /// <summary>Asking questions during the new game's intro (<see cref="ExpansionGame.NewGameIntro"/>).</summary>
    public const string NewGameIntro = "sdk.new-game-intro";

    /// <summary>Full-screen game over sequence replacing the game's whiteout (<see cref="ExpansionGame.GameOver"/>).</summary>
    public const string GameOver = "sdk.game-over";

    /// <summary>
    /// The map members of build 37 and later: one 32-bit <c>MapId</c> in <c>WarpData</c>, <c>ObjectEvent</c> and
    /// <c>WildPokemonHeader</c>. The SDK reads maps through this or <see cref="MapGroupNum"/>, whichever the build has.
    /// </summary>
    public const string MapIds = "sdk.map-ids";

    /// <summary>The map members of builds before 37: a group and a number in each of those structs.</summary>
    public const string MapGroupNum = "sdk.map-group-num";

    private const string AnyMapMembers = MapIds + "|" + MapGroupNum;

    /// <summary>
    /// Groups of capabilities that tell builds apart rather than name SDK features: every build has exactly one capability of
    /// each group (a mod that adds maps requires <see cref="MapIds"/>, so build 37 or later). Every other capability holds on
    /// every build the SDK carries.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<string>> BuildVariants { get; } = [[MapIds, MapGroupNum]];

    /// <summary>Every capability of this SDK version, with its built-in requirements.</summary>
    public static IReadOnlyList<CapabilityDeclaration> All { get; } =
    [
        new(FieldBoundary, "the gameplay-safe field boundary", Requirements.Create(
            functions: ["Overworld_SendKeysToLinkIsRunning", "ScriptContext_IsEnabled()->u8", "ArePlayerFieldControlsLocked()->u8", "CB2_Overworld"],
            symbols: ["gMain", "CB2_Overworld"],
            fields: ["Main.callback2", "Main.inBattle"])),
        new(GameSave, "the game's own save on request", Requirements.Create(
            functions: ["SaveMapView", "HandleSavingData(u8)->u8", "IsOverworldLinkActive()->u32", "InUnionRoom()->u32",
                "GetSafariZoneFlag()->u32", "InBattlePike()->u8", "CurrentBattlePyramidLocation()->u8", "InMultiPartnerRoom()->u8"],
            symbols: ["gDifferentSaveFile", "gDamagedSaveSectors", "gSaveFileStatus"],
            capabilities: [FieldBoundary])),
        new(GameSaveMoments, "the moments worth saving at once", Requirements.Create(
            symbols: ["gSpecialVar_Result"],
            constants: ["NUM_BADGES"],
            capabilities: [EventsBattle, EventsFlags])),
        new(LinkTrades, "link trades started from the overworld", Requirements.Create(
            functions: ["LockPlayerFieldControls", "UnlockPlayerFieldControls", "OpenLinkTimed", "ResetLinkPlayerCount", "ResetLinkPlayers",
                "GetLinkPlayerCount_2()->u8", "IsLinkMaster()->u8", "CheckShouldAdvanceLinkState", "IsLinkPlayerDataExchangeComplete()->u8",
                "GetMultiplayerId()->u8", "SaveLinkPlayers(u8)->void", "FadeScreen(u8,s8)->void", "ClearLinkCallback_2", "m4aMPlayAllStop",
                "SetCloseLinkCallback", "CloseLink", "SetMainCallback1(ptr)->void", "SetMainCallback2(ptr)->void", "CB2_StartCreateTradeMenu",
                "CB2_ReturnToFieldFromMultiplayer", "StopMapMusic", "ResetAllMultiplayerState", "ScriptContext_Init",
                "CB2_ReturnToFieldFadeFromBlack", "SetContinueGameWarpStatusToDynamicWarp", "CB2_LinkError", "CB1_Overworld",
                "Overworld_ResetMapMusic", "Overworld_PlaySpecialMapMusic"],
            symbols: ["gLinkType", "gReceivedRemoteLinkPlayers", "gLocalLinkPlayerId", "gFieldLinkPlayerCount", "gSelectedTradeMonPositions",
                "gPaletteFade", "CB1_Overworld", "CB2_StartCreateTradeMenu"],
            capabilities: [FieldBoundary, Link])),
        new(LinkBattles, "link battles started from the overworld", Requirements.Create(
            functions: ["LockPlayerFieldControls", "UnlockPlayerFieldControls", "OpenLinkTimed", "ResetLinkPlayerCount", "ResetLinkPlayers",
                "GetLinkPlayerCount_2()->u8", "IsLinkMaster()->u8", "CheckShouldAdvanceLinkState", "IsLinkPlayerDataExchangeComplete()->u8",
                "GetMultiplayerId()->u8", "SaveLinkPlayers(u8)->void", "FadeScreen(u8,s8)->void", "CloseLink", "SetMainCallback1(ptr)->void",
                "CB2_ReturnToFieldFromMultiplayer", "StopMapMusic", "ResetAllMultiplayerState", "ScriptContext_Init",
                "CB2_ReturnToFieldFadeFromBlack", "SetContinueGameWarpStatusToDynamicWarp", "CB2_LinkError", "CB1_Overworld",
                "Overworld_ResetMapMusic", "Overworld_PlaySpecialMapMusic",
                "TrainerCard_GenerateCardForLinkPlayer(ptr)->void", "SendBlockRequest(u8)->u8", "GetBlockReceivedStatus()->u8",
                "GetSavedLinkPlayerCountAsBitFlags()->u8", "GetLinkPlayerCount()->u8", "CopyTrainerCardData(ptr,ptr,u8)->void",
                "ResetBlockReceivedFlags", "SavePlayerParty", "LoadPlayerParty", "LoadPlayerBag", "HealPokemon(ptr)->void",
                "SetLocalLinkPlayerId(u8)->void", "CreateTask(ptr,u8)->u8", "DestroyTask(u8)->void", "Task_StartWiredCableClubBattle",
                "CB2_InitBattle", "CB2_ReturnFromCableClubBattle", "HandleTurnActionSelectionState",
                "PlayerHandleChooseAction(u8)->void", "PlayerHandleChooseMove(u8)->void", "PlayerHandleChooseItem(u8)->void",
                "PlayerHandleChoosePokemon(u8)->void", "PlayerHandleYesNoBox(u8)->void",
                "PlayerHandleLinkStandbyMsg(u8)->void", "BtlController_Complete(u8)->void",
                "FindTaskIdByFunc(ptr)->u8", "Task_HandleChooseMonInput", "Task_ClosePartyMenu",
                "SetSuppressLinkErrorMessage(u8)->void", "ResetPaletteFadeControl",
                "BeginNormalPaletteFade(u32,s8,u8,u8,u32)->u32", "SetMainCallback2(ptr)->void",
                "BattleMainCB2", "CB2_QuitRecordedBattle"],
            symbols: ["gLinkType", "gReceivedRemoteLinkPlayers", "gLocalLinkPlayerId", "gFieldLinkPlayerCount", "CB1_Overworld",
                "gBlockSendBuffer", "gBlockRecvBuffer", "gTrainerCards", "gLinkPlayers", "gSpecialVar_0x8004", "gPaletteFade",
                "gBattleOutcome", "gBattleResources", "gBattleTypeFlags", "gBattlersCount",
                "gMultiUsePlayerCursor", "gBattlerPositions", "gTasks",
                "Task_StartWiredCableClubBattle", "Task_HandleChooseMonInput", "Task_ClosePartyMenu",
                "BattleMainCB2", "CB2_QuitRecordedBattle", "gMain"],
            fields: ["Main.newKeys"],
            capabilities: [FieldBoundary, Party])),
        new(Flags, "checked flags and vars", Requirements.Create(
            // A registry-capable build takes 32-bit flag ids and keeps 32-bit vars; the SDK calls either form
            functions: ["FlagGet(u16)->u8|(u32)->u8", "FlagSet(u16)->u8|(u32)->u8", "FlagClear(u16)->u8|(u32)->u8",
                "VarGet(u16)->u16|(u16)->u32", "VarSet(u16,u16)->u8|(u16,u32)->u8"],
            symbols: ["gSaveBlock1Ptr"],
            fields: ["SaveBlock1.flags", "SaveBlock1.vars"],
            constants: ["VARS_START"])),
        new(EventsNewGame, "the NewGame event", Requirements.Create(functions: ["NewGameInitData"])),
        new(EventsContinue, "the ContinueGame event", Requirements.Create(functions: ["CB2_ContinueSavedGame"])),
        new(EventsSave, "the SaveLoaded and Saving events", Requirements.Create(functions: ["CopyPartyAndObjectsFromSave", "CopyPartyAndObjectsToSave"])),
        new(MapIds, "32-bit map identities (build 37 and later)", Requirements.Create(
            fields: ["WarpData.mapId:u32", "ObjectEvent.mapId:u32", "WildPokemonHeader.mapId:u32"])),
        new(MapGroupNum, "map groups and numbers (builds before 37)", Requirements.Create(
            fields: ["WarpData.mapGroup", "WarpData.mapNum", "ObjectEvent.mapGroup", "ObjectEvent.mapNum", "WildPokemonHeader.mapGroup", "WildPokemonHeader.mapNum"])),
        new(EventsMap, "the MapEntered event", Requirements.Create(
            functions: ["RunOnTransitionMapScript"],
            symbols: ["gSaveBlock1Ptr"],
            fields: ["SaveBlock1.location:struct:WarpData"],
            capabilities: [AnyMapMembers])),
        new(EventsBattle, "the BattleStarted and BattleEnded events", Requirements.Create(
            functions: ["CB2_InitBattleInternal", "ReturnFromBattleToOverworld"],
            symbols: ["gMain", "gBattleTypeFlags", "gMapHeader"],
            fields: ["Main.inBattle", "MapHeader.regionMapSectionId"],
            constants: ["BATTLE_TYPE_LINK", "BATTLE_TYPE_TRAINER"])),
        new(BattleRecords, "battle records for a game server", Requirements.Create(
            // A link battle's parent is decided at the first turn boundary by IsLinkMaster, whose link state is already
            // known then, or by the layout's BATTLE_TYPE_IS_MASTER flag when it has one (battle init sets that flag after
            // BattleStarted); IsLinkMaster is required so no build silently drops link battles
            functions: ["CB2_InitBattleInternal", "ReturnFromBattleToOverworld", "SetActionsAndBattlersTurnOrder",
                "HandleEndTurn_FinishBattle", "GetBattlerTrainer(u8)->u8", "IsLinkMaster()->u8"],
            symbols: ["gBattleTurnCounter", "gBattleWeather", "gChosenActionByBattler", "gChosenMoveByBattler", "gBattlerByTurnOrder",
                "gBattleStruct", "gBattleMons", "gBattlersCount", "gBattlerPartyIndexes", "gBattleOutcome", "gTrainerBattleParameter",
                "gPartnerTrainerId", "gMapHeader", "gBattleTypeFlags", "gMain"],
            fields: ["Main.inBattle", "MapHeader.regionMapSectionId",
                "BattleStruct.moveTarget", "BattleStruct.monToSwitchIntoId", "BattleStruct.chosenMovePositions",
                "BattlePokemon.species", "BattlePokemon.level", "BattlePokemon.ability", "BattlePokemon.hp",
                "BattlePokemon.maxHP", "BattlePokemon.status1", "BattlePokemon.statStages",
                "_TrainerBattleParameter.opponentA", "_TrainerBattleParameter.opponentB"],
            constants: ["B_ACTION_USE_MOVE", "BATTLE_TYPE_LINK", "BATTLE_TYPE_TRAINER", "BATTLE_TYPE_INGAME_PARTNER",
                "B_TRAINER_PARTNER", "B_TRAINER_OPPONENT_B"],
            capabilities: [EventsBattle, Party, Data, Link])),
        new(EventsPokemonFainted, "the PokemonFainted event", Requirements.Create(
            functions: ["BattleMainCB2"],
            capabilities: [Party, EventsBattle])),
        new(EventsMonCreated, "the MonCreated event", Requirements.Create(
            // The event reads the box mon, species, level and personality arguments
            functions: ["CreateBoxMon(ptr,u16,u8,u32,struct:8)->void|(ptr,u32,u8,u32,struct:8)->void"])),
        new(EventsFlags, "the FlagChanged and VarChanged events", Requirements.Create(
            functions: ["FlagSet(u16)->u8|(u32)->u8", "FlagClear(u16)->u8|(u32)->u8", "FlagToggle(u16)->u8|(u32)->u8", "VarSet(u16,u16)->u8|(u16,u32)->u8"],
            capabilities: [Flags])),
        new(Party, "the live parties", Requirements.Create(
            symbols: ["gParties", "gPartiesCount"],
            // gParties[B_TRAINER_PLAYER] and gParties[B_TRAINER_OPPONENT_A]
            constants: ["B_TRAINER_PLAYER", "B_TRAINER_OPPONENT_A"],
            // What the state layout's Pokémon codec reads; Party also checks that the codec's offsets are these members'
            fields: ["Pokemon.box:struct:BoxPokemon", "Pokemon.status:u32", "Pokemon.level:u8", "Pokemon.mail:u8", "Pokemon.hp:u16", "Pokemon.maxHP:u16",
                "Pokemon.attack:u16", "Pokemon.defense:u16", "Pokemon.speed:u16", "Pokemon.spAttack:u16", "Pokemon.spDefense:u16",
                "BoxPokemon.personality:u32", "BoxPokemon.otId:u32", "BoxPokemon.nickname:u8[]", "BoxPokemon.otName:u8[]", "BoxPokemon.checksum:u16",
                "BoxPokemon.isBadEgg:u8", "BoxPokemon.hasSpecies:u8", "BoxPokemon.isEgg:u8", "BoxPokemon.hiddenNatureModifier:u32", "BoxPokemon.shinyModifier:u8",
                "BoxPokemon.secure"])),
        new(World, "live world state", Requirements.Create(
            symbols: ["gSaveBlock1Ptr", "gSaveBlock2Ptr", "gPokemonStoragePtr", "gSaveBlock3Ptr", "gMain", "gObjectEvents", "gPlayerAvatar", "gMapHeader"],
            fields: ["SaveBlock1.pos", "SaveBlock1.location", "Coords16.x", "Coords16.y",
                "Main.callback1", "Main.callback2", "Main.inBattle",
                "ObjectEvent.active", "ObjectEvent.localId", "ObjectEvent.graphicsId", "ObjectEvent.movementType",
                "ObjectEvent.currentCoords", "ObjectEvent.currentElevation", "ObjectEvent.facingDirection", "ObjectEvent.invisible", "ObjectEvent.isPlayer",
                "ObjectEvent.frozen", "ObjectEvent.spriteId", "PlayerAvatar.objectEventId",
                "MapHeader.mapType", "MapHeader.mapLayoutId", "MapHeader.music", "MapHeader.regionMapSectionId", "MapHeader.weather", "MapHeader.floorNumber",
                "MapHeader.battleType", "MapHeader.allowCycling", "MapHeader.allowEscaping", "MapHeader.allowRunning", "MapHeader.showMapName", "MapHeader.cave"],
            constants: ["MAP_OFFSET", "OBJ_EVENT_ID_FOLLOWER"],
            capabilities: [AnyMapMembers])),
        new(Data, "the read-only data tables", Requirements.Create(
            symbols: ["gSpeciesInfo", "gMovesInfo", "gItemsInfo", "gAbilitiesInfo", "gTypesInfo", "gNaturesInfo", "gTrainers", "gWildMonHeaders", "gBattleMoveEffects", "gTypeEffectivenessTable"],
            // The members the typed entries (SpeciesInfo, MoveInfo, TrainerInfo...) read; the views' other members are checked one by one when read
            fields: ["SpeciesInfo.baseHP", "SpeciesInfo.baseAttack", "SpeciesInfo.baseDefense", "SpeciesInfo.baseSpeed", "SpeciesInfo.baseSpAttack", "SpeciesInfo.baseSpDefense",
                "SpeciesInfo.types", "SpeciesInfo.abilities", "SpeciesInfo.catchRate", "SpeciesInfo.expYield", "SpeciesInfo.genderRatio", "SpeciesInfo.eggCycles",
                "SpeciesInfo.friendship", "SpeciesInfo.growthRate", "SpeciesInfo.natDexNum", "SpeciesInfo.cryId", "SpeciesInfo.height", "SpeciesInfo.weight",
                "SpeciesInfo.speciesName", "SpeciesInfo.levelUpLearnset", "SpeciesInfo.evolutions",
                "LevelUpMove.move", "LevelUpMove.level", "Evolution.method", "Evolution.param", "Evolution.targetSpecies", "Evolution.params",
                "EvolutionParam.condition", "EvolutionParam.arg1", "EvolutionParam.arg2", "EvolutionParam.arg3",
                "MoveInfo.name", "MoveInfo.effect", "MoveInfo.type", "MoveInfo.category", "MoveInfo.power", "MoveInfo.accuracy", "MoveInfo.target", "MoveInfo.pp",
                "MoveInfo.priority", "MoveInfo.strikeCount", "MoveInfo.criticalHitStage", "MoveInfo.makesContact", "MoveInfo.numAdditionalEffects",
                "BattleMoveEffect.battleScript", "BattleMoveEffect.battleTvScore", "BattleMoveEffect.battleFactoryStyle", "BattleMoveEffect.encourageEncore",
                "BattleMoveEffect.twoTurnEffect", "BattleMoveEffect.semiInvulnerableEffect", "BattleMoveEffect.usesProtectCounter",
                "ItemInfo.name", "ItemInfo.price", "ItemInfo.holdEffect", "ItemInfo.holdEffectParam", "ItemInfo.pocket", "ItemInfo.importance",
                "ItemInfo.notConsumed", "ItemInfo.type", "ItemInfo.battleUsage", "ItemInfo.secondaryId", "ItemInfo.flingPower",
                "AbilityInfo.name", "AbilityInfo.aiRating", "AbilityInfo.cantBeCopied", "AbilityInfo.cantBeSwapped", "AbilityInfo.cantBeTraced",
                "AbilityInfo.cantBeSuppressed", "AbilityInfo.cantBeOverwritten", "AbilityInfo.breakable", "AbilityInfo.failsOnImposter",
                "NatureInfo.name", "NatureInfo.statUp", "NatureInfo.statDown",
                "TypeInfo.name", "TypeInfo.zMove", "TypeInfo.maxMove", "TypeInfo.damageCategory", "TypeInfo.isSpecialCaseType", "TypeInfo.isHiddenPowerType",
                "Trainer.trainerName", "Trainer.trainerClass", "Trainer.trainerPic", "Trainer.gender", "Trainer.battleType", "Trainer.aiFlags", "Trainer.items",
                "Trainer.partySize", "Trainer.poolSize", "Trainer.party",
                "TrainerMon.species", "TrainerMon.lvl", "TrainerMon.heldItem", "TrainerMon.ability", "TrainerMon.moves", "TrainerMon.nature", "TrainerMon.gender",
                "TrainerMon.isShiny", "TrainerMon.ball", "TrainerMon.friendship", "TrainerMon.teraType", "TrainerMon.iv", "TrainerMon.ev", "TrainerMon.nickname",
                "WildPokemonHeader.encounterTypes",
                "WildEncounterTypes.landMonsInfo", "WildEncounterTypes.waterMonsInfo", "WildEncounterTypes.rockSmashMonsInfo", "WildEncounterTypes.fishingMonsInfo",
                "WildEncounterTypes.hiddenMonsInfo", "WildPokemonInfo.encounterRate", "WildPokemonInfo.wildPokemon",
                "WildPokemon.species", "WildPokemon.minLevel", "WildPokemon.maxLevel"],
            constants: ["SPECIES_EGG", "NUM_SPECIES", "NUM_ABILITY_SLOTS", "MOVES_COUNT_ALL", "CONDITIONS_END", "DIFFICULTY_COUNT", "ADMG_KANTO_TRAINER_FIRST",
                "ADMG_KANTO_TRAINER_LAST", "MAX_TRAINER_ITEMS", "MAX_MON_MOVES", "MAP_GROUPS_COUNT", "NUM_LAND_MONS_ENCOUNTER_SLOTS", "NUM_WATER_MONS_ENCOUNTER_SLOTS",
                "NUM_ROCK_SMASH_MONS_ENCOUNTER_SLOTS", "NUM_FISHING_MONS_ENCOUNTER_SLOTS", "NUM_HIDDEN_MONS_ENCOUNTER_SLOTS"],
            capabilities: [AnyMapMembers])),
        new(Scripts, "event scripts for mods", Requirements.Create(
            // Scripts start as the game's own do; script functions read the context callnative passes and set its result members
            functions: ["ScriptContext_SetupScript(ptr)->void", "ScrCmd_callnative"],
            fields: ["ScriptContext.scriptPtr", "ScriptContext.comparisonResult:u8", "ScriptContext.waitAfterCallNative", "ScriptContext.data"],
            capabilities: [FieldBoundary, Flags])),
        new(BattleScripts, "battle scripts for mods", Requirements.Create(
            // A battle script function moves the battle script cursor past its callnative and reads the battlers and the move
            symbols: ["gBattlescriptCurrInstr", "gBattlerAttacker", "gBattlerTarget", "gCurrentMove", "BattleScript_MoveEnd"],
            fields: ["BattleMoveEffect.battleScript", "BattleMoveEffect.twoTurnEffect", "BattleMoveEffect.semiInvulnerableEffect"])),
        new(Link, "the link trade, link battle and link error events", Requirements.Create(
            // TradeCompleted reads TradeMons' two slot arguments and the parties around it; the others read globals only
            functions: ["TradeMons", "CB2_UpdateLinkTrade", "CB2_ReturnFromCableClubBattle", "CB2_LinkError"],
            symbols: ["gMain", "CB2_UpdateLinkTrade", "gSelectedTradeMonPositions", "gBattleOutcome", "gSpecialVar_0x8004", "gWirelessCommType"],
            fields: ["Main.callback2"],
            capabilities: [Party])),
        new(Catching, "refusing catches in a battle", Requirements.Create(
            // The WE_FLAG_NO_CATCHING binding's own requirements are checked by GameConfig.Configure when Catching binds it, as
            // for every feature that selects a config option, so they aren't repeated here
            functions: ["CannotUseItemsInBattle(u32,ptr)->u32", "StringExpandPlaceholders(ptr,ptr)->ptr"],
            symbols: ["gStringVar4", "sText_CantThrowPokeBall_Disabled"],
            capabilities: [Flags, EventsBattle, EventsSave, EventsContinue])),
        new(NewGameIntro, "questions in the new game's intro", Requirements.Create(
            functions: ["Task_NewGameBirchSpeech_WaitForSpriteFadeInAndTextPrinter(u8)->void",
                "RunTextPrintersAndIsPrinter0Active()->u16", "FillWindowPixelBuffer(u32,u8)->void",
                "StringExpandPlaceholders(ptr,ptr)->ptr", "AddTextPrinterForMessage(u8)->void",
                "CreateYesNoMenuParameterized(u8,u8,u16,u16,u8,u8)->void",
                "Menu_MoveCursorNoWrapAround(s8)->u8", "Menu_ProcessInputNoWrapClearOnChoose()->s8"],
            symbols: ["gTasks", "gStringVar4"],
            fields: ["Task.data"])),
        new(GameOver, "the game over screen", Requirements.Create(
            functions: ["CB2_WhiteOut",
                "SetMainCallback1(ptr)->void", "SetMainCallback2(ptr)->void",
                "SetVBlankCallback(ptr)->void", "SetHBlankCallback(ptr)->void",
                "StopMapMusic", "SetGpuReg(u8,u16)->void", "EnableInterrupts(u16)->void",
                "ScanlineEffect_Stop", "ResetTasks", "RunTasks",
                "ResetSpriteData", "FreeAllSpritePalettes", "ResetOamRange(u32,u32)->void",
                "LoadOam", "AnimateSprites", "BuildOamBuffer",
                "ResetPaletteFade", "FillPalette(u32,u32,u32)->void",
                "TransferPlttBuffer", "UpdatePaletteFade()->u32",
                "FreeAllWindowBuffers", "ResetBgsAndClearDma3BusyFlags(u32)->void",
                "ClearScheduledBgCopiesToVram", "DoScheduledBgTilemapCopiesToVram",
                "DeactivateAllTextPrinters", "InitBgsFromTemplates(u32,ptr,u8)->void",
                "SetBgAttribute(u32,u32,u8)->void", "LoadBgTiles(u32,ptr,u16,u16)->u16",
                "CopyBgTilemapBufferToVram(u32)->void", "ShowBg(u32)->void", "HideBg(u32)->void",
                "InitStandardTextBoxWindows", "LoadMessageBoxAndFrameGfx(u8,u8)->void",
                "ClearDialogWindowAndFrameToTransparent(u8,u8)->void",
                "FillWindowPixelBuffer(u32,u8)->void", "StringExpandPlaceholders(ptr,ptr)->ptr",
                "AddTextPrinterForMessage(u8)->void", "RunTextPrintersAndIsPrinter0Active()->u16",
                "AddWindow(ptr)->u32", "RemoveWindow(u32)->void",
                "PutWindowTilemap(u32)->void", "CopyWindowToVram(u32,u32)->void",
                "AddTextPrinterParameterized3(u8,u8,u8,u8,ptr,s8,ptr)->void",
                "Menu_LoadStdPalAt(u16)->void"],
            symbols: ["gMain", "gStringVar4", "gWindows", "CB2_WhiteOut"],
            fields: ["Main.newKeys", "Window.tileData",
                "WindowTemplate.bg", "WindowTemplate.tilemapLeft", "WindowTemplate.tilemapTop",
                "WindowTemplate.width", "WindowTemplate.height",
                "WindowTemplate.paletteNum", "WindowTemplate.baseBlock"],
            capabilities: [FieldBoundary, EventsSave, EventsContinue])),
    ];

    /// <summary>The capabilities and the views' field API types, as the SDK registers them with the host.</summary>
    public static CapabilitySet Registration { get; } = new(ExpansionSdk.ModGameId, ExpansionSdk.ModId, All, ViewFields.ApiTypes);
}
