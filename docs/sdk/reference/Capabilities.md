# Capabilities.cs

Source: `src/EmeraldExpansion.Sdk/Capabilities.cs`. Namespace: `EmeraldExpansion.Sdk`.

The SDK's features as named capabilities, and what each one needs from the running build. A mod names them in its
`requires` block, and code checks them with [`ExpansionGame.RequireCapability`](ExpansionGame.md#expansiongamerequirecapabilitystring).

## `Capabilities`

```csharp
public static class Capabilities
```

The SDK's features as capabilities, each with what it needs from the running build: functions, with the prototypes the
SDK calls or hooks them with, symbols, struct members and constants.

Using a feature checks its requirements first. A build that lacks one refuses the feature, naming the exact item,
before anything is hooked or called. A mod that lists the capability in its `mod.json` `requires` block gets the same
check from the host, before the game starts. A prototype is pinned only where the SDK calls the function or reads its
arguments; a hook that reads no argument needs only the function to exist.

Each constant below is a capability ID. Where an entry lists requirements, they're the ones in [`All`](#capabilitiesall).

**Example:** the `requires` block of a `mod.json` whose mod listens for battles and reads the party.

```json
"requires": {
  "capabilities": ["sdk.events.battle", "sdk.party"]
}
```

### `Capabilities.FieldBoundary`

```csharp
public const string FieldBoundary = "sdk.field-boundary"
```

Work at the field boundary: [`ExpansionGame.RunAtFieldBoundary`](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext)
and [`IsFieldIdle`](ExpansionGame.md#expansiongameisfieldidleguestcontext). It needs the functions
`Overworld_SendKeysToLinkIsRunning`, `ScriptContext_IsEnabled`, `ArePlayerFieldControlsLocked` and `CB2_Overworld`,
and `gMain`'s `callback2` and `inBattle`.

Read-only.

### `Capabilities.GameSave`

```csharp
public const string GameSave = "sdk.game-save"
```

The game's own save on the host's request (`IGameSaveRequests` in ModApi), which a game server uses to autosave its
players. The SDK's plugin provides it itself; a mod doesn't call it. It needs the field boundary
(`sdk.field-boundary`), the functions `SaveMapView`, `HandleSavingData`, `IsOverworldLinkActive`, `InUnionRoom`,
`GetSafariZoneFlag`, `InBattlePike`, `CurrentBattlePyramidLocation` and `InMultiPartnerRoom`, and the symbols
`gDifferentSaveFile`, `gDamagedSaveSectors` and `gSaveFileStatus`.

Read-only.

### `Capabilities.GameSaveMoments`

```csharp
public const string GameSaveMoments = "sdk.game-save-moments"
```

The moments worth saving at once (`IGameSaveMoments` in ModApi), which a game server saves its players at: the end of a
battle, with its outcome (a catch ends as `caught`), and a badge earned. Link battles raise none. The SDK's plugin
provides it itself; a mod doesn't call it. It needs the battle and flag events (`sdk.events.battle`,
`sdk.events.flags`), the symbol `gSpecialVar_Result` and the constant `NUM_BADGES`. The SDK also looks up the flag
`FLAG_BADGE01_GET` when it provides the moments, and provides none on a build without it.

Read-only.

### `Capabilities.LinkTrades`

```csharp
public const string LinkTrades = "sdk.link-trades"
```

Link trades started from the overworld (`IGameLinkTrades` in ModApi), which a game server runs between two players'
games: the SDK links the games as the Cable Club does, opens the game's own trade screens, and brings the player back to
the field where they stood when both cancel. The SDK's plugin provides it itself; a mod doesn't call it. It needs the
field boundary and the link events (`sdk.field-boundary`, `sdk.link`), the game's link functions (`OpenLinkTimed`,
`ResetLinkPlayerCount`, `ResetLinkPlayers`, `GetLinkPlayerCount_2`, `IsLinkMaster`, `CheckShouldAdvanceLinkState`,
`IsLinkPlayerDataExchangeComplete`, `GetMultiplayerId`, `SaveLinkPlayers`, `ClearLinkCallback_2`, `SetCloseLinkCallback`,
`CloseLink`), the field and trade functions it starts and returns with (`LockPlayerFieldControls`,
`UnlockPlayerFieldControls`, `FadeScreen`, `m4aMPlayAllStop`, `SetMainCallback1`, `SetMainCallback2`,
`CB2_StartCreateTradeMenu`, `CB2_ReturnToFieldFromMultiplayer`, `StopMapMusic`, `ResetAllMultiplayerState`,
`ScriptContext_Init`, `CB2_ReturnToFieldFadeFromBlack`, `CB1_Overworld`, and `Overworld_ResetMapMusic` and
`Overworld_PlaySpecialMapMusic` for the music after a trade that never opened), the two it steps in on
(`SetContinueGameWarpStatusToDynamicWarp`, `CB2_LinkError`), and the symbols `gLinkType`, `gReceivedRemoteLinkPlayers`,
`gLocalLinkPlayerId`, `gFieldLinkPlayerCount`, `gSelectedTradeMonPositions` and `gPaletteFade`.

Read-only.

### `Capabilities.LinkBattles`

```csharp
public const string LinkBattles = "sdk.link-battles"
```

Link battles started from the overworld (`IGameLinkBattles` in ModApi), which a game server runs between two players'
games: the SDK links the games as the Cable Club does, starts the game's own single battle with both parties healed, and
brings the player back to the field where they stood when it ends, with their party and bag as they were before it. The
SDK's plugin provides it itself; a mod doesn't call it. It needs the field boundary and the party (`sdk.field-boundary`,
`sdk.party`), and the game's link and battle functions (`OpenLinkTimed`, `Task_StartWiredCableClubBattle`,
`HandleTurnActionSelectionState` and others).

Read-only.

### `Capabilities.Flags`

```csharp
public const string Flags = "sdk.flags"
```

Checked flag and var access through the game's own accessors: [`ExpansionGame.Flags`](ExpansionGame.Flags.md#expansiongameflags)
and [`Vars`](ExpansionGame.Flags.md#expansiongamevars). It needs `FlagGet`, `FlagSet`, `FlagClear`, `VarGet` and
`VarSet`, with either form of their prototypes (flag IDs and var values are 16 or 32 bits wide; var IDs are always 16
bits), plus `gSaveBlock1Ptr`, `SaveBlock1`'s `flags` and `vars`, and `VARS_START`.

Read-only.

### `Capabilities.EventsNewGame`

```csharp
public const string EventsNewGame = "sdk.events.new-game"
```

The [`GameEvents.NewGame`](Events/GameEvents.md#gameeventsnewgame) event. It needs `NewGameInitData`.

Read-only.

### `Capabilities.EventsContinue`

```csharp
public const string EventsContinue = "sdk.events.continue"
```

The [`GameEvents.ContinueGame`](Events/GameEvents.md#gameeventscontinuegame) event. It needs `CB2_ContinueSavedGame`.

Read-only.

### `Capabilities.EventsSave`

```csharp
public const string EventsSave = "sdk.events.save"
```

The [`GameEvents.SaveLoaded`](Events/GameEvents.md#gameeventssaveloaded) and [`Saving`](Events/GameEvents.md#gameeventssaving)
events. They need `CopyPartyAndObjectsFromSave` and `CopyPartyAndObjectsToSave`.

Read-only.

### `Capabilities.EventsMap`

```csharp
public const string EventsMap = "sdk.events.map"
```

The [`GameEvents.MapEntered`](Events/GameEvents.md#gameeventsmapentered) event. It needs `RunOnTransitionMapScript`,
`gSaveBlock1Ptr`, `SaveBlock1.location`, and the map members of either [`MapIds`](#capabilitiesmapids) or
[`MapGroupNum`](#capabilitiesmapgroupnum).

Read-only.

### `Capabilities.EventsBattle`

```csharp
public const string EventsBattle = "sdk.events.battle"
```

The [`GameEvents.BattleStarted`](Events/GameEvents.md#gameeventsbattlestarted) and
[`BattleEnded`](Events/GameEvents.md#gameeventsbattleended) events. They need `CB2_InitBattleInternal`,
`ReturnFromBattleToOverworld`, `gMain.inBattle`, `gBattleTypeFlags`, `gMapHeader.regionMapSectionId`, `BATTLE_TYPE_LINK`
and `BATTLE_TYPE_TRAINER`.

Read-only.

### `Capabilities.BattleRecords`

```csharp
public const string BattleRecords = "sdk.battle-records"
```

Battle records for a game server ([`GameBattleRecords`](Battles/BattleRecords.md#gamebattlerecords)): every trainer's
party, every turn and the outcome, handed to the server's battle-records service. It needs the battle events
(`sdk.events.battle`), the party and the data tables (`sdk.party`, `sdk.data`), the link (`sdk.link`), and:

- functions `CB2_InitBattleInternal`, `ReturnFromBattleToOverworld`, `SetActionsAndBattlersTurnOrder`,
  `HandleEndTurn_FinishBattle`, `GetBattlerTrainer(u8)->u8` and `IsLinkMaster()->u8`.
- symbols `gBattleTurnCounter`, `gBattleWeather`, `gChosenActionByBattler`, `gChosenMoveByBattler`,
  `gBattlerByTurnOrder`, `gBattleStruct`, `gBattleMons`, `gBattlersCount`, `gBattlerPartyIndexes`, `gBattleOutcome`,
  `gTrainerBattleParameter`, `gPartnerTrainerId`, `gMapHeader`, `gBattleTypeFlags` and `gMain`.
- struct members `Main.inBattle`, `MapHeader.regionMapSectionId`, `BattleStruct.moveTarget`,
  `BattleStruct.monToSwitchIntoId`, `BattleStruct.chosenMovePositions`, `BattlePokemon.species`,
  `BattlePokemon.level`, `BattlePokemon.ability`, `BattlePokemon.hp`, `BattlePokemon.maxHP`,
  `BattlePokemon.status1`, `BattlePokemon.statStages`, `_TrainerBattleParameter.opponentA` and
  `_TrainerBattleParameter.opponentB`.
- constants `B_ACTION_USE_MOVE`, `BATTLE_TYPE_LINK`, `BATTLE_TYPE_TRAINER`, `BATTLE_TYPE_INGAME_PARTNER`,
  `B_TRAINER_PARTNER` and `B_TRAINER_OPPONENT_B`.

A layout's `TRAINER_PARTNER_*` constants name a partner trainer, whose id is `MAX_TRAINERS_COUNT + partner` and so has no
trainer-table entry; none of them is required, and an id without one falls back to the trainer table, then the added
trainer's content key, then the number.

A link battle's parent is decided at the first turn boundary: the recorder calls `IsLinkMaster`, whose link state already
exists then, and reads the layout's `BATTLE_TYPE_IS_MASTER` bit when the layout has it (battle init sets that flag after
`BattleStarted`). `IsLinkMaster` is required so no layout without either path can pass the check and then drop every link
battle; the flag path stays for layouts that carry the bit. `B_WEATHER_*` names are used when
the layout has them, for the turn's weather name, and are not required.

Read-only.

### `Capabilities.EventsPokemonFainted`

```csharp
public const string EventsPokemonFainted = "sdk.events.pokemon-fainted"
```

The [`GameEvents.PokemonFainted`](Events/GameEvents.md#gameeventspokemonfainted) event. It needs `BattleMainCB2`,
[`Party`](#capabilitiesparty) and [`EventsBattle`](#capabilitieseventsbattle).

Read-only.

### `Capabilities.EventsMonCreated`

```csharp
public const string EventsMonCreated = "sdk.events.mon-created"
```

The [`GameEvents.MonCreated`](Events/GameEvents.md#gameeventsmoncreated) event. It needs `CreateBoxMon` with a
prototype whose box Pokémon, species, level and personality arguments it can read.

Read-only.

### `Capabilities.EventsFlags`

```csharp
public const string EventsFlags = "sdk.events.flags"
```

The [`GameEvents.FlagChanged`](Events/GameEvents.md#gameeventsflagchanged) and
[`VarChanged`](Events/GameEvents.md#gameeventsvarchanged) events. They need `FlagSet`, `FlagClear`, `FlagToggle` and
`VarSet`, and [`Flags`](#capabilitiesflags).

Read-only.

### `Capabilities.Party`

```csharp
public const string Party = "sdk.party"
```

The live parties: [`ExpansionGame.Party`](ExpansionGame.World.md#expansiongameparty) and
[`EnemyParty`](ExpansionGame.World.md#expansiongameenemyparty). It needs `gParties`, `gPartiesCount`,
`B_TRAINER_PLAYER` and `B_TRAINER_OPPONENT_A`, and the members of `struct Pokemon` and `struct BoxPokemon` that the
Pokémon codec reads.

Read-only.

### `Capabilities.World`

```csharp
public const string World = "sdk.world"
```

Live world state ([`ExpansionGame.World`](ExpansionGame.World.md)): the save blocks, the player's location, `gMain`,
the object events and the map header. It needs the symbols those read, the members of `SaveBlock1`, `Coords16`,
`Main`, `ObjectEvent`, `PlayerAvatar` and `MapHeader` that their properties read, `MAP_OFFSET`, `OBJ_EVENT_ID_FOLLOWER`, and
the map members of either `MapIds` or `MapGroupNum`.

Read-only.

### `Capabilities.Data`

```csharp
public const string Data = "sdk.data"
```

The read-only data tables ([`ExpansionGame.Data`](ExpansionGame.Data.md)): species, moves, items, abilities, types,
natures, trainers, wild encounters and move effects, and the type chart. It needs the tables' symbols, the members
their typed entries read, the constants that size them, and the map members of either `MapIds` or `MapGroupNum`. The
views' other members are checked one by one, when you read them.

Read-only.

### `Capabilities.Scripts`

```csharp
public const string Scripts = "sdk.scripts"
```

Event scripts for mods ([`ExpansionGame.Scripts`](ExpansionGame.Scripts.md#expansiongamescripts)): the script
builder, script functions and running scripts. It needs `ScriptContext_SetupScript`, `ScrCmd_callnative`, the
`ScriptContext` members a script function reads and sets, [`FieldBoundary`](#capabilitiesfieldboundary) and
[`Flags`](#capabilitiesflags).

Read-only.

### `Capabilities.BattleScripts`

```csharp
public const string BattleScripts = "sdk.battle-scripts"
```

Battle scripts and their C# functions, for the move effects mods add
([`ExpansionGame.BattleScripts`](ExpansionGame.BattleScripts.md#expansiongamebattlescripts)). It needs
`gBattlescriptCurrInstr`, `gBattlerAttacker`, `gBattlerTarget`, `gCurrentMove`, `BattleScript_MoveEnd`, and the
`BattleMoveEffect` members `battleScript`, `twoTurnEffect` and `semiInvulnerableEffect`.

Read-only.

### `Capabilities.Link`

```csharp
public const string Link = "sdk.link"
```

The game's link workflows: [`ExpansionLink.TradeCompleted`](Link.md#expansionlinktradecompleted),
[`BattleEnded`](Link.md#expansionlinkbattleended) and [`LinkError`](Link.md#expansionlinklinkerror). They need
`TradeMons`, `CB2_UpdateLinkTrade`, `CB2_ReturnFromCableClubBattle`, `CB2_LinkError`, the globals they read, and
[`Party`](#capabilitiesparty).

Read-only.

### `Capabilities.Catching`

```csharp
public const string Catching = "sdk.catching"
```

Refusing Poké Ball throws for one battle with a custom message ([`ExpansionGame.Catching`](Catching.md#expansiongamecatching)).
It needs `CannotUseItemsInBattle`, `StringExpandPlaceholders`, `gStringVar4`, `sText_CantThrowPokeBall_Disabled`, the
`WE_FLAG_NO_CATCHING` feature binding, [`Flags`](#capabilitiesflags), [`EventsBattle`](#capabilitieseventsbattle),
[`EventsSave`](#capabilitieseventssave) and [`EventsContinue`](#capabilitieseventscontinue).

Read-only.

### `Capabilities.NewGameIntro`

```csharp
public const string NewGameIntro = "sdk.new-game-intro"
```

Asking questions during the new game's intro ([`ExpansionGame.NewGameIntro`](NewGameIntro.md#expansiongamenewgameintro)).
It needs `Task_NewGameBirchSpeech_WaitForSpriteFadeInAndTextPrinter`, `RunTextPrintersAndIsPrinter0Active`,
`FillWindowPixelBuffer`, `StringExpandPlaceholders`, `AddTextPrinterForMessage`, `CreateYesNoMenuParameterized`,
`Menu_MoveCursorNoWrapAround`, `Menu_ProcessInputNoWrapClearOnChoose`, `gTasks`, `gStringVar4` and `Task.data`.

Read-only.

### `Capabilities.GameOver`

```csharp
public const string GameOver = "sdk.game-over"
```

Full-screen game over sequence replacing the game's whiteout ([`ExpansionGame.GameOver`](GameOver.md#expansiongamegameover)).
It needs `CB2_WhiteOut`, the display/BG/window/palette/text functions used to set up and step the screen, `gMain`,
`gStringVar4`, `gWindows`, `Main.newKeys`, `Window.tileData`, the `WindowTemplate` members,
[`FieldBoundary`](#capabilitiesfieldboundary), [`EventsSave`](#capabilitieseventssave) and
[`EventsContinue`](#capabilitieseventscontinue).

Read-only.

### `Capabilities.MapIds`

```csharp
public const string MapIds = "sdk.map-ids"
```

The map members of build 37 and later: one 32-bit `mapId` in `WarpData`, `ObjectEvent` and
`WildPokemonHeader`. The SDK reads maps through this or [`MapGroupNum`](#capabilitiesmapgroupnum), whichever the
build has. A mod that adds maps requires it.

Read-only.

### `Capabilities.MapGroupNum`

```csharp
public const string MapGroupNum = "sdk.map-group-num"
```

The map members of builds before 37: a `mapGroup` and a `mapNum` in each of `WarpData`, `ObjectEvent` and
`WildPokemonHeader`.

Read-only.

### `Capabilities.BuildVariants`

```csharp
public static IReadOnlyList<IReadOnlyList<string>> BuildVariants { get; }
```

Groups of capabilities that tell builds apart, rather than naming SDK features. Every build has exactly one
capability of each group. There's one group now: [`MapIds`](#capabilitiesmapids) and
[`MapGroupNum`](#capabilitiesmapgroupnum). Every other capability holds on every build the SDK carries.

Read-only.

### `Capabilities.All`

```csharp
public static IReadOnlyList<CapabilityDeclaration> All { get; }
```

Every capability of this SDK version, each with its ID, a short description and its built-in requirements.

Read-only.

### `Capabilities.Registration`

```csharp
public static CapabilitySet Registration { get; }
```

The capabilities and the views' member API types, as the SDK registers them with the host for the game ID
[`ExpansionSdk.ModGameId`](ExpansionSdk.md#expansionsdkmodgameid). See [`CapabilitySet`](platform/CapabilitySet.md).

Read-only.
