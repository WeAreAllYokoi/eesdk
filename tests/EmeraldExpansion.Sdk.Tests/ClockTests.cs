using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class ClockTests
{
    [Fact]
    public void RateClaimsRequireRetainedDispatchAndValidateBoundsPriorityAndStartup()
    {
        var absent = SdkTestHost.Game(TestMods.Get("sdk-test-clock-a"), FakeGame.Layout, FakeGame.Game.Binding, false);
        var missing = Assert.Throws<InvalidOperationException>(() => absent.Clock);
        // Build 46 measures ADMG_CLOCK_RATE_DISPATCH_VERSION; this game lacks the clock functions
        Assert.Contains("FakeRtc_GetSecondsRatio", missing.Message);
        Assert.DoesNotContain("ADMG_CLOCK_RATE_DISPATCH_VERSION", missing.Message);
        Assert.Contains("FakeRtc_GetCurrentTime", Assert.Throws<InvalidOperationException>(() => absent.Validator.Require(GameClock.ReadRequirements, "calendar read")).Message);
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["constants"]!["ADMG_CLOCK_RATE_DISPATCH_VERSION"] = 1;
            foreach (string name in new[] { "FakeRtc_GetSecondsRatio", "FakeRtc_IsActive" })
                root["functions"]![name] = TestDescriptors.Prototype("()->u32");
            foreach (string name in new[] { "FakeRtc_TryManuallySetTime", "FakeRtc_TryAdvanceTimeBy" })
                root["functions"]![name] = TestDescriptors.Prototype("(u32,u32,u32,u32)->u32");
            root["functions"]!["FakeRtc_TryForwardTimeTo"] = TestDescriptors.Prototype("(u32,u32,u32)->u32");
            root["functions"]!["FakeRtc_GetCurrentTime"] = TestDescriptors.Prototype("()->ptr");
            // Deliberately different offsets/padding from the native target: the reader must use the descriptor.
            root["structs"]!["SiiRtcInfo"] = new JsonObject
            {
                ["size"] = 12, ["align"] = 1,
                ["fields"] = new JsonArray(new[] { ("year", 2), ("month", 0), ("day", 4), ("hour", 6), ("minute", 8), ("second", 10) }
                    .Select(field => (JsonNode)new JsonObject { ["name"] = field.Item1, ["type"] = "u8", ["kind"] = "uint", ["offset"] = field.Item2, ["size"] = 1 }).ToArray()),
            };
        }));
        var native = SyntheticGame.Load(new GameLoadContext("recipe38-clock-tests"), SyntheticGame.Source([], [
            ("FakeRtc_GetSecondsRatio", 0x081E0000u, "ctx.R0 = 20;"),
            ("FakeRtc_IsActive", 0x081E0010u, "ctx.R0 = Seen[0];"),
            ("FakeRtc_TryManuallySetTime", 0x081E0020u, "Seen[1] = ctx.R0; Seen[2] = ctx.R1; Seen[3] = ctx.R2; Seen[4] = ctx.R3; ctx.R0 = Seen[11] == 0 ? 1u : 0u;"),
            ("FakeRtc_TryAdvanceTimeBy", 0x081E0030u, "Seen[5] = ctx.R3; ctx.R0 = Seen[11] == 0 ? 1u : 0u;"),
            ("FakeRtc_TryForwardTimeTo", 0x081E0040u, "Seen[6] = ctx.R0; Seen[7] = ctx.R1; Seen[8] = ctx.R2; ctx.R0 = Seen[11] == 0 ? 1u : 0u;"),
            ("FakeRtc_GetCurrentTime", 0x081E0050u, "Seen[10]++; ctx.R0 = Seen[9];"),
        ]));
        var first = SdkTestHost.Attach(TestMods.Get("sdk-test-clock-a"), layout, native.Binding, false).Clock;
        var second = SdkTestHost.Attach(TestMods.Get("sdk-test-clock-b"), layout, native.Binding, false).Clock;
        Relocations.Reset();
        try
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => first.ConfigureRate(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => first.ConfigureRate(86401));
            Assert.Throws<ArgumentOutOfRangeException>(() => first.ConfigureRate(uint.MaxValue));
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                Assert.Equal(20u, first.SecondsPerTick(context));
                Assert.False(first.IsActive(context));
                Assert.Throws<InvalidOperationException>(() => first.AdvanceSeconds(context, 1));
                Assert.Throws<ArgumentOutOfRangeException>(() => first.ForwardTo(context, 24, 0, 0));
                Assert.Throws<ArgumentOutOfRangeException>(() => first.SetTime(context, new DateTime(1999, 1, 1)));
                Assert.Throws<ArgumentOutOfRangeException>(() => first.SetTime(context, new DateTime(2256, 1, 1)));
                Assert.Throws<InvalidOperationException>(() => first.GetTime(context));
                Assert.Equal(0u, native.Seen[10]);
                native.Seen[0] = 1;
                Assert.Throws<InvalidOperationException>(() => first.GetTime(context));
                uint calendar = 0x0203F800; // Synthetic test memory, unrelated to any target symbol or struct address.
                native.Seen[9] = calendar;
                var record = layout.Struct("SiiRtcInfo");
                foreach (var (name, value) in new[] { ("year", 24), ("month", 2), ("day", 29), ("hour", 12), ("minute", 34), ("second", 56) })
                    Memory.Write8(calendar + (uint)record[name].Offset, (byte)value);
                byte[] beforeRead = Enumerable.Range(0, record.Size).Select(i => Memory.Read8(calendar + (uint)i)).ToArray();
                Assert.Equal(new DateTime(2024, 2, 29, 12, 34, 56), first.GetTime(context));
                Assert.Equal(beforeRead, Enumerable.Range(0, record.Size).Select(i => Memory.Read8(calendar + (uint)i)).ToArray());
                Memory.Write8(calendar + (uint)record["month"].Offset, 13);
                Assert.Throws<InvalidDataException>(() => first.GetTime(context));
                Memory.Write8(calendar + (uint)record["month"].Offset, 2);
                native.Seen[9] = uint.MaxValue;
                Assert.Throws<InvalidDataException>(() => first.GetTime(context));
                native.Seen[9] = calendar;
                native.Seen[11] = 1;
                Assert.Contains("rejected", Assert.Throws<InvalidOperationException>(() => first.AdvanceSeconds(context, 1)).Message);
                Assert.Throws<InvalidOperationException>(() => first.ForwardTo(context, 0, 0, 0));
                Assert.Throws<InvalidOperationException>(() => first.SetTime(context, new DateTime(2000, 1, 1)));
                native.Seen[11] = 0;
                first.SetTime(context, new DateTime(2024, 2, 29, 12, 34, 56));
                Assert.Equal((uint)(new DateTime(2024, 2, 29) - new DateTime(2000, 1, 1)).Days, native.Seen[1]);
                Assert.Equal(12u, native.Seen[2]);
                Assert.Equal(34u, native.Seen[3]);
                Assert.Equal(56u, native.Seen[4]);
                first.AdvanceSeconds(context, 86400);
                Assert.Equal(86400u, native.Seen[5]);
                first.ForwardTo(context, 23, 59, 58);
                Assert.Equal(23u, native.Seen[6]);
                Assert.Equal(59u, native.Seen[7]);
                Assert.Equal(58u, native.Seen[8]);
            });
            // clock-a is above clock-b: a's rate is used, though b selected last
            TestMods.InTheList();
            first.ConfigureRate(1);
            second.ConfigureRate(60);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(1u, second.SecondsPerTick(context)));
            // The player moves b to the top: b's rate is used; a selecting again changes only a's own choice
            ModManager.SetIndex("sdk-test-clock-b", 0);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(60u, first.SecondsPerTick(context)));
            first.ConfigureRate(86400);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(60u, first.SecondsPerTick(context)));
            ModManager.SetIndex("sdk-test-clock-a", 0);
            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => Assert.Equal(86400u, second.SecondsPerTick(context)));
            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => first.ConfigureRate(20));
        }
        finally { Relocations.Reset(); }
    }
}
