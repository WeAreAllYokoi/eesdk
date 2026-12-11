using System.Text.Json;
using ADMG101.Modding.Descriptors;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyBattleGimmicks(ExpansionGame game, ExpansionGame other, GuestContext context, string work)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint Address(string name) => game.Symbols.Address(name);
        var layout = game.Layout;
        uint Mon(uint battler) => Address("gBattleMons") + battler * (uint)layout.Struct("BattlePokemon").Size;
        uint Stat(uint battler, string field) => layout.Access("BattlePokemon", field).ReadUInt(Mon(battler));
        void Write(string type, string field, uint address, uint value)
        {
            var access = layout.Access(type, field);
            if (access.Field!.IsBitField)
            {
                uint at = access.AddressIn(address);
                uint original = access.Field.Size switch { 1 => Memory.Read8(at), 2 => Memory.Read16(at), _ => Memory.Read32(at) };
                uint mask = ((1u << access.Field.BitCount) - 1) << access.Field.BitShift;
                value = (original & ~mask) | ((value << access.Field.BitShift) & mask);
            }
            switch (access.Field!.Size)
            {
                case 1: Memory.Write8(access.AddressIn(address), (byte)value); break;
                case 2: Memory.Write16(access.AddressIn(address), (ushort)value); break;
                default: Memory.Write32(access.AddressIn(address), value); break;
            }
        }
        uint heap = NativeMemory.Allocate(0x40000, "battle-gimmick-proof-heap");
        Call("InitHeap", heap, 0x40000);
        uint save1 = NativeMemory.Allocate(layout.Struct("SaveBlock1").Size, "gimmick-private-save1");
        uint save2 = NativeMemory.Allocate(layout.Struct("SaveBlock2").Size, "gimmick-private-save2");
        Memory.Write32(Address("gSaveBlock1Ptr"), save1); Memory.Write32(Address("gSaveBlock2Ptr"), save2);
        uint playerName = save2 + (uint)layout.Struct("SaveBlock2")["playerName"].Offset;
        Memory.Write8(playerName, 0xBB); Memory.Write8(playerName + 1, 0xFF);
        Call("SetBagItemsPointers");
        game.Config.Configure("B_FLAG_DYNAMAX_BATTLE", 1u);
        game.Config.Configure("B_FLAG_TERA_ORB_CHARGED", 1u);
        ushort dynamaxFlag = game.Config.SlotOf("B_FLAG_DYNAMAX_BATTLE");
        ushort chargeFlag = game.Config.SlotOf("B_FLAG_TERA_ORB_CHARGED");
        game.Flags.Set(context, dynamaxFlag); game.Flags.Set(context, chargeFlag);
        uint word = NativeMemory.Allocate(4, "gimmick-mon-data-value");
        void SetData(uint mon, string field, uint value)
        {
            Memory.Write32(word, value);
            Call("SetMonData", mon, Id(field), word);
        }
        var battleField = layout.Access("Main", "inBattle");
        uint battleByte = battleField.AddressIn(Address("gMain"));
        byte battleMask = (byte)(1 << battleField.Field!.BitShift);
        uint gimmickData() => Memory.Read32(Address("gBattleStruct")) + (uint)layout.Struct("BattleStruct")["gimmick"].Offset;
        uint lastChoice = 0;
        game.Functions.Wrap("PrepareBufferDataTransfer", (call, next) =>
        {
            if (call.Argument(1) == Id("B_COMM_TO_ENGINE")) lastChoice = Memory.Read8(call.Argument(2) + 2);
            next();
        });
        var cases = new List<object>();
        foreach (var kind in new[] { BattleGimmick.UltraBurst, BattleGimmick.ZMove, BattleGimmick.Dynamax,
            BattleGimmick.Gigantamax, BattleGimmick.Terastallization, BattleGimmick.PrimalReversion })
        foreach (uint battler in new uint[] { 0, 1 })
        {
            string speciesName = kind switch { BattleGimmick.UltraBurst => "SPECIES_NECROZMA_DUSK_MANE",
                BattleGimmick.Gigantamax => "SPECIES_CHARIZARD", BattleGimmick.PrimalReversion => "SPECIES_GROUDON",
                _ => "SPECIES_BULBASAUR" };
            string? itemName = kind switch { BattleGimmick.UltraBurst => "ITEM_ULTRANECROZIUM_Z",
                BattleGimmick.ZMove => "ITEM_NORMALIUM_Z", BattleGimmick.PrimalReversion => "ITEM_RED_ORB", _ => null };
            uint baseMove = Id(kind == BattleGimmick.Gigantamax ? "MOVE_EMBER" : "MOVE_TACKLE");
            Memory.Write32(Address("gBattleTypeFlags"), 0);
            Call("AllocateBattleResources");
            try
            {
                Memory.Write8(battleByte, (byte)(Memory.Read8(battleByte) | battleMask));
                Memory.Write8(Address("gBattlersCount"), 2); Memory.Write8(Address("gAbsentBattlerFlags"), 0);
                Memory.Write8(Address("gBattlerPositions"), (byte)Id("B_POSITION_PLAYER_LEFT"));
                Memory.Write8(Address("gBattlerPositions") + 1, (byte)Id("B_POSITION_OPPONENT_LEFT"));
                Memory.Write32(Address("gBattlerPartyIndexes"), 0);
                Memory.Write32(Address("gBattleMainFunc"), 0);
                foreach (uint index in new uint[] { 0, 1 })
                {
                    uint partyMon = Call("GetBattlerMon", index);
                    Call("CreateMonWithIVsPersonality", partyMon, Id(index == battler ? speciesName : "SPECIES_BULBASAUR"), 50, 0, 0);
                    if (index == battler)
                    {
                        SetData(partyMon, "MON_DATA_HELD_ITEM", itemName is null ? 0 : Id(itemName));
                        SetData(partyMon, "MON_DATA_DYNAMAX_LEVEL", 0);
                        SetData(partyMon, "MON_DATA_GIGANTAMAX_FACTOR", kind == BattleGimmick.Gigantamax ? 1u : 0u);
                        SetData(partyMon, "MON_DATA_TERA_TYPE", Id("TYPE_FIRE"));
                        Call("SetMonMoveSlot", partyMon, baseMove, 0);
                    }
                    Call("PokemonToBattleMon", partyMon, Mon(index));
                }
                Memory.Write8(game.Party.CountAddress, 1);
                uint originalMon = Call("GetBattlerMon", battler);
                uint originalSpecies = Stat(battler, "species"), originalMaxHp = Stat(battler, "maxHP");
                BattleGimmickRequest request;
                if (kind == BattleGimmick.PrimalReversion)
                {
                    SetData(originalMon, "MON_DATA_HELD_ITEM", 0);
                    Call("PokemonToBattleMon", originalMon, Mon(battler));
                    Assert.Equal(BattleGimmickStatus.NoFormChangeTarget, game.BattleGimmicks.Query(context, (int)battler, kind).Status);
                    SetData(originalMon, "MON_DATA_HELD_ITEM", Id("ITEM_RED_ORB"));
                    Call("PokemonToBattleMon", originalMon, Mon(battler));
                    Assert.True(game.BattleGimmicks.Query(context, (int)battler, kind).IsEligible);
                    request = game.BattleGimmicks.ObservePrimalReversion(context, (int)battler);
                    Assert.Equal(BattleGimmickStatus.AlreadyRequested, other.BattleGimmicks.ObservePrimalReversion(context, (int)battler).Reason);
                    Assert.Equal(BattleGimmickRequestState.Pending, request.State);
                    uint battle = Memory.Read32(Address("gBattleStruct"));
                    uint events = battle + (uint)layout.Struct("BattleStruct")["eventState"].Offset;
                    Write("EventStates", "switchIn", events, Id("SWITCH_IN_EVENTS_FIRST_BLOCK"));
                    Write("EventStates", "battlerSwitchIn", events, Id("FIRST_EVENT_BLOCK_GENERAL_ABILITIES"));
                    Write("BattleStruct", "switchInBattlerCounter", battle, 0);
                    Memory.Write8(Address("gBattlersBySpeed"), (byte)battler);
                    Memory.Write8(Address("gBattlersBySpeed") + 1, (byte)(battler ^ 1));
                    Assert.NotEqual(0u, Call("DoSwitchInEvents")); // Actual automatic stage, not a direct activation substitute.
                    Assert.Equal(Id("SPECIES_GROUDON_PRIMAL"), request.ResultSpecies);
                    Assert.Equal(Address("BattleScript_PrimalReversion"), Memory.Read32(Address("gBattlescriptCurrInstr")));
                }
                else
                {
                    string keyItem = kind switch { BattleGimmick.UltraBurst or BattleGimmick.ZMove => "ITEM_Z_POWER_RING",
                        BattleGimmick.Dynamax or BattleGimmick.Gigantamax => "ITEM_DYNAMAX_BAND", _ => "ITEM_TERA_ORB" };
                    if (battler == 0)
                    {
                        if (Call("CheckBagHasItem", Id(keyItem), 1) != 0) Call("RemoveBagItem", Id(keyItem), 1);
                        Assert.Equal(BattleGimmickStatus.MissingKeyItem, game.BattleGimmicks.Request(context, 0, kind).Reason);
                        Assert.NotEqual(0u, Call("AddBagItem", Id(keyItem), 1));
                        Assert.NotEqual(0u, Call("CheckBagHasItem", Id(keyItem), 1));
                        if (kind is BattleGimmick.Dynamax or BattleGimmick.Gigantamax)
                        {
                            game.Flags.Clear(context, dynamaxFlag);
                            Assert.False(game.BattleGimmicks.Query(context, 0, kind).IsEligible);
                            game.Flags.Set(context, dynamaxFlag);
                        }
                        if (kind == BattleGimmick.Terastallization)
                        {
                            game.Flags.Clear(context, chargeFlag);
                            Assert.False(game.BattleGimmicks.Query(context, 0, kind).IsEligible);
                            game.Flags.Set(context, chargeFlag);
                        }
                    }
                    Call("AssignUsableGimmicks");
                    Memory.Write32(Address("gBattleMainFunc"), Address("HandleTurnActionSelectionState") | 1);
                    Memory.Write8(Address("gChosenActionByBattler") + battler, (byte)Id("B_ACTION_USE_MOVE"));
                    if (kind is BattleGimmick.Dynamax or BattleGimmick.Gigantamax or BattleGimmick.Terastallization)
                    {
                        // Wild Pokémon can't Dynamax or Terastallize; a trainer's can
                        Assert.Equal(battler == 0, game.BattleGimmicks.Query(context, (int)battler, kind).IsEligible);
                        Memory.Write32(Address("gBattleTypeFlags"), Id("BATTLE_TYPE_TRAINER"));
                    }
                    if (kind == BattleGimmick.Gigantamax)
                    {
                        SetData(originalMon, "MON_DATA_GIGANTAMAX_FACTOR", 0);
                        Assert.Equal(BattleGimmickStatus.NoGigantamaxForm, game.BattleGimmicks.Query(context, (int)battler, kind).Status);
                        SetData(originalMon, "MON_DATA_GIGANTAMAX_FACTOR", 1);
                    }
                    if (kind == BattleGimmick.ZMove)
                    {
                        Call("SetMonMoveSlot", originalMon, Id("MOVE_EMBER"), 0);
                        Call("PokemonToBattleMon", originalMon, Mon(battler));
                        Assert.Equal(BattleGimmickStatus.NoCompatibleMove, game.BattleGimmicks.Query(context, (int)battler, kind).Status);
                        Call("SetMonMoveSlot", originalMon, baseMove, 0);
                        Call("PokemonToBattleMon", originalMon, Mon(battler));
                    }
                    var eligible = game.BattleGimmicks.Query(context, (int)battler, kind);
                    Assert.True(eligible.IsEligible, kind + ": " + eligible.Status);
                    request = game.BattleGimmicks.Request(context, (int)battler, kind);
                    Assert.Equal(BattleGimmickRequestState.Pending, request.State);
                    Assert.Equal(BattleGimmickStatus.AlreadyRequested, other.BattleGimmicks.Request(context, (int)battler, kind).Reason);
                    lastChoice = 0;
                    if (battler == 0)
                        Call("BtlController_EmitTwoReturnValues", battler, Id("B_COMM_TO_ENGINE"), Id("B_ACTION_EXEC_SCRIPT"), (battler ^ 1) << 8);
                    else
                    {
                        // The opponent's move comes from its AI, as a trainer's does: SetFinalChosenTarget submits the AI's choice (slot 0,
                        // the player as target), with BtlController_EmitTwoReturnValues inlined in build 46. The AI decided against the
                        // gimmick itself, so only the request can add it.
                        uint ai = Memory.Read32(Address("gAiBattleData"));
                        Assert.NotEqual(0u, ai);
                        Memory.Write8(layout.Access("AiBattleData", "chosenMoveIndex").ElementAddress(ai, (int)battler), 0);
                        Memory.Write8(layout.Access("AiBattleData", "chosenTarget").ElementAddress(ai, (int)battler), (byte)(battler ^ 1));
                        Write("AiBattleData", "aiUsingGimmick", ai, 0);
                        Call("SetFinalChosenTarget", battler, 0);
                        // PrepareBufferDataTransfer is inlined there too, so the choice is proved by the engine below: with the
                        // function's own toActivate mark cleared, HandleTurnActionSelectionState marks the battler only from the
                        // RET_GIMMICK it reads in the returned choice.
                        var mark = layout.Access("BattleGimmickData", "toActivate");
                        Assert.NotEqual(0u, mark.ReadUInt(gimmickData()) & (1u << (int)battler));
                        Memory.Write8(mark.AddressIn(gimmickData()), (byte)(mark.ReadUInt(gimmickData()) & ~(1u << (int)battler)));
                    }
                    Assert.Equal(BattleGimmickRequestState.Submitted, request.State);
                    if (battler == 0) Assert.NotEqual(0u, lastChoice & Id("RET_GIMMICK"));
                    Memory.Write8(Address("gBattleCommunication") + (battler ^ 1), 5);
                    Memory.Write8(Address("gBattleCommunication") + battler, 3);
                    Memory.Write32(Address("gBattleControllerExecFlags"), 0);
                    Memory.Write32(Address("gBattleTypeFlags"), 0); // the engine's turn needs no trainer
                    Call("HandleTurnActionSelectionState");
                    Assert.NotEqual(0u, layout.Access("BattleGimmickData", "toActivate").ReadUInt(gimmickData()) & (1u << (int)battler));
                    Assert.NotEqual(0u, Call("TryActivateGimmick", battler));
                    if (kind == BattleGimmick.UltraBurst)
                    {
                        Assert.Equal(Id("SPECIES_NECROZMA_ULTRA"), request.ResultSpecies);
                        Assert.Equal(Address("BattleScript_UltraBurst"), Memory.Read32(Address("gBattlescriptCurrInstr")));
                    }
                    if (kind == BattleGimmick.ZMove)
                    {
                        Assert.Equal(eligible.ResultMove, request.ResultMove);
                        Assert.NotEqual(0u, request.ResultMove); Assert.NotEqual(baseMove, request.ResultMove);
                        uint info = Address("gMovesInfo") + baseMove * (uint)layout.Struct("MoveInfo").Size;
                        Assert.True(Call("GetZMovePower", baseMove) > layout.Access("MoveInfo", "power").ReadUInt(info));
                    }
                    if (kind is BattleGimmick.Dynamax or BattleGimmick.Gigantamax)
                    {
                        Assert.Equal(Address("BattleScript_DynamaxBegins"), Memory.Read32(Address("gBattlescriptCurrInstr")));
                        uint dyna = Memory.Read32(Address("gBattleStruct")) + (uint)layout.Struct("BattleStruct")["dynamax"].Offset;
                        Assert.True(layout.Access("DynamaxData", "dynamaxTurns").ReadElement(dyna, (int)battler) > 0);
                        // Actual HP calculation consumer used by BS_UpdateDynamax, without running its healthbox renderer.
                        if (kind == BattleGimmick.Dynamax) Call("RecalcBattlerStats", battler, originalMon, 1);
                        Assert.True(Stat(battler, "maxHP") > originalMaxHp);
                        if (kind == BattleGimmick.Gigantamax)
                        {
                            Assert.NotEqual(0u, Call("IsGigantamaxed", battler));
                            Assert.Equal(Id("SPECIES_CHARIZARD_GMAX"), request.ResultSpecies);
                            Assert.Equal(Id("MOVE_G_MAX_WILDFIRE"), Call("GetMaxMove", battler, baseMove));
                        }
                        else Assert.Equal(Id("MOVE_MAX_STRIKE"), Call("GetMaxMove", battler, baseMove));
                    }
                    if (kind == BattleGimmick.Terastallization)
                    {
                        Assert.Equal(Address("BattleScript_Terastallization"), Memory.Read32(Address("gBattlescriptCurrInstr")));
                        uint types = NativeMemory.Allocate(12, "tera-types-proof");
                        Call("GetBattlerTypes", battler, 0, types);
                        Assert.Equal(Id("TYPE_FIRE"), Memory.Read32(types));
                        Assert.Equal(Id("TYPE_FIRE"), request.ResultType);
                        if (battler == 0) Assert.False(game.Flags.Get(context, chargeFlag));
                    }
                }
                Assert.Equal(BattleGimmickRequestState.Completed, request.State);
                Assert.Equal(Stat(battler, "species"), request.ResultSpecies);
                Assert.Equal(originalMon, Call("GetBattlerMon", battler));
                Assert.False(request.Cancel());
                cases.Add(new { gimmick = kind.ToString(), battler, originalSpecies, resultSpecies = request.ResultSpecies,
                    resultMove = request.ResultMove, originalMaxHp, maxHp = Stat(battler, "maxHP"), state = request.State.ToString() });
                if (kind is BattleGimmick.Dynamax or BattleGimmick.Gigantamax)
                {
                    Call("UndoDynamax", battler);
                    Assert.Equal(Id("GIMMICK_NONE"), Call("GetActiveGimmick", battler));
                    Assert.Equal(originalMaxHp, Call("GetMonData2", originalMon, Id("MON_DATA_MAX_HP")));
                }
            }
            finally
            {
                Call("FreeBattleResources");
                Memory.Write8(battleByte, (byte)(Memory.Read8(battleByte) & ~battleMask));
                Memory.Write32(Address("gBattleMainFunc"), 0);
            }
            Assert.Equal(0u, Memory.Read32(Address("gBattleStruct")));
        }
        File.WriteAllText(Path.Combine(work, "worker-output", "battle-gimmicks-native.json"),
            JsonSerializer.Serialize(new { status = "PASS", activationStage = true, fullAnimationOrAttackResolution = false, cases },
                new JsonSerializerOptions { WriteIndented = true }));
    }
}
