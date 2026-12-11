using AGBModern;
using LibRecomp;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Functions.Call keeps the AAPCS discipline and leaves the caller's registers exactly as they were.</summary>
public sealed class GuestCallTests
{
    private static ExpansionGame Game => SdkTestHost.Attach(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);

    private static RecompContext Registers()
    {
        // An odd stack pointer (not 8-byte aligned) and distinctive values everywhere
        var ctx = new RecompContext
        {
            R0 = 0xA0, R1 = 0xA1, R2 = 0xA2, R3 = 0xA3, R4 = 0xA4, R5 = 0xA5, R6 = 0xA6, R7 = 0xA7,
            R8 = 0xA8, R9 = 0xA9, R10 = 0xAA, R11 = 0xAB, R12 = 0xAC, R13 = 0x03007E04, R14 = 0x08001235,
            N = true, Z = false, C = true, V = false,
        };
        return ctx;
    }

    private static uint[] Snapshot(RecompContext c) =>
        [c.R0, c.R1, c.R2, c.R3, c.R4, c.R5, c.R6, c.R7, c.R8, c.R9, c.R10, c.R11, c.R12, c.R13, c.R14, c.N ? 1u : 0, c.Z ? 1u : 0, c.C ? 1u : 0, c.V ? 1u : 0];

    [Fact]
    public void ArgumentsGoInR0ToR3ThenOnAnAlignedStackAndEveryRegisterComesBack()
    {
        var game = Game;
        var ctx = Registers();
        uint[] before = Snapshot(ctx);
        uint result = 0;
        uint[] inside = [];
        Threads.InContext(ctx, context =>
        {
            inside = Snapshot(ctx);
            result = game.Functions.Call(context, "Probe6", 1, 2, 3, 4, 5, 6);
            Assert.Equal(inside, Snapshot(ctx));
        });

        var seen = FakeGame.Game.Seen;
        Assert.Equal(0x00C0FFEEu, result);
        Assert.Equal([1u, 2, 3, 4], seen[..4]);
        Assert.Equal(0u, seen[4] & 7);
        Assert.True(seen[4] < 0x03007E04 - 8);
        Assert.Equal([5u, 6], seen[5..7]);
        Assert.Equal(0x08001235u, seen[7]);
        Assert.Equal(before, Snapshot(ctx));
    }

    [Fact]
    public void FewArgumentsLeaveTheRestZeroAndUseNoStack()
    {
        var game = Game;
        var ctx = Registers();
        Threads.InContext(ctx, context => game.Functions.Call(context, "Probe", 9));
        var seen = FakeGame.Game.Seen;
        Assert.Equal([9u, 0, 0, 0], seen[..4]);
        Assert.Equal(0x03007E00u, seen[4]);
    }

    [Fact]
    public void RegistersComeBackWhenTheFunctionThrows()
    {
        var game = Game;
        var ctx = Registers();
        uint[] before = Snapshot(ctx);
        Threads.InContext(ctx, context =>
        {
            uint[] inside = Snapshot(ctx);
            Assert.Equal("boom", Assert.Throws<InvalidOperationException>(() => game.Functions.Call(context, "Thrower", 1)).Message);
            Assert.Equal(inside, Snapshot(ctx));
        });
        Assert.Equal(before, Snapshot(ctx));
    }

    [Fact]
    public void AGameResetPassesThroughUntouched()
    {
        var game = Game;
        var ctx = new RecompContext();
        Exception? thrown = null;
        Threads.InContext(ctx, context => thrown = Record.Exception(() => game.Functions.Call(context, "Resetter")));
        Assert.NotNull(thrown);
        Assert.Equal("GameReset", thrown.GetType().Name);
        Assert.Null(thrown.InnerException);
    }

    [Fact]
    public void CallsOffTheGameThreadAreRefused()
    {
        var game = Game;
        var ctx = Registers();
        Threads.Run(() => GuestContext.Run(ctx, context =>
            Assert.Contains("game thread", Assert.Throws<InvalidOperationException>(() => game.Functions.Call(context, "Probe")).Message)), "Not the game");
    }

    [Fact]
    public void AContextIsOnlyValidDuringItsCallback()
    {
        var game = Game;
        GuestContext? kept = null;
        Threads.InContext(new RecompContext(), context => kept = context);
        Assert.False(kept!.IsCurrent);
        Threads.Run(() => Assert.Contains("has returned", Assert.Throws<InvalidOperationException>(() => game.Functions.Call(kept, "Probe")).Message));
        Assert.Throws<InvalidOperationException>(() => kept.Read32(0x02000000));
        Assert.Throws<InvalidOperationException>(() => kept.Registers);
    }

    [Fact]
    public void AnOuterContextCannotBeUsedWhileAnInnerCallbackRuns()
    {
        var game = Game;
        GuestContext? outer = null;
        string? message = null;
        Attach(ModApiMod.RuntimeOf(TestMods.C)).Functions.Hook("Inner", inner =>
        {
            if (outer is not null)
            {
                Assert.True(inner.IsCurrent);
                Assert.False(outer.IsCurrent);
                message = Assert.Throws<InvalidOperationException>(() => game.Functions.Call(outer, "Probe")).Message;
            }
        });
        Threads.InContext(new RecompContext(), context =>
        {
            outer = context;
            Assert.Equal(7u, game.Functions.Call(context, "Outer"));
            Assert.True(context.IsCurrent);
        });
        Assert.Contains("outer callback", message);
    }

    [Fact]
    public void AJumpTheRecompiledCodeCannotFollowNeverReturnsIntoTheMod()
    {
        var game = Game;
        var ctx = Registers();
        uint[] before = Snapshot(ctx);
        try
        {
            Threads.InContext(ctx, context =>
            {
                Assert.Contains("never returned", Assert.Throws<InvalidOperationException>(() => game.Functions.Call(context, "Unwinder")).Message);
                Assert.True(Recomp.IsUnwinding);
                Assert.Contains("unwinding", Assert.Throws<InvalidOperationException>(() => game.Functions.Call(context, "Probe")).Message);
            });
        }
        finally
        {
            Assert.True(Recomp.TryResumeAt(FakeGame.UnwindTarget));
        }

        Assert.False(Recomp.IsUnwinding);
        Assert.Equal(before, Snapshot(ctx));
    }

    [Fact]
    public void ReservedStackHoldsOutParametersUntilTheCallbackReturns()
    {
        var game = Game;
        var ctx = Registers();
        Threads.InContext(ctx, context =>
        {
            uint info = context.Reserve(12);
            Assert.Equal(0u, info & 7);
            Assert.True(info + 12 <= 0x03007E04);
            Assert.Equal(info, ctx.R13);
            Assert.Equal(0u, context.Read32(info));
            Assert.Equal(1u, game.Functions.Call(context, "WriteOut", info, info + 4, info + 8));
            Assert.Equal(0x19, context.Read16(info));
            Assert.Equal(1u, context.Read32(info + 4));
            Assert.Equal(info, ctx.R13);

            // Arguments beyond r3 go below what is reserved, never over it
            game.Functions.Call(context, "StackArgs", 0, 0, 0, 0, 0xE5, 0xE6);
            Assert.True(FakeGame.Game.Seen[8] + 8 <= info);
            Assert.Equal([0xE5u, 0xE6], FakeGame.Game.Seen[9..11]);
            Assert.Equal(0x19, context.Read16(info));
            Assert.Throws<ArgumentOutOfRangeException>(() => context.Reserve(GuestContext.MaxReservedBytes));
        });
        Assert.Equal(0x03007E04u, ctx.R13);
    }

    [Fact]
    public void TheReservationCapCountsTheAlignmentEachReservationTakes()
    {
        var ctx = Registers();
        Threads.InContext(ctx, context =>
        {
            // 1020 bytes from 0x03007E04 end 8-byte aligned; 4 more take 8, which would hold 1028
            uint first = context.Reserve(GuestContext.MaxReservedBytes - 4);
            Assert.Equal(0x03007E04u - (GuestContext.MaxReservedBytes - 4), first);
            Assert.Contains("1020 are taken", Assert.Throws<ArgumentOutOfRangeException>(() => context.Reserve(4)).Message);
            Assert.Equal(first, ctx.R13);
        });
        Assert.Equal(0x03007E04u, ctx.R13);
    }

    [Fact]
    public void HooksSeeStackArgumentsAndWrappersRunTheFunctionWithTheCallersStack()
    {
        var game = Game;
        var c = Attach(ModApiMod.RuntimeOf(TestMods.C));
        uint[] arguments = [];
        uint reservedAt = 0;
        c.Functions.Hook("StackArgsHooked", context => arguments = [.. Enumerable.Range(0, 6).Select(i => context.Argument(i))]);
        uint marker = 0;
        c.Functions.Wrap("StackArgsHooked", (context, next) =>
        {
            uint entry = context.Registers.R13;
            next();
            Assert.Equal(entry, context.Registers.R13);

            // Reserving after the wrapped function ran: the space holds across a further game call
            reservedAt = context.Reserve(32);
            context.Write32(reservedAt, 0xDEADBEEF);
            context.Write32(reservedAt + 28, 0xFEEDFACE);
            game.Functions.Call(context, "StackArgs", 0, 0, 0, 0, 0xE5, 0xE6);
            marker = context.Read32(reservedAt) ^ context.Read32(reservedAt + 28);
            Assert.True(FakeGame.Game.Seen[8] + 8 <= reservedAt);
        });
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => game.Functions.Call(context, "StackArgsHooked", 10, 11, 12, 13, 14, 15));
        Assert.Equal([10u, 11, 12, 13, 14, 15], arguments);
        Assert.Equal(0xDEADBEEFu ^ 0xFEEDFACEu, marker);
    }

    [Fact]
    public void AWrapperCannotRunTheWrappedFunctionWhileItHasStackReserved()
    {
        var game = Game;
        var c = Attach(ModApiMod.RuntimeOf(TestMods.C));
        Exception? refused = null;
        uint kept = 0;
        FakeGame.Game.Log.Clear();
        c.Functions.Wrap("WrappedAfterReserve", (context, next) =>
        {
            uint reserved = context.Reserve(16);
            context.Write32(reserved, 0x5AFE5AFE);
            refused = Record.Exception(next);
            kept = context.Read32(reserved);
        });
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context => game.Functions.Call(context, "WrappedAfterReserve"));
        Assert.IsType<InvalidOperationException>(refused);
        Assert.Contains("reserving 16 bytes", refused!.Message);
        Assert.Equal(0x5AFE5AFEu, kept);
        Assert.DoesNotContain("wrapped-after-reserve", FakeGame.Game.Log);
    }

    [Fact]
    public void UnvalidatedCallsStackNoMoreWordsThanTheReserveCap()
    {
        var game = Game;
        var ctx = Registers();
        uint[] before = Snapshot(ctx);
        Threads.InContext(ctx, context =>
        {
            uint[] most = [.. Enumerable.Range(0, 4 + GameFunctions.MaxStackedArgumentWords).Select(i => (uint)i)];
            game.Functions.CallUnvalidated(context, "StackArgs", most);
            Assert.Equal([4u, 5u], FakeGame.Game.Seen[9..11]);
            Assert.True(FakeGame.Game.Seen[8] >= 0x03007E04 - GuestContext.MaxReservedBytes - 8);

            uint[] tooMany = [.. most, 0xBAD];
            var refused = Assert.Throws<ArgumentException>(() => game.Functions.CallUnvalidated(context, "StackArgs", tooMany));
            Assert.Contains($"at most {4 + GameFunctions.MaxStackedArgumentWords}", refused.Message);
        });
        Assert.Equal(before, Snapshot(ctx));
    }
    private static ExpansionGame Attach(LibRecomp.Mods.Mod mod) => SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);
}
