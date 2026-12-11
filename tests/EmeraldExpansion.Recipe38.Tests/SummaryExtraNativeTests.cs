using System.Text.Json;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static string? PrepareSummaryExtra(ExpansionGame game, GuestContext context)
    {
        string? scenario = Environment.GetEnvironmentVariable("EE_R38_SUMMARY_SCENARIO");
        if (string.IsNullOrEmpty(scenario)) return null;
        bool enabled = Environment.GetEnvironmentVariable("EE_R38_SUMMARY_EXTRA_ENABLED") != "false";
        string policy = scenario switch
        {
            "rename" => "P_SUMMARY_SCREEN_RENAME",
            "relearner" => "P_SUMMARY_SCREEN_MOVE_RELEARNER",
            "nature-colors" => "P_SUMMARY_SCREEN_NATURE_COLORS",
            "contest" => "C_HIDE_CONTEST_DATA",
            "dynamic-types" => "P_SHOW_DYNAMIC_TYPES",
            _ => throw new ArgumentException("Unknown Summary scenario: " + scenario),
        };
        // "enabled" means the feature shows; C_HIDE_CONTEST_DATA is the source option that hides it.
        uint value = (enabled != (policy == "C_HIDE_CONTEST_DATA")) ? 1u : 0u;
        bool shownByDefault = scenario != "dynamic-types";
        Assert.Equal((shownByDefault != (policy == "C_HIDE_CONTEST_DATA")) ? 1u : 0u, game.Config.Default(context, policy));
        game.Config.Configure(policy, value);
        Assert.Equal(value, game.Config.Current(context, policy));
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        if (scenario == "nature-colors")
        {
            uint data = NativeMemory.Allocate(4, "summary-nature-proof");
            Memory.Write32(data, Id("NATURE_ADAMANT"));
            Call("SetMonData", game.Party.Address, Id("MON_DATA_HIDDEN_NATURE"), data);
            Call("CalculateMonStats", game.Party.Address);
        }
        if (scenario == "dynamic-types")
            Call("SetMonMoveSlot", game.Party.Address, (uint)game.Ids.Moves["MOVE_HIDDEN_POWER"], 0);
        if (scenario == "relearner")
            Call("SetMonMoveSlot", game.Party.Address, (uint)game.Ids.Moves["MOVE_NONE"], 3);
        return scenario;
    }

    private static void VerifySummaryExtra(ExpansionGame game, GuestContext context, SummaryRequest request,
        string scenario, Action<ushort> frame, List<string> printed, string work)
    {
        bool enabled = Environment.GetEnvironmentVariable("EE_R38_SUMMARY_EXTRA_ENABLED") != "false";
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        void Wait(int frames = 180) { for (int i = 0; i < frames; i++) frame(0); }
        void Press(ushort key, int settle = 60) { frame(key); Wait(settle); }
        void Right() => Press(0x10);
        var icons = new List<uint>();
        game.Functions.Wrap("SetTypeSpritePosAndPal", (call, next) =>
        {
            if (call.Argument(1) == 85 && call.Argument(2) == 32) icons.Add(call.Argument(0));
            next();
        });
        var colors = new List<byte>();
        game.Functions.Wrap("AddTextPrinterParameterized4", (call, next) =>
        {
            if (call.Argument(8) == game.Symbols.Address("gStringVar4"))
            {
                uint address = call.Argument(8);
                for (uint i = 0; i < 256 && Memory.Read8(address + i) != 0xFF; i++)
                    if (Memory.Read8(address + i) == 0xFC && Memory.Read8(address + i + 1) == 1)
                    { colors.Add(Memory.Read8(address + i + 2)); i += 2; }
            }
            next();
        });
        int namingEntries = 0, namingReturns = 0, relearnerEntries = 0;
        game.Functions.Hook("ChangePokemonNicknameWithCallback", _ => namingEntries++);
        game.Functions.Hook("CB2_ReturnToSummaryScreenFromNamingScreen", _ => namingReturns++);
        game.Functions.Hook("CB2_InitLearnMove", _ => relearnerEntries++);
        uint name = NativeMemory.Allocate(32, "summary-nickname-proof");
        string Nickname()
        {
            Call("GetMonData3", game.Party.Address, Id("MON_DATA_NICKNAME"), name);
            return ReadSummaryPrinterText(name);
        }
        string originalName = Nickname();
        uint learnedMove = 0, learnedPp = 0;
        switch (scenario)
        {
            case "rename":
                Assert.Contains(enabled ? "RENAME" : "CANCEL", printed);
                Press(1, enabled ? 240 : 0);
                if (enabled)
                {
                    Assert.Equal(1, namingEntries);
                    Assert.Equal(SummaryRequestState.Active, request.State);
                    // Delete the private fixture nickname, enter the keyboard's selected letter, then confirm OK.
                    for (int i = 0; i < 12; i++) Press(2, 2);
                    Press(1, 60); // First capital triggers the real lowercase-page swap; wait for input to resume.
                    Press(8, 30); // Start selects OK in the real naming keyboard.
                    Press(1, 240);
                    Assert.Equal(1, namingReturns);
                    Assert.Equal(SummaryRequestState.Active, request.State);
                    Assert.NotEqual(originalName, Nickname());
                    Assert.NotEmpty(Nickname());
                }
                else Assert.Equal(0, namingEntries);
                break;
            case "relearner":
                Right(); Right(); // Information -> Skills -> Battle moves.
                Press(8, 240); // Start opens the native relearner for the current Summary Pokémon.
                if (enabled)
                {
                    Assert.Equal(1, relearnerEntries);
                    Assert.Equal(SummaryRequestState.Active, request.State);
                    Assert.Equal(0u, Call("GetMonData2", game.Party.Address, Id("MON_DATA_MOVE4")));
                    Press(1, 240); // Select the native list's first eligible level-up move.
                    Press(1, 360); // Confirm learning into the free move slot.
                    Press(1, 120); // Dismiss the normal learned-move text.
                    learnedMove = Call("GetMonData2", game.Party.Address, Id("MON_DATA_MOVE4"));
                    learnedPp = Call("GetMonData2", game.Party.Address, Id("MON_DATA_PP4"));
                    Assert.NotEqual(0u, learnedMove);
                    uint moveInfo = game.Symbols.Address("gMovesInfo") + learnedMove * (uint)game.Layout.Struct("MoveInfo").Size;
                    Assert.Equal(game.Layout.Access("MoveInfo", "pp").ReadUInt(moveInfo), learnedPp);
                    // The stop prompt prints at the player's text speed (SLOW for this private save, ~340 frames);
                    // an A pressed before its yes/no menu exists is lost and the closing B then answers No.
                    int stopMenuFrames = 0;
                    game.Functions.Hook("Task_MoveRelearner_Giveup_Answer", _ => stopMenuFrames++);
                    Press(2, 0); // Leave the native list.
                    for (int i = 0; i < 900 && stopMenuFrames == 0; i++) frame(0);
                    Assert.True(stopMenuFrames > 0, "The relearner's stop yes/no menu never became active.");
                    Press(1, 240); // Confirm stop relearning and return to Summary.
                    Assert.Equal(SummaryRequestState.Active, request.State);
                }
                else Assert.Equal(0, relearnerEntries);
                break;
            case "nature-colors":
                Right();
                Assert.Contains((byte)1, colors); // HP and neutral stats retain the normal color.
                if (enabled) { Assert.Contains((byte)5, colors); Assert.Contains((byte)8, colors); }
                else { Assert.DoesNotContain((byte)5, colors); Assert.DoesNotContain((byte)8, colors); }
                break;
            case "contest":
                Right(); Right();
                icons.Clear();
                Right(); // The final Summary page is reachable only when contest data is visible.
                Assert.Equal(enabled, icons.Any(type => (type & 0x80000000u) != 0));
                break;
            case "dynamic-types":
                Right(); icons.Clear(); Right();
                Assert.NotEmpty(icons);
                uint dynamicType = Call("CheckDynamicMoveType", game.Party.Address,
                    (uint)game.Ids.Moves["MOVE_HIDDEN_POWER"], 0, Id("MON_OUTSIDE_BATTLE"));
                uint normalType = (uint)game.Ids.Types["TYPE_NORMAL"];
                Assert.NotEqual(normalType, dynamicType);
                Assert.Equal(enabled ? dynamicType : normalType, icons.Last());
                break;
        }
        // Rename-disabled A already closes Summary. Every other path must still own the original request.
        if (request.State == SummaryRequestState.Active)
        {
            frame(2);
            for (int i = 0; i < 180 && request.State == SummaryRequestState.Active; i++) frame(0);
        }
        Assert.Equal(SummaryRequestState.Completed, request.State);
        Assert.Equal(0, request.LastViewedPartySlot);
        Assert.Null(request.Failure);
        File.WriteAllText(Path.Combine(work, "worker-output", $"summary-{scenario}-{enabled}-native.json"),
            JsonSerializer.Serialize(new { status = "PASS", scenario, enabled, namingEntries, relearnerEntries,
                originalName, finalName = Nickname(), learnedMove, learnedPp, icons, colors,
                state = request.State.ToString(), request.LastViewedPartySlot }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
