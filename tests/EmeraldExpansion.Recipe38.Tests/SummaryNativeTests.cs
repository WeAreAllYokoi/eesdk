using System.Reflection;
using System.Text.Json;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void LoadSummaryNativeOwners(string romSha1)
    {
        // Scanning a manifest is insufficient: the owned return callback checks the runtime's loaded set.
        ModManager.Enable("native-proof-a", true);
        ModManager.Enable("native-proof-b", true);
        var errors = (IReadOnlyList<ModError>)typeof(ModManager)
            .GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, [new GameEntry("r38-native-summary", "emerald-expansion", "POKEMON EMER", romSha1,
                default, default, _ => { })])!;
        Assert.Empty(errors);
    }

    private static void UnloadSummaryNativeOwners(string romSha1) => typeof(ModManager)
        .GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, [new GameEntry("r38-native-summary", "r38-native-no-mods", "POKEMON EMER", romSha1,
            default, default, _ => { })]);

    private static void VerifySummaryPartyRequest(ExpansionGame game, ExpansionGame other, GuestContext context, string work)
    {
        Assert.Contains(ModApiMod.RuntimeOf(game.Mod), ModManager.Loaded);
        Assert.Contains(ModApiMod.RuntimeOf(other.Mod), ModManager.Loaded);
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "summary-proof-" + name);
        uint main = game.Symbols.Address("gMain");
        uint Member(string name) => main + (uint)game.Layout.Struct("Main")[name].Offset;
        uint callback = Member("callback2"), vblank = Member("vblankCallback");
        uint newKeys = Member("newKeys"), heldKeys = Member("heldKeys");
        void InvokeCallback(uint address, string label)
        {
            Assert.NotEqual(0u, address);
            GuestCall.Invoke(context, label, Recomp.LookupFunc(address), []);
        }
        void Frame(ushort keys = 0)
        {
            Memory.Write16(newKeys, keys);
            Memory.Write16(heldKeys, keys);
            InvokeCallback(Memory.Read32(callback), "summary native main callback");
            // The native host supplies VBlank timing. Execute the scene's actual VBlank plus the normal
            // GPU/DMA service functions, without invoking a renderer or replacing any scene operation.
            // The callback runs as the VBlank interrupt would, with interrupts masked: otherwise a hardware VBlank raised
            // during its own sprite copies runs it again nested (VBlankIntr) and the copy-request count wraps.
            uint sceneVBlank = Memory.Read32(vblank);
            const uint ime = 0x04000208; // REG_IME
            ushort enabled = Memory.Read16(ime);
            Memory.Write16(ime, 0);
            try { if (sceneVBlank != 0) InvokeCallback(sceneVBlank, "summary native VBlank callback"); }
            finally { Memory.Write16(ime, enabled); }
            Call("CopyBufferedValuesToGpuRegs");
            Call("ProcessDma3Requests");
        }

        uint heap = NativeMemory.Allocate(0x40000, "summary-proof-heap");
        Call("InitHeap", heap, 0x40000);
        Call("SetDefaultFontsPointer");
        // Match the platform startup services used by Recomp.StartGame. SoundInit waits for real scanline timing.
        typeof(Video).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [false]);
        typeof(APU).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
        Call("m4aSoundInit");
        Call("InitIntrHandlers");
        Call("ResetTasks");
        Call("ClearDma3Requests");
        Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), Allocate("SaveBlock1"));
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), Allocate("SaveBlock2"));
        // A newly allocated private save needs a valid, EOS-terminated player identity before native mon creation.
        uint playerName = Memory.Read32(game.Symbols.Address("gSaveBlock2Ptr")) + (uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset;
        Memory.Write8(playerName, 0xBB); // 'A', pinned Expansion character ABI.
        Memory.Write8(playerName + 1, 0xFF); // EOS.
        Call("CreateRandomMon", game.Party.Address, (uint)game.Ids.Species["SPECIES_PIKACHU"], 50);
        Memory.Write8(game.Party.CountAddress, 1);
        Assert.Equal(1, game.Party.Count);
        uint Named(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint MonData(string field) => Call("GetMonData2", game.Party.Address, Named("MON_DATA_" + field));
        string[] statOrder = ["HP", "ATK", "DEF", "SPATK", "SPDEF", "SPEED"];
        // Give the ordinary native-created Pokémon valid, distinct training values through the real setter.
        uint valuePointer = NativeMemory.Allocate(4, "summary-proof-mon-data");
        for (int stat = 0; stat < statOrder.Length; stat++)
        {
            Memory.Write32(valuePointer, (uint)((stat + 1) * 12));
            Call("SetMonData", game.Party.Address, Named("MON_DATA_" + statOrder[stat] + "_EV"), valuePointer);
        }
        Call("CalculateMonStats", game.Party.Address);
        uint[] expectedIvs = statOrder.Select(stat => MonData(stat + "_IV")).ToArray();
        uint[] expectedEvs = statOrder.Select(stat => MonData(stat + "_EV")).ToArray();
        Assert.Equal(new uint[] { 12, 24, 36, 48, 60, 72 }, expectedEvs);
        Assert.All(expectedIvs, iv => Assert.InRange(iv, 0u, 31u));
        uint[] expectedStats = statOrder.Select(MonData).ToArray();
        uint maximumHp = MonData("MAX_HP");
        static string Grade(uint iv) => iv switch { 0 => "F", <= 15 => "D", <= 25 => "C", <= 29 => "B", 30 => "A", _ => "S" };
        static string Column<T>(IEnumerable<T> values) => string.Join("\n", values);
        string statsLeft = $"{expectedStats[0]}/{maximumHp}\n{expectedStats[1]}\n{expectedStats[2]}";
        string statsRight = Column(expectedStats.Skip(3));
        var printed = new List<string>();
        game.Functions.Wrap("AddTextPrinterParameterized4", (call, next) =>
        {
            printed.Add(ReadSummaryPrinterText(call.Argument(8)));
            next(); // Capture final text only; the native printer, formatting and calculations still run.
        });
        void AssertColumns(string left, string right)
        {
            Assert.Contains(left, printed);
            Assert.Contains(right, printed);
        }
        Assert.False((game.Config.Default(context, "P_SUMMARY_SCREEN_IV_EV_INFO") != 0));
        Assert.False((game.Config.Current(context, "P_SUMMARY_SCREEN_IV_EV_INFO") != 0));
        string? extraScenario = PrepareSummaryExtra(game, context);

        var results = new List<object>();
        int entries = 0;
        game.Functions.Hook("ShowPokemonSummaryScreen", _ => entries++);
        foreach (var (ivEv, numeric) in new[] { (false, false), (true, false), (true, true), (false, true) })
        {
            game.Config.ConfigureNamed("P_SUMMARY_SCREEN_IV_EV_VALUES", numeric ? "TRUE" : "FALSE");
            Assert.Equal(0u, game.Config.Default(context, "P_SUMMARY_SCREEN_IV_EV_VALUES"));
            Assert.Equal(numeric ? 1u : 0u,
                other.Config.Current(context, "P_SUMMARY_SCREEN_IV_EV_VALUES"));
            game.Config.Configure("P_SUMMARY_SCREEN_IV_EV_INFO", (ivEv) ? 1u : 0u);
            Assert.Equal(ivEv, (other.Config.Current(context, "P_SUMMARY_SCREEN_IV_EV_INFO") != 0));
            Assert.False((game.Config.Current(context, "I_FISHING_CHAIN") != 0));
            // An idle field boundary is the documented request prerequisite; no field callback is faked.
            Call("ScriptContext_Init");
            Call("UnlockPlayerFieldControls");
            Call("SetMainCallback2", game.Symbols.Address("CB2_Overworld") | 1u);
            Assert.True(game.IsFieldIdle(context));
            int previousEntries = entries;
            SummaryRequest request = game.Summary.RequestParty(0, allowMoveReordering: !ivEv);
            Assert.Equal(SummaryRequestState.Queued, request.State);
            Call("Overworld_SendKeysToLinkIsRunning");
            Assert.Equal(previousEntries + 1, entries);
            Assert.Equal(SummaryRequestState.Active, request.State);
            Assert.False(request.Cancel());
            uint initializer = Memory.Read32(callback);
            Assert.NotEqual(game.Symbols.Address("CB2_Overworld") & ~1u, initializer & ~1u);

            // Allow the real loader and fade to reach Task_HandleInput. B then closes through the real
            // fade/task cleanup and the SDK's registered, ownership-checked return callback.
            for (int frame = 0; frame < 120; frame++)
            {
                Assert.Equal(SummaryRequestState.Active, request.State);
                Frame();
            }
            Assert.NotEqual(initializer & ~1u, Memory.Read32(callback) & ~1u);
            if (extraScenario is not null)
            {
                VerifySummaryExtra(game, context, request, extraScenario, key => Frame(key), printed, work);
                return;
            }
            printed.Clear();
            Frame(0x10); // DPAD_RIGHT: Info -> Skills through the actual page/input task.
            for (int frame = 0; frame < 60; frame++) Frame();
            AssertColumns(statsLeft, statsRight);
            if (ivEv)
            {
                Assert.Contains("IVs", printed);
                printed.Clear();
                Frame(1); Frame(); // A: Stats -> IVs.
                if (numeric)
                    AssertColumns(Column(expectedIvs.Take(3)), Column(expectedIvs.Skip(3)));
                else
                    AssertColumns(Column(expectedIvs.Take(3).Select(Grade)), Column(expectedIvs.Skip(3).Select(Grade)));
                Assert.Contains("EVs", printed);
                printed.Clear();
                Frame(1); Frame(); // A: IVs -> EVs.
                AssertColumns(Column(expectedEvs.Take(3)), Column(expectedEvs.Skip(3)));
                Assert.Contains("STATS", printed);
                printed.Clear();
                Frame(1); Frame(); // A: EVs -> normal stats again.
                AssertColumns(statsLeft, statsRight);
                Assert.Contains("IVs", printed);
            }
            else
            {
                Assert.DoesNotContain("IVs", printed);
                Assert.DoesNotContain("EVs", printed);
                printed.Clear();
                Frame(1); Frame(); // Disabled policy must refuse the toggle on the same normal Skills page.
                Assert.Empty(printed);
            }
            Frame(2); // B_BUTTON, pinned GBA input ABI.
            int closeFrames = 0;
            while (request.State == SummaryRequestState.Active && closeFrames < 120)
            {
                Frame();
                closeFrames++;
            }
            Assert.Equal(SummaryRequestState.Completed, request.State);
            Assert.Null(request.Failure);
            Assert.Equal(0, request.LastViewedPartySlot);
            Assert.Equal(game.Symbols.Address("CB2_ReturnToField") & ~1u, Memory.Read32(callback) & ~1u);
            Assert.Equal(0u, Memory.Read32(game.Symbols.Address("gInitialSummaryScreenCallback")));
            Assert.Equal(ivEv, (game.Config.Current(context, "P_SUMMARY_SCREEN_IV_EV_INFO") != 0));
            results.Add(new { ivEv, presentation = numeric ? "NumericValues" : "Grades", allowMoveReordering = !ivEv, entries, initializedFrames = 120, closeFrames,
                state = request.State.ToString(), request.LastViewedPartySlot, initializer,
                expectedIvs, expectedIvGrades = expectedIvs.Select(Grade).ToArray(), expectedEvs, expectedStats,
                nativeToggleCycleVerified = ivEv, disabledToggleRefused = !ivEv });
        }
        string summaryReport = Environment.GetEnvironmentVariable("EE_R38_SUMMARY_REPORT") ?? Path.Combine(work, "worker-output", "summary-party-request-native.json");
        Assert.False(File.Exists(summaryReport), "Preserve prior native reports; choose a fresh EE_R38_SUMMARY_REPORT path.");
        File.WriteAllText(summaryReport,
            JsonSerializer.Serialize(new { status = "PASS", nativeSceneLifecycle = true, ownedReturnCallback = true,
                ivEvOutputVerified = true, ivPresentation = "letter grades and numeric IV values", numericIvPresentationVerified = true,
                limitation = "Final native printer text is verified; pixels and host input/window presentation are not verified.",
                cases = results }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string ReadSummaryPrinterText(uint address)
    {
        var text = new System.Text.StringBuilder();
        for (uint index = 0; index < 1024; index++)
        {
            byte value = Memory.Read8(address + index);
            if (value == 0xFF) return text.ToString();
            if (value == 0xFC)
            {
                byte control = Memory.Read8(address + ++index);
                index += control switch
                {
                    0x04 or 0x1C => 3u,
                    0x0B or 0x10 => 2u,
                    0x07 or 0x09 or 0x0A or 0x0F or 0x15 or 0x16 or 0x17 or 0x18 => 0u,
                    _ => 1u,
                };
                continue;
            }
            if (value is 0 or 0x77) continue; // Space and native decimal conversion's CHAR_SPACER padding.
            text.Append(value switch
            {
                >= 0xA1 and <= 0xAA => (char)('0' + value - 0xA1),
                >= 0xBB and <= 0xD4 => (char)('A' + value - 0xBB),
                >= 0xD5 and <= 0xEE => (char)('a' + value - 0xD5),
                0xBA => '/',
                0xFE => '\n',
                _ => '?',
            });
        }
        throw new InvalidDataException("Native Summary printer text had no EOS within 1024 bytes.");
    }
}
