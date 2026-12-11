using System.Reflection;
using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Guest;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class BattleGimmickTests
{
    private const uint RootAddress = 0x0203C000, Mons = 0x0203D000, Main = FakeGame.Main, Battle = 0x0203C100, AiData = 0x0203C200;

    // SetFinalChosenTarget as build 46 compiles it: BtlController_EmitTwoReturnValues is inlined, so its emit is recorded here and
    // never reaches the wrapped function. RET_GIMMICK goes out, and the battler is marked in toActivate, only when the gimmick is
    // usable and the battler's gAiBattleData->aiUsingGimmick bit is set.
    private static readonly string SetFinalChosenTarget =
        $"uint bit = 1u << (int)ctx.R0; uint slot = Memory.Read8({AiData}u + ctx.R0); " +
        $"if (Memory.Read8({Battle}u + ctx.R0) != 0 && (Memory.Read8({AiData}u + 4) & bit) != 0) " +
        $"{{ Memory.Write8({Battle}u + 4, (byte)(Memory.Read8({Battle}u + 4) | bit)); Seen[4] = slot | 128; }} " +
        $"else {{ Memory.Write8({AiData}u + 4, (byte)(Memory.Read8({AiData}u + 4) & ~bit)); Seen[4] = slot; }}";

    [Fact]
    public void ASwitchingCallbacksDefaultAnswerLeavesTheDecisionToTheGame()
    {
        Assert.Equal(BattleAiSwitchDecision.NativeRules, default);
        Assert.Equal(-1, default(BattleAiSwitchDecision).Slot);
        Assert.Equal(6, BattleAiSwitchDecision.SwitchToBest.Slot);
        Assert.Equal(0, BattleAiSwitchDecision.SwitchTo(0).Slot);
        Assert.NotEqual(BattleAiSwitchDecision.NativeRules, BattleAiSwitchDecision.SwitchTo(0));
    }

    [Fact]
    public void NativeSelectionKindsShareMegaOwnershipAndCompleteAtTheirActualActivationBoundary()
    {
        WithBattle("battle_gimmick_fixture", (context, first, second, native, layout, reset, call) =>
        {
            foreach (var kind in new[] { BattleGimmick.UltraBurst, BattleGimmick.ZMove, BattleGimmick.Dynamax, BattleGimmick.Gigantamax, BattleGimmick.Terastallization })
            {
                reset(); call("AssignUsableGimmicks");
                Assert.True(first.BattleGimmicks.Query(context, 0, kind).IsEligible);
                var request = first.BattleGimmicks.Request(context, 0, kind);
                Assert.Equal(BattleGimmickRequestState.Pending, request.State);
                Assert.Equal(MegaEvolutionStatus.AlreadyRequested, second.MegaEvolution.Request(context, 0).Reason);
                call("BtlController_EmitTwoReturnValues", [0, 1, 10, 0]);
                Assert.Equal(BattleGimmickRequestState.Submitted, request.State);
                Assert.NotEqual(0u, native.Seen[2] & 128);
                call("TryActivateGimmick", 0);
                Assert.Equal(BattleGimmickRequestState.Completed, request.State);
                Assert.Equal(300u, request.ResultSpecies);
                if (kind == BattleGimmick.ZMove) Assert.Equal(777u, request.ResultMove);
                if (kind == BattleGimmick.Terastallization) Assert.Equal(42u, request.ResultType);
                call("FreeBattleResources");
            }
            reset();
            var mega = first.MegaEvolution.Request(context, 0);
            Assert.Equal(BattleGimmickStatus.AlreadyRequested, second.BattleGimmicks.Request(context, 0, BattleGimmick.UltraBurst).Reason);
            Assert.True(mega.Cancel());
            var primal = first.BattleGimmicks.ObservePrimalReversion(context, 0);
            call("AssignUsableGimmicks"); call("AssignUsableGimmicks");
            Assert.Equal(BattleGimmickRequestState.Pending, primal.State);
            call("TryPrimalReversion", 0);
            Assert.Equal(BattleGimmickRequestState.Completed, primal.State);
            reset(); native.Seen[3] = 0;
            Assert.Equal(BattleGimmickStatus.NoCompatibleMove, first.BattleGimmicks.Request(context, 0, BattleGimmick.ZMove).Reason);
            reset();
            var pending = first.BattleGimmicks.Request(context, 0, BattleGimmick.Dynamax);
            call("FreeBattleResources");
            Assert.Equal(BattleGimmickCancellation.BattleEnded, pending.Cancellation);
            reset();
            return first.BattleGimmicks.Request(context, 0, BattleGimmick.Terastallization);
        });
    }

    // The AI (an opponent trainer, smart wild Pokémon, roamer, Safari, or the player's partner) submits its move through
    // SetFinalChosenTarget, which build 46 compiles with the emit inlined: the request joins there or is refused there.
    [Fact]
    public void AiChosenMovesJoinTheRequestThroughSetFinalChosenTarget()
    {
        WithBattle("battle_gimmick_ai_fixture", (context, first, _, native, layout, reset, call) =>
        {
            foreach (var kind in new[] { BattleGimmick.MegaEvolution, BattleGimmick.UltraBurst, BattleGimmick.ZMove, BattleGimmick.Dynamax, BattleGimmick.Terastallization })
            {
                reset(); call("AssignUsableGimmicks");
                Memory.Write8(AiData, 0); // the AI chose slot 0, and its own gimmick decision was no
                var request = first.BattleGimmicks.Request(context, 0, kind);
                Assert.Equal(BattleGimmickRequestState.Pending, request.State);
                call("SetFinalChosenTarget", 0, 0);
                Assert.Equal((kind, BattleGimmickRequestState.Submitted), (kind, request.State));
                Assert.Equal(128u, native.Seen[4]);
                Assert.Equal(1u, Memory.Read8(Battle + 4) & 1u);
                call("TryActivateGimmick", 0);
                Assert.Equal(BattleGimmickRequestState.Completed, request.State);
                if (kind == BattleGimmick.ZMove) Assert.Equal(777u, request.ResultMove);
                call("FreeBattleResources");
            }

            // A Z-Move request names a slot; the AI chose another, so the request is refused at the choice and the AI's move goes as chosen
            reset(); call("AssignUsableGimmicks");
            Memory.Write8(AiData, 2);
            var zMove = first.BattleGimmicks.Request(context, 0, BattleGimmick.ZMove);
            call("SetFinalChosenTarget", 0, 0);
            Assert.Equal((BattleGimmickRequestState.Refused, BattleGimmickStatus.NoCompatibleMove), (zMove.State, zMove.Reason));
            Assert.Equal(2u, native.Seen[4]);

            // The rules changed between the request and the choice: refused when the AI submits, not left pending until the battle ends
            reset(); call("AssignUsableGimmicks");
            var mega = first.MegaEvolution.Request(context, 0);
            native.Seen[0] = 0;
            call("SetFinalChosenTarget", 0, 0);
            Assert.Equal((MegaRequestState.Refused, MegaEvolutionStatus.BlockedByBattleState), (mega.State, mega.Reason));
            Assert.Equal(0u, native.Seen[4] & 128);
            Assert.Equal(0u, Memory.Read8(AiData + 4) & 1u);
            reset();
            return null;
        });
    }

    private delegate BattleGimmickRequest? BattleBody(GuestContext context, ExpansionGame first, ExpansionGame second, SyntheticGame native,
        SdkLayout layout, Action reset, Call call);

    private delegate void Call(string name, params uint[] args);

    private static void WithBattle(string fixture, BattleBody body)
    {
        string[] functions = ["CanActivateGimmick", "HasTrainerUsedGimmick", "GetActiveGimmick", "GetBattleFormChangeTargetSpecies",
            "GetBattlerAbility", "CheckBagHasItem", "AssignUsableGimmicks", "TryActivateGimmick", "BtlController_EmitTwoReturnValues",
            "FreeBattleResources", "HandleTurnActionSelectionState", "ADMG_SelectBattleGimmick", "GetUsableZMove", "TryPrimalReversion",
            "IsGigantamaxed", "GetBattlerTeraType", "ADMG_CanPrimalRevert", "ADMG_CanGigantamax", "SetFinalChosenTarget", "SetAIUsingGimmick"];
        var constants = new Dictionary<string, uint> {
            ["GIMMICK_NONE"] = 0, ["GIMMICK_MEGA"] = 11, ["GIMMICK_ULTRA_BURST"] = 13, ["GIMMICK_Z_MOVE"] = 17,
            ["GIMMICK_DYNAMAX"] = 19, ["GIMMICK_TERA"] = 23, ["B_COMM_TO_ENGINE"] = 1,
            ["B_ACTION_USE_MOVE"] = 0, ["B_ACTION_EXEC_SCRIPT"] = 10, ["RET_GIMMICK"] = 128,
            ["FORM_CHANGE_BATTLE_MEGA_EVOLUTION_ITEM"] = 41, ["FORM_CHANGE_BATTLE_MEGA_EVOLUTION_MOVE"] = 43,
            ["FORM_CHANGE_BATTLE_ULTRA_BURST"] = 47, ["FORM_CHANGE_BATTLE_GIGANTAMAX"] = 53,
            ["FORM_CHANGE_BATTLE_PRIMAL_REVERSION"] = 59, ["FORM_CHANGE_BATTLE_TERASTALLIZATION"] = 61,
            ["BATTLE_TYPE_LINK"] = 2, ["BATTLE_TYPE_MULTI"] = 4, ["BATTLE_TYPE_RECORDED"] = 8, ["USE_GIMMICK"] = 1,
            ["B_POSITION_PLAYER_LEFT"] = 0, ["B_POSITION_PLAYER_RIGHT"] = 2 };
        var signatures = new Dictionary<string, string> {
            ["CanActivateGimmick"] = "(u32,u32)->u32", ["HasTrainerUsedGimmick"] = "(u32,u32)->u32",
            ["GetActiveGimmick"] = "(u32)->u32", ["GetBattleFormChangeTargetSpecies"] = "(u32,u32,u32)->u32",
            ["GetBattlerAbility"] = "(u32)->u32", ["CheckBagHasItem"] = "(u32,u16)->u32", ["AssignUsableGimmicks"] = "()->void",
            ["TryActivateGimmick"] = "(u32)->u32", ["BtlController_EmitTwoReturnValues"] = "(u32,u32,u8,u32)->void",
            ["FreeBattleResources"] = "()->void", ["HandleTurnActionSelectionState"] = "()->void",
            ["ADMG_SelectBattleGimmick"] = "(u32,u32)->u32", ["GetUsableZMove"] = "(u32,u32)->u32", ["TryPrimalReversion"] = "(u32)->u32",
            ["IsGigantamaxed"] = "(u32)->u32", ["GetBattlerTeraType"] = "(u32)->u32",
            ["ADMG_CanPrimalRevert"] = "(u32)->u32", ["ADMG_CanGigantamax"] = "(u32)->u32",
            ["SetFinalChosenTarget"] = "(u8,u32)->void", ["SetAIUsingGimmick"] = "(u8,u32)->void" };
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            foreach (var pair in constants) root["constants"]![pair.Key] = pair.Value;
            foreach (var pair in signatures) root["functions"]![pair.Key] = TestDescriptors.Prototype(pair.Value);
            root["structs"]!["BattlePokemon"]!["fields"]!.AsArray().First(f => f!["name"]!.GetValue<string>() == "species")!["size"] = 4;
            JsonObject Field(string name, int offset, string kind, int size) => new()
            { ["name"] = name, ["offset"] = offset, ["kind"] = kind, ["type"] = "fixture", ["size"] = size };
            JsonObject Bytes(string name, int offset)
            {
                var array = Field(name, offset, "array", 4);
                array["element"] = new JsonObject { ["kind"] = "uint", ["size"] = 1 };
                array["dims"] = new JsonArray(JsonValue.Create(4));
                return array;
            }
            root["structs"]!["BattleGimmickData"] = new JsonObject { ["size"] = 5, ["align"] = 1,
                ["fields"] = new JsonArray(Bytes("usableGimmick", 0), Field("toActivate", 4, "uint", 1)) };
            var gimmick = Field("gimmick", 0, "struct", 5);
            gimmick["struct"] = "BattleGimmickData";   // as build 46 describes it
            root["structs"]!["BattleStruct"] = new JsonObject { ["size"] = 8, ["align"] = 4, ["fields"] = new JsonArray(gimmick) };
            root["structs"]!["AiBattleData"] = new JsonObject { ["size"] = 8, ["align"] = 4, ["fields"] = new JsonArray(Bytes("chosenMoveIndex", 0)) };
            FixtureFunctionAliases.Add(root, fixture, functions);
        }));
        uint address = 0x081CF000;
        var bodies = new Dictionary<string, string> {
            ["CanActivateGimmick"] = "ctx.R0 = Seen[0];", ["HasTrainerUsedGimmick"] = "ctx.R0 = 0;",
            ["GetActiveGimmick"] = "ctx.R0 = Seen[8 + ctx.R0];", ["GetBattlerAbility"] = "ctx.R0 = 0;",
            ["GetBattleFormChangeTargetSpecies"] = "ctx.R0 = 300;", ["CheckBagHasItem"] = "ctx.R0 = 1;",
            ["AssignUsableGimmicks"] = "", ["HandleTurnActionSelectionState"] = "",
            ["ADMG_SelectBattleGimmick"] = $"Memory.Write8({Battle}u + ctx.R0, (byte)ctx.R1); Seen[1]++; ctx.R0 = 1;",
            ["GetUsableZMove"] = "ctx.R0 = Seen[3];",
            ["BtlController_EmitTwoReturnValues"] = "Seen[2] = ctx.R3;",
            ["TryActivateGimmick"] = $"Seen[8 + ctx.R0] = Memory.Read8({Battle}u + ctx.R0); Memory.Write32({Mons}u, 300); ctx.R0 = 1;",
            ["TryPrimalReversion"] = $"Memory.Write32({Mons}u, 300); ctx.R0 = 1;", ["FreeBattleResources"] = "",
            ["IsGigantamaxed"] = "ctx.R0 = 1;", ["GetBattlerTeraType"] = "ctx.R0 = 42;",
            ["ADMG_CanPrimalRevert"] = "ctx.R0 = 1;", ["ADMG_CanGigantamax"] = "ctx.R0 = 1;",
            ["SetFinalChosenTarget"] = SetFinalChosenTarget,
            ["SetAIUsingGimmick"] = $"uint bit = 1u << (int)ctx.R0; Memory.Write8({AiData}u + 4, (byte)(ctx.R1 == 1 ? Memory.Read8({AiData}u + 4) | bit : Memory.Read8({AiData}u + 4) & ~bit));" };
        var nativeFunctions = functions.Select(name => (Name: FixtureFunctionAliases.Prefix(fixture) + name, Address: address += 16, Body: bodies[name])).ToArray();
        var data = new[] { ("gMain", Main), ("gBattleStruct", RootAddress), ("gBattleMons", Mons), ("gBattlersCount", RootAddress + 4),
            ("gBattleTypeFlags", RootAddress + 8), ("gBattlerPositions", RootAddress + 12), ("gAbsentBattlerFlags", RootAddress + 16),
            ("gBattleMainFunc", RootAddress + 20), ("gChosenActionByBattler", RootAddress + 24), ("gAiBattleData", RootAddress + 28) };
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(data, nativeFunctions));
        ExpansionGame? first = null, second = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => first = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => second = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Memory.TryGetSpan(Main, layout.Struct("Main").Size, out var mainBefore);
        byte[] savedMain = mainBefore.ToArray();
        Memory.TryGetSpan(RootAddress, 0x1400, out var memoryBefore);
        byte[] savedMemory = memoryBefore.ToArray();
        BattleGimmickRequest? resetPending = null;
        try
        {
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                void ResetBattle()
                {
                    Memory.Write32(RootAddress, Battle); Memory.Write8(RootAddress + 4, 2);
                    Memory.Write32(RootAddress + 8, 0); Memory.Write8(RootAddress + 12, 1); Memory.Write8(RootAddress + 16, 0);
                    Memory.Write32(RootAddress + 20, nativeFunctions[10].Address | 1u); Memory.Write8(RootAddress + 24, 0);
                    Memory.Write32(RootAddress + 28, AiData); Memory.Write32(AiData, 0); Memory.Write32(AiData + 4, 0);
                    Memory.Write32(Mons, 100); Memory.Write16(layout.Access("BattlePokemon", "hp").AddressIn(Mons), 100);
                    Memory.Write16(layout.Access("BattlePokemon", "moves").AddressIn(Mons), 10);
                    Memory.Write8(layout.Access("BattlePokemon", "pp").AddressIn(Mons), 5);
                    Memory.Write8(Main + 0x439, 2); Memory.Write8(Battle, 11); Memory.Write8(Battle + 4, 0);
                    native.Seen[0] = 1; native.Seen[3] = 777; native.Seen[4] = 0xFFFF; native.Seen[8] = 0;
                }
                resetPending = body(context, first!, second!, native, layout, ResetBattle,
                    (name, args) => first!.Functions.Call(context, name, args));
            });
            if (resetPending is not null)
            {
                // Resetting is the runtime's game-reset event; unloading a mod session only removes its registrations.
                typeof(Mod).GetMethod("OnResetting", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(first!.Mod), null);
                Assert.Equal(BattleGimmickRequestState.Cancelled, resetPending.State);
                Assert.Equal(BattleGimmickCancellation.BattleEnded, resetPending.Cancellation);
            }
            session.RollBack();
        }
        finally
        {
            for (uint i = 0; i < savedMain.Length; i++) Memory.Write8(Main + i, savedMain[i]);
            for (uint i = 0; i < savedMemory.Length; i++) Memory.Write8(RootAddress + i, savedMemory[i]);
        }
    }
}
