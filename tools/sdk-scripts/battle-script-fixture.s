@ The SDK battle script builder's fixture: every command the builder writes, assembled by the build's own pipeline
@ (make_script_fixture.sh battle puts data/battle_scripts_1.s's includes in front). The game's scripts it names and the
@ C# function it calls are fixed numbers here, as the builder's test resolves them. One script, a move effect's.

	.set FIXTURE_MOVE_END, 0x0828D505
	.set FIXTURE_GAME_SCRIPT, 0x0828D4FB
	.set FIXTURE_NATIVE, 0x90000021

	.text
FixtureBattle_Effect::
	attackcanceler
	waitmessage 64
	callnative FIXTURE_NATIVE
	attackanimation
	waitanimation
	pause 32
	printstring 300
	playse 21
	call FixtureBattle_Sub
	call FIXTURE_GAME_SCRIPT
	goto FixtureBattle_End
	end
FixtureBattle_Sub:
	return
FixtureBattle_End:
	goto FIXTURE_MOVE_END
