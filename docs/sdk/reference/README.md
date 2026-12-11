# API reference

Every public type and member of the Emerald Expansion SDK, `src/EmeraldExpansion.Sdk`, with one page per source file.
The pages follow the source tree, so a type is on the page of the file that declares it. A member of `ExpansionGame`
that gets a service is on the service's page.

Each type has a `##` heading, and each member a `###` heading under it. An entry holds, in this order, the parts that
apply to it:

1. the declaration, as the compiler shows it;
2. a summary, then what you need to know to use it;
3. a table of its parameters;
4. **Returns:** what it gives back;
5. **When it fires:** for an event, when the game raises it;
6. *Read-only.*, or how an `init` property is set;
7. **Default:** the value of an optional parameter or property you don't set;
8. **Warnings.** what it throws, and what can go wrong;
9. **Example:** code that uses it.

Parts that don't apply are left out. An enum's values are a table, with the numbers the compiler gives them.

Members the compiler writes for a record, such as `Equals`, `GetHashCode`, `ToString`, `Deconstruct` and the copy
constructor, aren't listed. A record's positional properties are.

The pages under `Data/` describe views of the game's structs. `tools/sdk-docs` writes them from the generated source,
so don't edit them by hand: run its `generate` command.

<!-- file list: written by tools/sdk-docs -->

### Assets/

- [AssetReplacement.cs](Assets/AssetReplacement.md)
- [GameAssets.cs](Assets/GameAssets.md)
- [GraphicsRows.cs](Assets/GraphicsRows.md)
- RlFast.cs: no public API

### Audio/

- [GameAudio.cs](Audio/GameAudio.md)
- [GameSounds.cs](Audio/GameSounds.md)

### Battles/

- [BattleRecords.cs](Battles/BattleRecords.md)
- ShowdownLog.cs: no public API

### Behaviours/

- [BattlerState.cs](Behaviours/BattlerState.md)
- [BehaviourDispatch.cs](Behaviours/BehaviourDispatch.md)
- [GameBehaviours.cs](Behaviours/GameBehaviours.md)

### Content/

- [AiFlag.cs](Content/AiFlag.md)
- [ExpansionContent.cs](Content/ExpansionContent.md)
- [ItemRows.cs](Content/ItemRows.md)
- [Learnsets.cs](Content/Learnsets.md)
- [MoveRows.cs](Content/MoveRows.md)
- [TrainerAi.cs](Content/TrainerAi.md)
- [TrainerRows.cs](Content/TrainerRows.md)
- [TrainerScaling.cs](Content/TrainerScaling.md)
- [TrainerTeams.cs](Content/TrainerTeams.md)

### Data/

- [ADMG_AddedHealLocationView.g.cs](Data/ADMG_AddedHealLocationView.md)
- [ADMG_AddedMapSectionView.g.cs](Data/ADMG_AddedMapSectionView.md)
- [ADMG_ApricornTreeView.g.cs](Data/ADMG_ApricornTreeView.md)
- [ADMG_ApricornTreesPickedView.g.cs](Data/ADMG_ApricornTreesPickedView.md)
- [ADMG_DexNavSearchLevelView.g.cs](Data/ADMG_DexNavSearchLevelView.md)
- [ADMG_DexNavSearchSnapshotView.g.cs](Data/ADMG_DexNavSearchSnapshotView.md)
- [ADMG_DexNavSelectionView.g.cs](Data/ADMG_DexNavSelectionView.md)
- [ADMG_ItemSeenByteView.g.cs](Data/ADMG_ItemSeenByteView.md)
- [ADMG_ManualEncounterResultView.g.cs](Data/ADMG_ManualEncounterResultView.md)
- [ADMG_NPCFollowerView.g.cs](Data/ADMG_NPCFollowerView.md)
- [ADMG_OutbreakRequestView.g.cs](Data/ADMG_OutbreakRequestView.md)
- [ADMG_RegistryCountsView.g.cs](Data/ADMG_RegistryCountsView.md)
- [ADMG_VsSeekerProbeRowView.g.cs](Data/ADMG_VsSeekerProbeRowView.md)
- [AbilityInfoView.g.cs](Data/AbilityInfoView.md)
- [AdditionalEffectView.g.cs](Data/AdditionalEffectView.md)
- [AiBattleDataView.g.cs](Data/AiBattleDataView.md)
- [AiLogicDataView.g.cs](Data/AiLogicDataView.md)
- [AiThinkingStructView.g.cs](Data/AiThinkingStructView.md)
- [ApprenticeMonView.g.cs](Data/ApprenticeMonView.md)
- [ApprenticeQuestionView.g.cs](Data/ApprenticeQuestionView.md)
- [ApprenticeView.g.cs](Data/ApprenticeView.md)
- [BagView.g.cs](Data/BagView.md)
- [BattleCalcValuesView.g.cs](Data/BattleCalcValuesView.md)
- [BattleDomeTrainerView.g.cs](Data/BattleDomeTrainerView.md)
- [BattleEnvironmentView.g.cs](Data/BattleEnvironmentView.md)
- [BattleFrontierView.g.cs](Data/BattleFrontierView.md)
- [BattleGimmickDataView.g.cs](Data/BattleGimmickDataView.md)
- [BattleMoveEffectView.g.cs](Data/BattleMoveEffectView.md)
- [BattlePokemonView.g.cs](Data/BattlePokemonView.md)
- [BattleScriptingView.g.cs](Data/BattleScriptingView.md)
- [BattleSpriteDataView.g.cs](Data/BattleSpriteDataView.md)
- [BattleSpriteInfoView.g.cs](Data/BattleSpriteInfoView.md)
- [BattleStructView.g.cs](Data/BattleStructView.md)
- [BattleTowerEReaderTrainerView.g.cs](Data/BattleTowerEReaderTrainerView.md)
- [BattleTowerInterviewView.g.cs](Data/BattleTowerInterviewView.md)
- [BattleTowerPokemonView.g.cs](Data/BattleTowerPokemonView.md)
- [BehaviorOWEView.g.cs](Data/BehaviorOWEView.md)
- [BerryCrushView.g.cs](Data/BerryCrushView.md)
- [BerryPickingResultsView.g.cs](Data/BerryPickingResultsView.md)
- [BerryTreeView.g.cs](Data/BerryTreeView.md)
- [BgEventView.g.cs](Data/BgEventView.md)
- [BoxPokemonView.g.cs](Data/BoxPokemonView.md)
- [CharacterLookView.g.cs](Data/CharacterLookView.md)
- [CompressedSpriteSheetView.g.cs](Data/CompressedSpriteSheetView.md)
- [ContestEffectView.g.cs](Data/ContestEffectView.md)
- [ContestWinnerView.g.cs](Data/ContestWinnerView.md)
- [CoordEventView.g.cs](Data/CoordEventView.md)
- [Coords16View.g.cs](Data/Coords16View.md)
- [DamageContextView.g.cs](Data/DamageContextView.md)
- [DateTimeView.g.cs](Data/DateTimeView.md)
- [DayCareView.g.cs](Data/DayCareView.md)
- [DaycareMailView.g.cs](Data/DaycareMailView.md)
- [DaycareMonView.g.cs](Data/DaycareMonView.md)
- [DewfordTrendView.g.cs](Data/DewfordTrendView.md)
- [DomeMonDataView.g.cs](Data/DomeMonDataView.md)
- [DynamaxDataView.g.cs](Data/DynamaxDataView.md)
- [EmeraldBattleTowerRecordView.g.cs](Data/EmeraldBattleTowerRecordView.md)
- [EnigmaBerryInfoView.g.cs](Data/EnigmaBerryInfoView.md)
- [EnigmaBerryView.g.cs](Data/EnigmaBerryView.md)
- [EventStatesView.g.cs](Data/EventStatesView.md)
- [EvolutionParamView.g.cs](Data/EvolutionParamView.md)
- [EvolutionView.g.cs](Data/EvolutionView.md)
- [ExternalEventDataView.g.cs](Data/ExternalEventDataView.md)
- [ExternalEventFlagsView.g.cs](Data/ExternalEventFlagsView.md)
- [FieldEffectInfoOWEView.g.cs](Data/FieldEffectInfoOWEView.md)
- [FilterFuncArgsView.g.cs](Data/FilterFuncArgsView.md)
- [FormChangeContextView.g.cs](Data/FormChangeContextView.md)
- [FormChangeView.g.cs](Data/FormChangeView.md)
- [FusionView.g.cs](Data/FusionView.md)
- [GabbyAndTyDataView.g.cs](Data/GabbyAndTyDataView.md)
- [HallofFameMonView.g.cs](Data/HallofFameMonView.md)
- [HallofFameTeamView.g.cs](Data/HallofFameTeamView.md)
- [HealLocationView.g.cs](Data/HealLocationView.md)
- [ItemInfoView.g.cs](Data/ItemInfoView.md)
- [ItemSlotView.g.cs](Data/ItemSlotView.md)
- [Items.cs](Data/Items.md)
- [LevelUpMoveView.g.cs](Data/LevelUpMoveView.md)
- [LilycoveLadyContestView.g.cs](Data/LilycoveLadyContestView.md)
- [LilycoveLadyFavorView.g.cs](Data/LilycoveLadyFavorView.md)
- [LilycoveLadyQuizView.g.cs](Data/LilycoveLadyQuizView.md)
- [LinkBattleRecordView.g.cs](Data/LinkBattleRecordView.md)
- [LinkBattleRecordsView.g.cs](Data/LinkBattleRecordsView.md)
- [ListMenuItemView.g.cs](Data/ListMenuItemView.md)
- [ListMenuTemplateView.g.cs](Data/ListMenuTemplateView.md)
- [MailView.g.cs](Data/MailView.md)
- [MainView.g.cs](Data/MainView.md)
- [MapConnectionView.g.cs](Data/MapConnectionView.md)
- [MapConnectionsView.g.cs](Data/MapConnectionsView.md)
- [MapEventsView.g.cs](Data/MapEventsView.md)
- [MapHeaderView.g.cs](Data/MapHeaderView.md)
- [MapLayoutView.g.cs](Data/MapLayoutView.md)
- [MapPreviewScreenView.g.cs](Data/MapPreviewScreenView.md)
- [MassOutbreakView.g.cs](Data/MassOutbreakView.md)
- [MenuActionView.g.cs](Data/MenuActionView.md)
- [MonSpotTemplateView.g.cs](Data/MonSpotTemplateView.md)
- [MonSpotView.g.cs](Data/MonSpotView.md)
- [MoveInfoView.g.cs](Data/MoveInfoView.md)
- [Moves.cs](Data/Moves.md)
- [MysteryGiftSaveView.g.cs](Data/MysteryGiftSaveView.md)
- [NatureInfoView.g.cs](Data/NatureInfoView.md)
- [OamDataView.g.cs](Data/OamDataView.md)
- [ObjectEventGraphicsInfoView.g.cs](Data/ObjectEventGraphicsInfoView.md)
- [ObjectEventTemplateView.g.cs](Data/ObjectEventTemplateView.md)
- [ObjectEventView.g.cs](Data/ObjectEventView.md)
- [OriginalTrainerIdView.g.cs](Data/OriginalTrainerIdView.md)
- [PlayerAvatarView.g.cs](Data/PlayerAvatarView.md)
- [PlayersApprenticeView.g.cs](Data/PlayersApprenticeView.md)
- [PokeblockView.g.cs](Data/PokeblockView.md)
- [PokedexView.g.cs](Data/PokedexView.md)
- [PokemonJumpRecordsView.g.cs](Data/PokemonJumpRecordsView.md)
- [PokemonStorageView.g.cs](Data/PokemonStorageView.md)
- [PokemonSubstruct0View.g.cs](Data/PokemonSubstruct0View.md)
- [PokemonSubstruct1View.g.cs](Data/PokemonSubstruct1View.md)
- [PokemonSubstruct2View.g.cs](Data/PokemonSubstruct2View.md)
- [PokemonSubstruct3View.g.cs](Data/PokemonSubstruct3View.md)
- [PokemonSubstructsView.g.cs](Data/PokemonSubstructsView.md)
- [PokemonTemplateView.g.cs](Data/PokemonTemplateView.md)
- [PokemonView.g.cs](Data/PokemonView.md)
- [PoolRulesView.g.cs](Data/PoolRulesView.md)
- [ProtectStructView.g.cs](Data/ProtectStructView.md)
- [PyramidBagView.g.cs](Data/PyramidBagView.md)
- [RamScriptDataView.g.cs](Data/RamScriptDataView.md)
- [RamScriptView.g.cs](Data/RamScriptView.md)
- [RandomItemGeneratorOptionsView.g.cs](Data/RandomItemGeneratorOptionsView.md)
- [RandomSpeciesGeneratorOptionsView.g.cs](Data/RandomSpeciesGeneratorOptionsView.md)
- [RankingHall1PView.g.cs](Data/RankingHall1PView.md)
- [RankingHall2PView.g.cs](Data/RankingHall2PView.md)
- [RecordMixingGiftDataView.g.cs](Data/RecordMixingGiftDataView.md)
- [RecordMixingGiftView.g.cs](Data/RecordMixingGiftView.md)
- [RecordedBattleSaveView.g.cs](Data/RecordedBattleSaveView.md)
- [RegionMapLocationView.g.cs](Data/RegionMapLocationView.md)
- [RentalMonView.g.cs](Data/RentalMonView.md)
- [RoamerView.g.cs](Data/RoamerView.md)
- [SaveBlock1View.g.cs](Data/SaveBlock1View.md)
- [SaveBlock2View.g.cs](Data/SaveBlock2View.md)
- [SaveBlock3View.g.cs](Data/SaveBlock3View.md)
- [ScriptContextView.g.cs](Data/ScriptContextView.md)
- [ScriptStackView.g.cs](Data/ScriptStackView.md)
- [SecretBasePartyView.g.cs](Data/SecretBasePartyView.md)
- [SecretBaseView.g.cs](Data/SecretBaseView.md)
- [Sfc32StateView.g.cs](Data/Sfc32StateView.md)
- [SiiRtcInfoView.g.cs](Data/SiiRtcInfoView.md)
- [Species.cs](Data/Species.md)
- [SpeciesInfoView.g.cs](Data/SpeciesInfoView.md)
- [SpriteFrameImageView.g.cs](Data/SpriteFrameImageView.md)
- [SpritePaletteView.g.cs](Data/SpritePaletteView.md)
- [SpriteView.g.cs](Data/SpriteView.md)
- [StartingStatusesView.g.cs](Data/StartingStatusesView.md)
- [SubspriteTableView.g.cs](Data/SubspriteTableView.md)
- [SwitchAiContextView.g.cs](Data/SwitchAiContextView.md)
- [Tables.cs](Data/Tables.md)
- [TaskView.g.cs](Data/TaskView.md)
- [TilesetView.g.cs](Data/TilesetView.md)
- [TimeView.g.cs](Data/TimeView.md)
- [TrainerBackPicInfoView.g.cs](Data/TrainerBackPicInfoView.md)
- [TrainerClassView.g.cs](Data/TrainerClassView.md)
- [TrainerFrontPicInfoView.g.cs](Data/TrainerFrontPicInfoView.md)
- [TrainerHillChallengeSaveView.g.cs](Data/TrainerHillChallengeSaveView.md)
- [TrainerHillChallengeView.g.cs](Data/TrainerHillChallengeView.md)
- [TrainerHillFloorMapView.g.cs](Data/TrainerHillFloorMapView.md)
- [TrainerHillFloorView.g.cs](Data/TrainerHillFloorView.md)
- [TrainerHillSaveView.g.cs](Data/TrainerHillSaveView.md)
- [TrainerHillTrainerView.g.cs](Data/TrainerHillTrainerView.md)
- [TrainerMonView.g.cs](Data/TrainerMonView.md)
- [TrainerNameRecordView.g.cs](Data/TrainerNameRecordView.md)
- [TrainerPicInfoView.g.cs](Data/TrainerPicInfoView.md)
- [TrainerView.g.cs](Data/TrainerView.md)
- [Trainers.cs](Data/Trainers.md)
- [TypeChart.cs](Data/TypeChart.md)
- [TypeInfoView.g.cs](Data/TypeInfoView.md)
- ViewFields.cs: no public API
- ViewFields.g.cs: no public API
- [VolatilesView.g.cs](Data/VolatilesView.md)
- [WaldaPhraseView.g.cs](Data/WaldaPhraseView.md)
- [WarpDataView.g.cs](Data/WarpDataView.md)
- [WarpEventView.g.cs](Data/WarpEventView.md)
- [WeatherView.g.cs](Data/WeatherView.md)
- [WildEncounterTypesView.g.cs](Data/WildEncounterTypesView.md)
- [WildEncounters.cs](Data/WildEncounters.md)
- [WildPokemonHeaderView.g.cs](Data/WildPokemonHeaderView.md)
- [WildPokemonInfoView.g.cs](Data/WildPokemonInfoView.md)
- [WildPokemonView.g.cs](Data/WildPokemonView.md)
- [WindowTemplateView.g.cs](Data/WindowTemplateView.md)
- [WindowView.g.cs](Data/WindowView.md)
- [WonderCardMetadataView.g.cs](Data/WonderCardMetadataView.md)
- [WonderCardView.g.cs](Data/WonderCardView.md)
- [WonderNewsMetadataView.g.cs](Data/WonderNewsMetadataView.md)
- [WonderNewsView.g.cs](Data/WonderNewsView.md)
- [_TrainerBattleParameterView.g.cs](Data/_TrainerBattleParameterView.md)

### Events/

- [GameEventArgs.cs](Events/GameEventArgs.md)
- [GameEvents.cs](Events/GameEvents.md)

### Flags/

- [FlagsAndVars.cs](Flags/FlagsAndVars.md)
- Reservations.cs: no public API

### Guest/

- FieldBoundary.cs: no public API

### Ids/

- [GameIds.cs](Ids/GameIds.md)

### Layout/

- MapField.cs: no public API
- [SdkLayout.cs](Layout/SdkLayout.md)

### Maps/

- [GameMaps.cs](Maps/GameMaps.md)
- [GraphicsBuilders.cs](Maps/GraphicsBuilders.md)
- [MapBuilder.cs](Maps/MapBuilder.md)
- [MapComposer.cs](Maps/MapComposer.md)
- MapConflictSource.cs: no public API
- [OverworldArtwork.cs](Maps/OverworldArtwork.md)
- [PorymapImport.cs](Maps/PorymapImport.md)

### Presentation/

- [EmeraldScenePresentation.cs](Presentation/EmeraldScenePresentation.md)
- ExpansionFieldGame.cs: no public API

### Scripts/

- [BattleScripts.cs](Scripts/BattleScripts.md)
- [GameScripts.cs](Scripts/GameScripts.md)
- [MultiBattles.cs](Scripts/MultiBattles.md)
- [ScriptBuilder.cs](Scripts/ScriptBuilder.md)
- [ScriptCall.cs](Scripts/ScriptCall.md)
- [ScriptEncoding.cs](Scripts/ScriptEncoding.md)
- [ScriptGameFunctions.cs](Scripts/ScriptGameFunctions.md)
- [ScriptRegistry.cs](Scripts/ScriptRegistry.md)
- SpecialWaitStates.cs: no public API
- [TrainerBattles.cs](Scripts/TrainerBattles.md)
- [TrainerScripts.cs](Scripts/TrainerScripts.md)

### Travel/

- [BalloonJourney.cs](Travel/BalloonJourney.md)
- BalloonTimeline.cs: no public API
- CloudEdgeArt.cs: no public API
- DynamicMenu.cs: no public API
- FastTravel.Servers.cs: no public API
- [FastTravel.cs](Travel/FastTravel.md)
- [ITravelJourney.cs](Travel/ITravelJourney.md)
- [TravelCaptain.cs](Travel/TravelCaptain.md)
- [TravelDestination.cs](Travel/TravelDestination.md)
- [TravelGate.cs](Travel/TravelGate.md)
- [TravelLines.cs](Travel/TravelLines.md)
- TravelServiceHub.cs: no public API

### World/

- [Arrivals.cs](World/Arrivals.md)
- [Followers.cs](World/Followers.md)
- [LiveMemory.cs](World/LiveMemory.md)
- [Location.cs](World/Location.md)
- [MapHeader.cs](World/MapHeader.md)
- MapSectionNames.cs: no public API
- [ObjectEvents.cs](World/ObjectEvents.md)
- [Party.cs](World/Party.md)
- [PartyMon.cs](World/PartyMon.md)

### Root

- [Apricorns.cs](Apricorns.md)
- [BattleAi.cs](BattleAi.md)
- [BattleGimmicks.cs](BattleGimmicks.md)
- [BattleStart.cs](BattleStart.md)
- [Berries.cs](Berries.md)
- [Capabilities.cs](Capabilities.md)
- [Catching.cs](Catching.md)
- [Clock.cs](Clock.md)
- [Codes.cs](Codes.md)
- [Companion.cs](Companion.md)
- [DeveloperTools.cs](DeveloperTools.md)
- [DexNav.cs](DexNav.md)
- [DexNavGui.cs](DexNavGui.md)
- [DexNavSearch.cs](DexNavSearch.md)
- [Evolution.cs](Evolution.md)
- [ExpansionGame.BattleScripts.cs](ExpansionGame.BattleScripts.md)
- [ExpansionGame.Content.cs](ExpansionGame.Content.md)
- [ExpansionGame.Data.cs](ExpansionGame.Data.md)
- [ExpansionGame.Events.cs](ExpansionGame.Events.md)
- [ExpansionGame.Flags.cs](ExpansionGame.Flags.md)
- ExpansionGame.Initialization.cs: no public API
- [ExpansionGame.Maps.cs](ExpansionGame.Maps.md)
- [ExpansionGame.Presentation.cs](ExpansionGame.Presentation.md)
- [ExpansionGame.SaveData.cs](ExpansionGame.SaveData.md)
- [ExpansionGame.Scripts.cs](ExpansionGame.Scripts.md)
- [ExpansionGame.Travel.cs](ExpansionGame.Travel.md)
- [ExpansionGame.World.cs](ExpansionGame.World.md)
- [ExpansionGame.cs](ExpansionGame.md)
- [ExpansionSdk.cs](ExpansionSdk.md)
- [ExpansionSdkPlugin.cs](ExpansionSdkPlugin.md)
- FeatureBindings.cs: no public API
- FeaturePolicies.cs: no public API
- [FeatureRecords.cs](FeatureRecords.md)
- FeatureSettings.cs: no public API
- [FishingChain.cs](FishingChain.md)
- [Forms.cs](Forms.md)
- [GameConfig.cs](GameConfig.md)
- GameLinkBattleExit.cs: no public API
- GameLinkBattles.cs: no public API
- GameLinkForfeitQuestion.cs: no public API
- GameLinkTrades.cs: no public API
- [GameOver.cs](GameOver.md)
- [GameRandom.cs](GameRandom.md)
- GameSaveMoments.cs: no public API
- GameSaves.cs: no public API
- GlobalUsings.cs: no public API
- JsonStrings.cs: no public API
- [Link.cs](Link.md)
- LinkBattleIntro.cs: no public API
- [ManualEncounterTemplates.cs](ManualEncounterTemplates.md)
- [ManualOverworldEncounters.cs](ManualOverworldEncounters.md)
- [MapPreviews.cs](MapPreviews.md)
- [MegaEvolution.cs](MegaEvolution.md)
- [MoveRelearner.cs](MoveRelearner.md)
- [Multichoice.cs](Multichoice.md)
- [NewGameIntro.cs](NewGameIntro.md)
- [NightMusic.cs](NightMusic.md)
- [Outbreaks.cs](Outbreaks.md)
- [OverworldEncounterBehaviors.cs](OverworldEncounterBehaviors.md)
- [OverworldEncounters.cs](OverworldEncounters.md)
- OverworldLink.cs: no public API
- [PartyActions.cs](PartyActions.md)
- PerMachine.cs: no public API
- [PokemonFactory.cs](PokemonFactory.md)
- [RandomGeneration.cs](RandomGeneration.md)
- [Regions.cs](Regions.md)
- [Rematches.cs](Rematches.md)
- RequiredSymbols.cs: no public API
- SdkHost.cs: no public API
- [Shops.cs](Shops.md)
- [Speakers.cs](Speakers.md)
- [SpotPatterns.cs](SpotPatterns.md)
- [SpriteText.cs](SpriteText.md)
- [StartMenu.cs](StartMenu.md)
- StartMenuOptions.cs: no public API
- [Storage.cs](Storage.md)
- [Summary.cs](Summary.md)
- [TextSpeed.cs](TextSpeed.md)
- [TimeEncounters.cs](TimeEncounters.md)
- [TrainerSlides.cs](TrainerSlides.md)
- [Weather.cs](Weather.md)
- YesNoPrompt.cs: no public API

<!-- end of file list -->
