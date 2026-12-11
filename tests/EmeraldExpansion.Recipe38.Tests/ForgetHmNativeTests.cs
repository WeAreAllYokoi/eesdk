using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // forget-hms variants: "default" (P_CAN_FORGET_HIDDEN_MOVE at its compiled FALSE) and "allowed" (TRUE)
    private static void ConfigureForgetHms(GameConfig config, string variant)
    {
        if (variant == "allowed") config.ConfigureNamed("P_CAN_FORGET_HIDDEN_MOVE", "TRUE");
        else if (variant != "default") throw new ArgumentException("forget-hms variant " + variant);
    }

    // forget-hms: the policy (ADMG_POLICY_FORGET_HIDDEN_MOVES) through CannotForgetMove in the summary screen's replace-a-move flow
    // (pokemon_summary_screen.c Task_HandleReplaceMoveInput / CanReplaceMove), and through IsLastMonThatKnowsSurf in the Move
    // Deleter's own script (LilycoveCity_MoveDeletersHouse_EventScript_TryForgetMove)
    private static void VerifyForgetHms(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        bool allowed = variant == "allowed";
        string[] hms = ["MOVE_CUT", "MOVE_FLY", "MOVE_SURF", "MOVE_STRENGTH", "MOVE_FLASH", "MOVE_ROCK_SMASH", "MOVE_WATERFALL", "MOVE_DIVE"]; // FOREACH_HM
        int predicateCalls = 0, forgotten = 0;
        game.Functions.Wrap("CannotForgetMove", (_, next) => { predicateCalls++; next(); });
        game.Functions.Wrap("MoveDeleterForgetMove", (_, next) => { forgotten++; next(); });
        uint value = scene.Allocate(4, "mon-value");
        uint special8004 = scene.Address("gSpecialVar_0x8004"), special8005 = scene.Address("gSpecialVar_0x8005"), result = scene.Address("gSpecialVar_Result");
        uint surf = scene.Move("MOVE_SURF");

        scene.Warp("MAP_ROUTE101", 10, 10);
        // forget-an-hm-move: every HM is protected by default and forgettable when allowed; other moves never are
        var predicate = hms.ToDictionary(m => m, m => (IsHm: scene.Call("IsMoveHM", scene.Move(m)), CannotForget: scene.Call("CannotForgetMove", scene.Move(m))));
        Assert.All(predicate.Values, v => Assert.Equal((1u, allowed ? 0u : 1u), v));
        Assert.Equal(0u, scene.Call("CannotForgetMove", scene.Move("MOVE_TACKLE")));

        // The summary screen asked to replace a move with a new one (as TMs, tutors and level-up learning open it); A on Surf
        scene.GiveMon("SPECIES_BULBASAUR", 50, "MOVE_SURF", "MOVE_TACKLE", "MOVE_GROWL", "MOVE_VINE_WHIP");
        int calls = predicateCalls;
        scene.Call("ShowSelectMovePokemonSummaryScreen", scene.PartyMon(0), 0, scene.Address("CB2_ReturnToField") | 1u, scene.Move("MOVE_POUND"));
        scene.Until(() => scene.TaskActive("Task_HandleReplaceMoveInput"), "the replace-move summary", 600);
        scene.Wait(30);
        scene.Press(FieldScene.A, 4);
        bool cantForget = scene.TaskActive("Task_HandleInputCantForgetHMsMoves");
        if (cantForget)
        {
            scene.Press(FieldScene.Down, 8); // back to choosing; then leave without replacing
            scene.Until(() => scene.TaskActive("Task_HandleReplaceMoveInput"), "choosing again", 120);
            scene.Press(FieldScene.B, 0);
        }
        scene.Until(scene.Idle, "the field after the summary", 900);
        int summaryCalls = predicateCalls - calls;
        uint slotToReplace = scene.Call("GetMoveSlotToReplace"), chosen = Memory.Read16(special8005);
        Assert.True(summaryCalls >= 1, "CannotForgetMove was not asked");
        if (allowed) Assert.True(!cantForget && slotToReplace == 0 && chosen == 0, $"allowed: refused {cantForget}, slot {slotToReplace}, VAR_0x8005 {chosen}");
        else Assert.True(cantForget && slotToReplace == 4, $"default: refused {cantForget}, slot {slotToReplace}"); // MAX_MON_MOVES: nothing replaced
        cases.Add(new { feature = "forget-hms/forget-an-hm-move", option = "P_CAN_FORGET_HIDDEN_MOVE", allowed, hms = predicate.Keys, cannotForget = predicate.Values.First().CannotForget,
            summaryReplaceSurf = new { cannotForgetCalls = summaryCalls, hmsCantBeForgottenWindow = cantForget, slotToReplace } });

        // last-surf-user-check: the special the Move Deleter runs before deleting, over the party and every box
        scene.GiveMon("SPECIES_PIKACHU", 50, "MOVE_TACKLE", "MOVE_GROWL");
        uint LastSurfUser(uint mon, uint slot)
        {
            Memory.Write16(special8004, (ushort)mon);
            Memory.Write16(special8005, (ushort)slot);
            Memory.Write16(result, 0xAAAA);
            scene.Call("IsLastMonThatKnowsSurf");
            return Memory.Read16(result);
        }
        uint onlyUser = LastSurfUser(0, 0), otherSlot = LastSurfUser(0, 1), pcChosen = LastSurfUser(0xFE, 0); // PC_MON_CHOSEN
        scene.Call("SetMonMoveSlot", scene.PartyMon(1), surf, 2);
        uint partnerKnows = LastSurfUser(0, 0);
        scene.Call("SetMonMoveSlot", scene.PartyMon(1), scene.Move("MOVE_GROWL"), 2);
        // A stored Pokémon with Surf counts; a stored egg with Surf does not (AnyStorageMonWithMove). Each goes to box 1's first
        // slot and leaves the party, whose own loop would otherwise find it first.
        uint Stored(bool egg)
        {
            scene.GiveMon("SPECIES_LAPRAS", 30, "MOVE_SURF");
            if (egg)
            {
                Memory.Write32(value, 1);
                uint isEgg = scene.Named("MON_DATA_ABILITY_NUM") - 1; // MON_DATA_IS_EGG: unmeasured, just before ABILITY_NUM (include/pokemon.h)
                scene.Call("SetMonData", scene.PartyMon(2), isEgg, value);
                Assert.Equal(1u, scene.Call("GetMonData2", scene.PartyMon(2), isEgg));
            }
            Assert.Equal(scene.Named("MON_GIVEN_TO_PC"), scene.Call("CopyMonToPC", scene.PartyMon(2)));
            scene.Call("ZeroMonData", scene.PartyMon(2));
            scene.Call("CalculatePlayerPartyCount");
            uint stored = LastSurfUser(0, 0);
            scene.Call("ZeroBoxMonAt", 0, 0);
            return stored;
        }
        uint boxed = Stored(egg: false), boxedEgg = Stored(egg: true);
        uint last = allowed ? 0u : 1u;
        Assert.True(onlyUser == last && otherSlot == 0 && pcChosen == 0 && partnerKnows == 0 && boxed == 0 && boxedEgg == last,
            $"only user {onlyUser}, other slot {otherSlot}, PC {pcChosen}, party partner {partnerKnows}, boxed {boxed}, boxed egg {boxedEgg}");

        // The Move Deleter's own script from the yes answer: refuses on the last Surf user unless allowed, then deletes
        uint tryForget = scene.Address("LilycoveCity_MoveDeletersHouse_EventScript_TryForgetMove");
        Memory.Write16(special8004, 0);
        Memory.Write16(special8005, 0);
        scene.RunScript(scene.NewScript().Op("LOCKALL").Op("GOTO").Word(tryForget), "move-deleter");
        scene.PlayUntilIdle("the Move Deleter", 3000);
        uint move1 = scene.Call("GetMonData2", scene.PartyMon(0), scene.Named("MON_DATA_MOVE4") - 3); // MON_DATA_MOVE1
        if (allowed) Assert.True(forgotten == 1 && move1 != surf, $"allowed: deleted {forgotten}, move 1 {move1}");
        else Assert.True(forgotten == 0 && move1 == surf, $"default: deleted {forgotten}, move 1 {move1}");
        cases.Add(new { feature = "forget-hms/last-surf-user-check", option = "P_CAN_FORGET_HIDDEN_MOVE", allowed,
            special = new { onlyUser, otherMoveSlot = otherSlot, pcMonChosen = pcChosen, partyPartnerKnowsSurf = partnerKnows, boxedSurfUser = boxed, boxedEggWithSurf = boxedEgg },
            moveDeleterScript = new { moveDeleterForgetMoveCalls = forgotten, move1After = move1, surf } });
    }
}
