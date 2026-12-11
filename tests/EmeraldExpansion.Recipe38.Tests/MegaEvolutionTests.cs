using ADMG101.Modding.Descriptors;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string MegaEvolutionFeature = "gimmicks/mega-evolution";

    // Wild single battles built by the game's own allocator, with player and opposing Venusaur. Everything the request does runs through
    // the prepared functions: eligibility (CanActivateGimmick/CanMegaEvolve), the controller's move-choice return, TryActivateGimmick,
    // ActivateMegaEvolution and FreeBattleResources. HandleTurnActionSelectionState consumes the real recorded controller
    // return and marks the battler itself. Scene rendering and the complete battle animation are separate qualifications.
    private static void VerifyMegaEvolution(ExpansionGame first, ExpansionGame second, GuestContext context)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint Address(string name) => first.Symbols.Address(name);
        var layout = first.Layout;
        uint battler = 1, mega = Id("GIMMICK_MEGA"), venusaur = Id("SPECIES_VENUSAUR"), venusaurMega = Id("SPECIES_VENUSAUR_MEGA");
        uint BattleMon(uint index) => Address("gBattleMons") + index * (uint)layout.Struct("BattlePokemon").Size;
        void WriteField(FieldAccess field, uint structAddress, uint value)
        {
            uint at = field.AddressIn(structAddress);
            switch (field.Field!.Size)
            {
                case 1: Memory.Write8(at, (byte)value); break;
                case 2: Memory.Write16(at, (ushort)value); break;
                default: Memory.Write32(at, value); break;
            }
        }
        void SetInBattle(bool value)
        {
            var field = layout.Access("Main", "inBattle");
            uint at = field.AddressIn(Address("gMain"));
            byte bit = (byte)(1 << field.Field!.BitShift);
            Memory.Write8(at, (byte)(value ? Memory.Read8(at) | bit : Memory.Read8(at) & ~bit));
        }
        uint Gimmick() => Memory.Read32(Address("gBattleStruct")) + (uint)layout.Struct("BattleStruct")["gimmick"].Offset;
        void StartBattle(uint heldItem)
        {
            Memory.Write32(Address("gBattleTypeFlags"), 0); // a wild single battle: no trainer slide, no link, no record
            Call("AllocateBattleResources");
            Assert.NotEqual(0u, Memory.Read32(Address("gBattleStruct")));
            SetInBattle(true);
            Memory.Write8(Address("gBattlersCount"), 2);
            Memory.Write8(Address("gAbsentBattlerFlags"), 0);
            Memory.Write8(Address("gBattlerPositions"), (byte)Id("B_POSITION_PLAYER_LEFT"));
            Memory.Write8(Address("gBattlerPositions") + 1, (byte)Id("B_POSITION_OPPONENT_LEFT"));
            Memory.Write32(Address("gBattlerPartyIndexes"), 0);
            Memory.Write32(Address("gBattleMainFunc"), 0);
            foreach (uint index in new uint[] { 0, 1 })
            {
                uint mon = Call("GetBattlerMon", index);
                Call("CreateMonWithIVsPersonality", mon, index == battler ? venusaur : Id("SPECIES_BULBASAUR"), 50, 0, 0);
                Call("PokemonToBattleMon", mon, BattleMon(index));
            }
            Memory.Write8(first.Party.CountAddress, 1);
            WriteField(layout.Access("BattlePokemon", "item"), BattleMon(battler), heldItem);
        }
        void StartSelection()
        {
            Call("AssignUsableGimmicks"); // the turn boundary the request follows
            Memory.Write32(Address("gBattleMainFunc"), Address("HandleTurnActionSelectionState") | 1);
            Memory.Write8(Address("gChosenActionByBattler") + battler, (byte)Id("B_ACTION_USE_MOVE"));
        }
        byte lastChoice = 0;
        first.Functions.Wrap("PrepareBufferDataTransfer", (call, next) =>
        {
            // The bytes the controller hands the engine (the recorded choice); the real transfer still runs.
            if (call.Argument(1) == Id("B_COMM_TO_ENGINE")) lastChoice = Memory.Read8(call.Argument(2) + 2);
            next();
        });
        void ChooseMove() => Call("BtlController_EmitTwoReturnValues", battler, Id("B_COMM_TO_ENGINE"), Id("B_ACTION_EXEC_SCRIPT"), 0 /* slot 0, target 0 */);
        uint heap = NativeMemory.Allocate(0x40000, "mega-evolution-proof-heap");
        Call("InitHeap", heap, 0x40000);
        uint save1 = NativeMemory.Allocate(layout.Struct("SaveBlock1").Size, "mega-proof-private-save1");
        uint save2 = NativeMemory.Allocate(layout.Struct("SaveBlock2").Size, "mega-proof-private-save2");
        Memory.Write32(Address("gSaveBlock1Ptr"), save1);
        Memory.Write32(Address("gSaveBlock2Ptr"), save2);
        uint playerName = save2 + (uint)layout.Struct("SaveBlock2")["playerName"].Offset;
        Memory.Write8(playerName, 0xBB); // A, pinned Expansion character ABI.
        Memory.Write8(playerName + 1, 0xFF); // Native mon creation requires a valid EOS-terminated identity.
        Call("SetBagItemsPointers");
        Assert.Equal(0u, Call("CheckBagHasItem", Id("ITEM_MEGA_RING"), 1));
        uint partySnapshot = NativeMemory.Allocate(layout.Struct("BattlePokemon").Size, "mega-proof-party-snapshot");
        uint Stat(uint mon, string name) => layout.Access("BattlePokemon", name).ReadUInt(mon);

        // Outside a battle nothing is asked of the game.
        SetInBattle(false);
        Assert.Equal(MegaEvolutionStatus.NotInBattle, first.MegaEvolution.Query(context, (int)battler).Status);
        Assert.Equal(MegaRequestState.Refused, first.MegaEvolution.Request(context, (int)battler).State);

        // Ordinary refusal: Venusaur without its Mega Stone has no Mega form, and nothing is joined to its move choice.
        StartBattle(heldItem: 0);
        StartSelection();
        var noStone = first.MegaEvolution.Query(context, (int)battler);
        Assert.Equal(MegaEvolutionStatus.NoMegaForm, noStone.Status);
        Assert.Equal(venusaur, noStone.TargetSpecies);
        var refused = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal((MegaRequestState.Refused, MegaEvolutionStatus.NoMegaForm), (refused.State, refused.Reason));
        ChooseMove();
        Assert.Equal(0u, lastChoice & Id("RET_GIMMICK"));
        Assert.Equal(MegaEvolutionStatus.InvalidBattler, first.MegaEvolution.Query(context, 2).Status);
        Call("FreeBattleResources");

        // Ordinary success: holding Venusaurite, requested when the turn's selection starts.
        StartBattle(heldItem: Id("ITEM_VENUSAURITE"));
        MegaEvolutionRequest? request = null;
        Action<ADMG101.ModApi.Guest.GuestContext> onSelection = selection => request ??= first.MegaEvolution.Request(selection, (int)battler);
        first.MegaEvolution.SelectionStarted += onSelection;
        StartSelection();
        first.MegaEvolution.SelectionStarted -= onSelection;
        Assert.NotNull(request);
        Assert.Equal(MegaRequestState.Pending, request.State);
        var eligible = first.MegaEvolution.Query(context, (int)battler);
        Assert.Equal((MegaEvolutionStatus.Eligible, venusaur, venusaurMega), (eligible.Status, eligible.Species, eligible.TargetSpecies));
        Assert.Equal(mega, layout.Access("BattleGimmickData", "usableGimmick").ReadElement(Gimmick(), (int)battler));
        var duplicate = second.MegaEvolution.Request(context, (int)battler); // a second mod's request for the same battler
        Assert.Equal((MegaRequestState.Refused, MegaEvolutionStatus.AlreadyRequested), (duplicate.State, duplicate.Reason));
        ChooseMove();
        Assert.Equal(MegaRequestState.Submitted, request.State);
        Assert.NotEqual(0u, lastChoice & Id("RET_GIMMICK"));
        Assert.False(request.Cancel()); // the battle owns a submitted choice
        var toActivate = layout.Access("BattleGimmickData", "toActivate");
        // Arrange the ordinary point after move selection: the other battler already confirmed its action,
        // this battler awaits the move-choice result. These state ordinals are the pinned battle_main.c local enum
        // STATE_WAIT_ACTION_CONFIRMED (5) and STATE_WAIT_ACTION_CASE_CHOSEN (3), not SDK activation controls.
        Memory.Write8(Address("gBattleCommunication") + (battler ^ 1), 5);
        Memory.Write8(Address("gBattleCommunication") + battler, 3);
        Memory.Write32(Address("gBattleControllerExecFlags"), 0);
        Call("HandleTurnActionSelectionState");
        Assert.NotEqual(0u, toActivate.ReadUInt(Gimmick()) & (1u << (int)battler));
        uint originalPartyMon = Call("GetBattlerMon", battler);
        uint originalDefense = Stat(BattleMon(battler), "defense");
        uint originalSpAttack = Stat(BattleMon(battler), "spAttack");
        Assert.NotEqual(0u, Call("TryActivateGimmick", battler));
        Assert.Equal((MegaRequestState.Completed, venusaurMega), (request.State, request.ResultSpecies));
        Assert.Equal(venusaurMega, layout.Access("BattlePokemon", "species").ReadUInt(BattleMon(battler)));
        Assert.True(Stat(BattleMon(battler), "defense") > originalDefense);
        Assert.True(Stat(BattleMon(battler), "spAttack") > originalSpAttack);
        Assert.Equal(originalPartyMon, Call("GetBattlerMon", battler));
        Call("PokemonToBattleMon", originalPartyMon, partySnapshot);
        Assert.Equal(venusaurMega, Stat(partySnapshot, "species"));
        Assert.Equal(Stat(BattleMon(battler), "defense"), Stat(partySnapshot, "defense"));
        Assert.Equal(Stat(BattleMon(battler), "spAttack"), Stat(partySnapshot, "spAttack"));
        Assert.Equal(mega, Call("GetActiveGimmick", battler));
        Assert.NotEqual(0u, Call("IsBattlerMegaEvolved", battler));
        Assert.Equal(Address("BattleScript_MegaEvolution"), Memory.Read32(Address("gBattlescriptCurrInstr")));
        Assert.Equal(Address("RunBattleScriptCommands") & ~1u, Memory.Read32(Address("gBattleMainFunc")) & ~1u);
        Assert.Equal(0u, toActivate.ReadUInt(Gimmick()) & (1u << (int)battler));
        // Refused once used: the trainer has Mega Evolved this battle.
        var again = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal((MegaRequestState.Refused, MegaEvolutionStatus.AlreadyUsedByTrainer), (again.State, again.Reason));
        Call("FreeBattleResources");

        // Cleanup: a turn that passes without the move choice or without activation ends the request; so does the battle's end.
        StartBattle(heldItem: Id("ITEM_VENUSAURITE"));
        StartSelection();
        var notChosen = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal(MegaRequestState.Pending, notChosen.State);
        StartSelection(); // the next turn starts; the battler never chose a move
        Assert.Equal((MegaRequestState.Cancelled, MegaRequestCancellation.NotSelected), (notChosen.State, notChosen.Cancellation));
        var notActivated = first.MegaEvolution.Request(context, (int)battler);
        ChooseMove();
        Assert.Equal(MegaRequestState.Submitted, notActivated.State);
        WriteField(toActivate, Gimmick(), 0); // the engine dropped the choice (a partner's cancel clears the bit)
        StartSelection();
        Assert.Equal((MegaRequestState.Cancelled, MegaRequestCancellation.NotActivated), (notActivated.State, notActivated.Cancellation));
        Assert.Equal(venusaur, layout.Access("BattlePokemon", "species").ReadUInt(BattleMon(battler)));
        var withdrawn = first.MegaEvolution.Request(context, (int)battler);
        Assert.True(withdrawn.Cancel());
        Assert.Equal((MegaRequestState.Cancelled, MegaRequestCancellation.Withdrawn), (withdrawn.State, withdrawn.Cancellation));
        ChooseMove();
        Assert.Equal(0u, lastChoice & Id("RET_GIMMICK")); // a withdrawn request joins nothing
        var open = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal(MegaRequestState.Pending, open.State);
        Call("FreeBattleResources");
        Assert.Equal((MegaRequestState.Cancelled, MegaRequestCancellation.BattleEnded), (open.State, open.Cancellation));

        // The AI's path: an opponent with AI (a trainer's, a smart wild Pokémon's) and the player's partner submit their move through
        // SetFinalChosenTarget, into which build 46 inlines BtlController_EmitTwoReturnValues and PrepareBufferDataTransfer.
        // The AI chose slot 0 against the player and decided against Mega Evolving itself, so only the request can add it.
        StartBattle(heldItem: Id("ITEM_VENUSAURITE"));
        StartSelection();
        var aiRequest = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal(MegaRequestState.Pending, aiRequest.State);
        uint aiData = Memory.Read32(Address("gAiBattleData"));
        Assert.NotEqual(0u, aiData);
        Memory.Write8(layout.Access("AiBattleData", "chosenMoveIndex").ElementAddress(aiData, (int)battler), 0);
        Memory.Write8(layout.Access("AiBattleData", "chosenTarget").ElementAddress(aiData, (int)battler), 0);
        var aiUsing = layout.Access("AiBattleData", "aiUsingGimmick");
        uint aiUsingAt = aiUsing.AddressIn(aiData);
        Memory.Write8(aiUsingAt, (byte)(Memory.Read8(aiUsingAt) & ~(((1 << aiUsing.Field!.BitCount) - 1) << aiUsing.Field.BitShift)));
        Call("SetFinalChosenTarget", battler, 0);
        Assert.Equal(MegaRequestState.Submitted, aiRequest.State);
        // The function marked the battler itself; with that mark cleared, the engine marks it again only from the RET_GIMMICK it
        // reads in the returned choice.
        Assert.NotEqual(0u, toActivate.ReadUInt(Gimmick()) & (1u << (int)battler));
        WriteField(toActivate, Gimmick(), toActivate.ReadUInt(Gimmick()) & ~(1u << (int)battler));
        Memory.Write8(Address("gBattleCommunication") + (battler ^ 1), 5);
        Memory.Write8(Address("gBattleCommunication") + battler, 3);
        Memory.Write32(Address("gBattleControllerExecFlags"), 0);
        Call("HandleTurnActionSelectionState");
        Assert.NotEqual(0u, toActivate.ReadUInt(Gimmick()) & (1u << (int)battler));
        Assert.NotEqual(0u, Call("TryActivateGimmick", battler));
        Assert.Equal((MegaRequestState.Completed, venusaurMega), (aiRequest.State, aiRequest.ResultSpecies));
        Assert.Equal(venusaurMega, Stat(BattleMon(battler), "species"));
        Assert.Equal(mega, Call("GetActiveGimmick", battler));
        Assert.Equal(Address("BattleScript_MegaEvolution"), Memory.Read32(Address("gBattlescriptCurrInstr")));
        Call("FreeBattleResources");

        // The ordinary player's path requires the key item; a Mega Stone alone is insufficient.
        battler = 0;
        StartBattle(heldItem: Id("ITEM_VENUSAURITE"));
        StartSelection();
        Assert.Equal(MegaEvolutionStatus.MissingKeyItem, first.MegaEvolution.Query(context, (int)battler).Status);
        var missingRing = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal((MegaRequestState.Refused, MegaEvolutionStatus.MissingKeyItem), (missingRing.State, missingRing.Reason));
        ChooseMove();
        Assert.Equal(0u, lastChoice & Id("RET_GIMMICK"));
        Assert.Equal(venusaur, Stat(BattleMon(battler), "species"));
        Call("FreeBattleResources");

        // Add the actual Mega Ring to the normal key-item pocket through the real bag API.
        Assert.NotEqual(0u, Call("AddBagItem", Id("ITEM_MEGA_RING"), 1));
        Assert.NotEqual(0u, Call("CheckBagHasItem", Id("ITEM_MEGA_RING"), 1));
        StartBattle(heldItem: Id("ITEM_VENUSAURITE"));
        StartSelection();
        Assert.Equal(MegaEvolutionStatus.Eligible, first.MegaEvolution.Query(context, (int)battler).Status);
        var playerRequest = first.MegaEvolution.Request(context, (int)battler);
        Assert.Equal(MegaRequestState.Pending, playerRequest.State);
        originalPartyMon = Call("GetBattlerMon", battler);
        Assert.Equal(first.Party.Address, originalPartyMon);
        originalDefense = Stat(BattleMon(battler), "defense");
        originalSpAttack = Stat(BattleMon(battler), "spAttack");
        ChooseMove();
        Assert.Equal(MegaRequestState.Submitted, playerRequest.State);
        Assert.NotEqual(0u, lastChoice & Id("RET_GIMMICK"));
        Memory.Write8(Address("gBattleCommunication") + (battler ^ 1), 5);
        Memory.Write8(Address("gBattleCommunication") + battler, 3);
        Memory.Write32(Address("gBattleControllerExecFlags"), 0);
        Call("HandleTurnActionSelectionState");
        Assert.NotEqual(0u, toActivate.ReadUInt(Gimmick()) & (1u << (int)battler));
        Assert.NotEqual(0u, Call("TryActivateGimmick", battler));
        Assert.Equal((MegaRequestState.Completed, venusaurMega), (playerRequest.State, playerRequest.ResultSpecies));
        Assert.Equal(venusaurMega, Stat(BattleMon(battler), "species"));
        Assert.True(Stat(BattleMon(battler), "defense") > originalDefense);
        Assert.True(Stat(BattleMon(battler), "spAttack") > originalSpAttack);
        Assert.Equal(originalPartyMon, Call("GetBattlerMon", battler));
        Call("PokemonToBattleMon", originalPartyMon, partySnapshot);
        Assert.Equal(venusaurMega, Stat(partySnapshot, "species"));
        Assert.Equal(Stat(BattleMon(battler), "defense"), Stat(partySnapshot, "defense"));
        Assert.Equal(Stat(BattleMon(battler), "spAttack"), Stat(partySnapshot, "spAttack"));
        Assert.Equal(mega, Call("GetActiveGimmick", battler));
        Assert.NotEqual(0u, Call("IsBattlerMegaEvolved", battler));
        Assert.Equal(Address("BattleScript_MegaEvolution"), Memory.Read32(Address("gBattlescriptCurrInstr")));
        Assert.Equal(Address("RunBattleScriptCommands") & ~1u, Memory.Read32(Address("gBattleMainFunc")) & ~1u);
        Assert.Equal(0u, toActivate.ReadUInt(Gimmick()) & (1u << (int)battler));
        Call("FreeBattleResources");
        Assert.Equal(0u, Memory.Read32(Address("gBattleStruct")));
        SetInBattle(false);
        Assert.Equal(MegaEvolutionStatus.NotInBattle, second.MegaEvolution.Query(context, (int)battler).Status);
        Memory.Write32(Address("gBattleMainFunc"), 0);
    }
}
