@ The SDK script builder's fixture: every command the builder writes, assembled by the build's own pipeline
@ (make_script_fixture.sh puts data/event_scripts.s's includes in front). Operands are numbers, as the builder's test
@ passes them; the builder's id checks are tested on their own. Two scripts stand for two mods: fixture-a:main and
@ fixture-b:lib, placed one after the other, each with its texts after its code in the order the code first uses them.

	.set FIXTURE_NATIVE, 0x90000011

	.text
FixtureA_Main::
	lock
	lockall
	nop
	goto_if_set 0x1, FixtureA_Seen
	msgbox FixtureA_Text_Hello, MSGBOX_DEFAULT
	setflag 0x1
	clearflag 0x2
	checkflag 0x1F
	setvar 0x4001, 300
	addvar 0x4001, 2
	subvar 0x4001, 1
	copyvar 0x8004, 0x4001
	compare_var_to_value 0x4001, 301
	goto_if EQUAL, FixtureA_Equal
	call_if NOT_EQUAL, FixtureA_Sub
	compare_var_to_var 0x4001, 0x8004
	goto_if LESS_THAN, FixtureA_Sub
	call_if GREATER_THAN, FixtureA_Sub
	goto_if LESS_THAN_OR_EQUAL, FixtureA_Sub
	goto_if GREATER_THAN_OR_EQUAL, FixtureA_Sub
	call FixtureB_Lib
	goto_if GREATER_THAN, FixtureB_Lib
	call_if EQUAL, FixtureB_Lib
	callnative FIXTURE_NATIVE
	loadword 1, 0x12345678
	message FixtureA_Text_Second
	waitmessage
	waitbuttonpress
	closemessage
	delay 30
	playse 5
	waitse
FixtureA_Equal:
	msgbox FixtureA_Text_Hello, MSGBOX_YESNO
FixtureA_Seen:
	goto_if_unset 0x2, FixtureA_End
	msgbox FixtureA_Text_Second, MSGBOX_AUTOCLOSE
	callstd MSGBOX_NPC
FixtureA_End:
	release
	releaseall
	end
FixtureA_Sub:
	return

FixtureA_Text_Hello:
	.string "Hello, {PLAYER}!\pWelcome to {RIVAL}'s\lworld.$"

FixtureA_Text_Second:
	.string "Got {STR_VAR_1}, {STR_VAR_2} and {STR_VAR_3}.\nOK?$"

FixtureB_Lib::
	setvar 0x800D, 1
	msgbox FixtureB_Text, MSGBOX_SIGN
	goto FixtureA_Main
	return

FixtureB_Text:
	.string "{SPEAKER 7}Lib text: 0123-9.{SPEAKER 255}$"
