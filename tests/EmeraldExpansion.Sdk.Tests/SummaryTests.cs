using System.Reflection;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class SummaryTests
{
    [Fact]
    public void RequestsWaitForTheFieldReturnThroughTheirOwnedCallbackAndCancelOnReset()
    {
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            // Different values from the native enum demonstrate measured selection, not SDK ordinal assumptions.
            root["constants"]!["SUMMARY_MODE_NORMAL"] = 11;
            root["constants"]!["SUMMARY_MODE_LOCK_MOVES"] = 23;
        }));
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, FakeGame.Game.Binding, false);
            _ = attached.Summary; // The native return function belongs to a genuinely loaded code mod.
        });
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        var game = attached!;
        var native = FakeGame.Game;
        var summary = game.Summary;
        uint countAddress = game.Party.CountAddress;
        byte previousCount = Memory.Read8(countAddress);
        void SetField(bool idle)
        {
            Memory.Write32(FakeGame.Main + 4, idle ? FakeGame.CB2OverworldAddress | 1u : 0x08F00001u);
            Memory.Write8(FakeGame.Main + 0x439, 0);
            Memory.Write8(FakeGame.ScriptFlag, 0);
            Memory.Write8(FakeGame.LockFlag, 0);
        }
        void Boundary() => Threads.Run(() => native.Function("Overworld_SendKeysToLinkIsRunning")(new RecompContext { R13 = 0x03007E00 }));
        void Reset() => typeof(Mod).GetMethod("OnResetting", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(game.Mod), null);
        try
        {
            Memory.Write8(countAddress, 3);
            native.Seen[12] = native.Seen[23] = 0;
            Assert.Throws<ArgumentOutOfRangeException>(() => summary.RequestParty(-1));
            SetField(false);
            var cancelled = summary.RequestParty();
            var request = summary.RequestParty(1, allowMoveReordering: false);
            Assert.True(cancelled.Cancel());
            Assert.False(cancelled.Cancel());
            Boundary();
            Assert.Equal(SummaryRequestState.Queued, request.State);
            Assert.Equal(0u, native.Seen[12]);

            SetField(true);
            Boundary();
            Assert.Equal(SummaryRequestState.Cancelled, cancelled.State);
            Assert.Equal(SummaryRequestState.Active, request.State);
            Assert.False(request.Cancel());
            Assert.Equal(1u, native.Seen[12]);
            Assert.Equal((23u, game.Party.Address, 1u, 2u), (native.Seen[13], native.Seen[14], native.Seen[15], native.Seen[16]));
            Assert.Null(request.LastViewedPartySlot);

            var waiting = summary.RequestParty();
            Boundary();
            Assert.Equal(SummaryRequestState.Queued, waiting.State);
            Assert.Equal(1u, native.Seen[12]);
            Memory.Write8(game.Symbols.Address("gLastViewedMonIndex"), 2);
            Threads.Run(() => Recomp.LookupFunc(native.Seen[17])(new RecompContext { R13 = 0x03007E00 }));
            Assert.Equal(SummaryRequestState.Completed, request.State);
            Assert.Equal(2, request.LastViewedPartySlot);
            Assert.Equal(game.Symbols.Address("CB2_ReturnToField") | 1u, native.Seen[20]);
            Assert.Equal(SummaryRequestState.Queued, waiting.State); // Return initialization is not field readiness.

            SetField(true);
            Boundary();
            Assert.Equal(SummaryRequestState.Active, waiting.State);
            Assert.Equal(11u, native.Seen[13]);
            Reset();
            Assert.Equal(SummaryRequestState.Cancelled, waiting.State);

            SetField(false);
            var resetQueued = summary.RequestParty();
            Reset();
            Assert.Equal(SummaryRequestState.Cancelled, resetQueued.State);
            SetField(true);
            Boundary();
            Assert.Equal(2u, native.Seen[12]);

            Memory.Write8(countAddress, 0);
            var empty = summary.RequestParty();
            Boundary();
            Assert.Equal(SummaryRequestState.Rejected, empty.State);
            Assert.Contains("no Pokémon", empty.Failure!.Message);
            Assert.Equal(2u, native.Seen[12]);

            Memory.Write8(countAddress, 3);
            native.Seen[23] = 1;
            var failed = summary.RequestParty();
            Assert.ThrowsAny<Exception>(Boundary);
            Assert.Equal(SummaryRequestState.Faulted, failed.State);
            Assert.NotNull(failed.Failure);
        }
        finally
        {
            Reset();
            Memory.Write8(countAddress, previousCount);
            native.Seen[23] = 0;
            SetField(true);
        }
    }
}
