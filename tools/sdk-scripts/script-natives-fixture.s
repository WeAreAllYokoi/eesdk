@ The SDK script builder's game-function fixture: callnative of the game's own functions, special and specialvar,
@ and the macros built on them, assembled by the build's own pipeline (make_script_fixture.sh puts data/event_scripts.s's
@ includes in front and the build's specials table behind). The functions get made-up addresses here, so the bytes hold
@ nothing from the ROM; the builder's test links with the same addresses. Specials are numbered by the build's own
@ data/specials.inc, which the test also reads back from this fixture's symbols.

	.set SetSpeaker, 0x09000001
	.set ScrCmd_setvarword, 0x09000011
	.set ScriptShowItemDescription, 0x09000021
	.set ScriptHideItemDescription, 0x09000031
	.set ScriptCreateFollowerNPC, 0x09000041
	.set ScriptDestroyFollowerNPC, 0x09000051
	.set ScriptFaceFollowerNPC, 0x09000061
	.set ScriptHideNPCFollower, 0x09000071
	.set HideNPCFollower, 0x09000081
	.set ScriptCheckFollowerNPC, 0x09000091
	.set ScriptUpdateFollowingMon, 0x090000A1
	.set ScriptChangeFollowerNPCBattlePartner, 0x090000B1
	.set ScriptSetFollowerNPC, 0x090000C1
	.set ScrCmd_setstaticoutbreak, 0x090000D1
	.set ScrCmd_setdynamicoutbreak, 0x090000E1
	.set ScrCmd_editoutbreak, 0x090000F1
	.set ScrCmd_checkhasactiveoutbreak, 0x09000101
	.set ScrCmd_getmassoutbreakdata, 0x09000111

	.text
FixtureN_Main::
	setspeaker FixtureN_Text_Name
	setspeaker SP_NAME_PLAYER
	setspeaker SP_NAME_NONE
	setvarword VAR_0x8006, 70000
	setvarword VAR_RESULT, 0x12345678
	showitemdescription
	showberrydescription
	hideitemdescription
	callnative ScriptFaceFollowerNPC
	callnative ScriptHideItemDescription, requests_effects=1
	callnative ScriptCheckFollowerNPC, waitstate=1
	waitstate
	special EnterCode
	waitstate
	special GetCodeFeedback
	specialvar VAR_RESULT, GetCodeFeedback
	special DoCableClubWarp
	waitstate
	createfollowernpc 100, 0x1234, FixtureN_Main, 2
	createfollowernpc 7, 1
	destroyfollowernpc
	facefollowernpc
	hidefollowernpc
	hidefollowernpc 3
	checkfollowernpc
	updatefollowingmon
	changefollowerbattler 3
	setfollowernpc 5, 2, FixtureN_Main, 1
	setfollowernpc 6, 2
	setstaticoutbreak 2
	setstaticoutbreak 3, FALSE
	setdynamicoutbreak 25, 10, 1, 2, 3, 4, 50, 7, 0x0102
	setdynamicoutbreak 26, 11, 5, 6, 7, 8, 60, 9, 0x0203, FALSE
	editoutbreak
	editoutbreak species=25, daysLeft=3
	clearactiveoutbreak
	startoutbreak 1
	startoutbreak 2, FALSE, 27, 12
	startoutbreak species=28, level=13, map=0x0304
	checkhasactiveoutbreak
	getmassoutbreakdata VAR_RESULT, 2
	end

FixtureN_Text_Name:
	.string "JEREMY$"
