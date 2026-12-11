using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class FeatureRecordTests
{
    [Fact]
    public void PointerAdaptersUseMeasuredRecordsAndReturnOwnedCopiesWithFullWidthIds()
    {
        var fixture = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "recipe38-feature-records.json")))!;
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            foreach (var entry in fixture["structs"]!.AsObject()) root["structs"]![entry.Key] = entry.Value!.DeepClone();
            root["functions"]!["ADMG_GetFormChangeTargetSpecies"] = TestDescriptors.Prototype("(ptr)->u32");
            root["functions"]!["ADMG_CopyStaticOutbreak"] = TestDescriptors.Prototype("(u32,ptr)->u32");
        }));
        // Fixed offsets here are independent goldens from the pinned ARM compiler fixture, not SDK offset calculations.
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-record-tests"), SyntheticGame.Source([], [
            ("ADMG_GetFormChangeTargetSpecies", 0x081F0100u,
                "Seen[0] = Memory.Read32(ctx.R0 + 4); Seen[1] = Memory.Read32(ctx.R0 + 32); Seen[2] = Memory.Read8(ctx.R0 + 52); Seen[3] = Memory.Read8(ctx.R0 + 60); ctx.R0 = Seen[0] + 1;"),
            ("ADMG_CopyStaticOutbreak", 0x081F0120u,
                "if (Seen[31] == 2) { ctx.R0 = 2; return; } if (ctx.R0 != 0) { ctx.R0 = 0; return; } Memory.Write32(ctx.R1, 70000); Memory.Write32(ctx.R1 + 4, 80000); Memory.Write8(ctx.R1 + 20, 37); Memory.Write8(ctx.R1 + 21, 99); Memory.Write8(ctx.R1 + 22, 2); Memory.Write16(ctx.R1 + 24, 0x1234); ctx.R0 = 1;"),
        ]));
        var records = SdkTestHost.Game(TestMods.C, layout, native.Binding, false).FeatureRecords;
        var registers = new RecompContext { R13 = 0x03007E00 };
        StaticOutbreak? copied = null;
        Threads.InContext(registers, context =>
        {
            var input = new FormChangeQuery { Method = 5, Species = 70000, Moves = [80000, 0, 0, 0], GigantamaxFactor = true, Level = 127 };
            Assert.Equal(70001u, records.FormChangeTarget(context, input));
            Assert.Equal(new uint[] { 70000, 80000, 1, 127 }, native.Seen[..4]);
            copied = records.StaticOutbreak(context, 0);
            Assert.NotNull(copied);
            Assert.Equal(70000u, copied.Species);
            Assert.Equal(80000u, copied.Moves[0]);
            Assert.Equal((byte)37, copied.Level);
            Assert.Equal((byte)99, copied.Probability);
            Assert.Equal((byte)2, copied.Duration);
            Assert.Equal(0x1234u, copied.Location);
            Assert.Null(records.StaticOutbreak(context, uint.MaxValue));
            native.Seen[31] = 2;
            Assert.Throws<InvalidDataException>(() => records.StaticOutbreak(context, 0));
            uint before = registers.R13;
            Assert.Throws<ArgumentOutOfRangeException>(() => records.FormChangeTarget(context, input with { Level = 128 }));
            Assert.Throws<ArgumentException>(() => records.FormChangeTarget(context, input with { Moves = [] }));
            Assert.Equal(before, registers.R13);
        });
        Assert.Equal(0x03007E00u, registers.R13);
        Guest.Clear(0x03007D00, 0x100);
        Assert.Equal(80000u, copied!.Moves[0]);
    }
}
