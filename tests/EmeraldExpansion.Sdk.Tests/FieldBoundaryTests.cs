using System.Reflection;
using AGBModern;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>RunAtFieldBoundary runs work only at the frame boundary and only while the field is gameplay-safe.</summary>
public sealed class FieldBoundaryTests
{
    private static ExpansionGame Game => SdkTestHost.Attach(TestMods.B, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);

    private static uint Callback2 => FakeGame.Main + 4;

    private static uint InBattleByte => FakeGame.Main + 0x439;

    private static void SetField(bool overworld = true, bool script = false, bool locked = false, bool battle = false)
    {
        Memory.Poke<uint>(Callback2) = overworld ? FakeGame.CB2OverworldAddress | 1 : 0x08ABCDE1;
        Memory.Poke<byte>(InBattleByte) = (byte)(battle ? 0x02 : 0x00);
        Memory.Poke<byte>(FakeGame.ScriptFlag) = (byte)(script ? 1 : 0);
        Memory.Poke<byte>(FakeGame.LockFlag) = (byte)(locked ? 1 : 0);
    }

    private static RecompContext Boundary()
    {
        var ctx = new RecompContext { R0 = 0x55, R4 = 0x44, R13 = 0x03007E00 };
        Threads.Run(() => FakeGame.Game.Function("Overworld_SendKeysToLinkIsRunning")(ctx));
        return ctx;
    }

    [Fact]
    public void WorkWaitsUntilEveryConditionOfAnIdleFieldHolds()
    {
        var game = Game;
        int runs = 0;
        SetField(overworld: false);
        game.RunAtFieldBoundary(_ => runs++);
        Assert.Equal(1, game.PendingFieldWork);

        Boundary();
        SetField(script: true);
        Boundary();
        SetField(locked: true);
        Boundary();
        SetField(battle: true);
        Boundary();
        Assert.Equal((0, 1), (runs, game.PendingFieldWork));

        SetField();
        var ctx = Boundary();
        Assert.Equal((1, 0), (runs, game.PendingFieldWork));

        // An entry hook: the function still ran, and the predicate's calls left the frame's registers alone
        Assert.Equal((0u, 0x44u, 0x03007E00u), (ctx.R0, ctx.R4, ctx.R13));
        Boundary();
        Assert.Equal(1, runs);
    }

    [Fact]
    public void TheFieldIsCheckedBeforeEachItemAndNewWorkWaitsForTheNextBoundary()
    {
        var game = Game;
        var log = new List<string>();
        SetField();
        game.RunAtFieldBoundary(_ =>
        {
            log.Add("first starts a script");
            Memory.Poke<byte>(FakeGame.ScriptFlag) = 1;
        });
        game.RunAtFieldBoundary(_ => log.Add("second"));
        Boundary();
        Assert.Equal(["first starts a script"], log);
        Assert.Equal(1, game.PendingFieldWork);

        SetField();
        Boundary();
        Assert.Equal(["first starts a script", "second"], log);

        game.RunAtFieldBoundary(_ =>
        {
            log.Add("third");
            game.RunAtFieldBoundary(_ => log.Add("fourth"));
        });
        Boundary();
        Assert.Equal("third", log[^1]);
        Boundary();
        Assert.Equal("fourth", log[^1]);
        Assert.Equal(0, game.PendingFieldWork);
    }

    [Fact]
    public void WorkGetsAContextForGameCallsAndItsReservedStackGoesBack()
    {
        var game = Game;
        uint result = 0;
        uint reserved = 0;
        SetField();
        game.RunAtFieldBoundary(context =>
        {
            Assert.True(game.IsFieldIdle(context));
            reserved = context.Reserve(16);
            result = game.Functions.Call(context, "Probe", 1);
        });
        var ctx = Boundary();
        Assert.Equal(0x00C0FFEEu, result);
        Assert.True(reserved < 0x03007E00);
        Assert.Equal(0x03007E00u, ctx.R13);
    }

    [Fact]
    public void WhatWorkThrowsIsBlamedOnTheModThatQueuedIt()
    {
        var game = Game;
        SetField();
        game.RunAtFieldBoundary(_ => throw new InvalidOperationException("work failed"));
        var e = Assert.Throws<InvalidOperationException>(() => Boundary());
        Assert.Equal("work failed", e.Message);
        Assert.True(ModManager.TryFindFaultingMod(e, out string? mod, out string? where));
        Assert.Equal(("sdk-test-b", "Overworld_SendKeysToLinkIsRunning"), (mod, where));
        Assert.Equal(0, game.PendingFieldWork);
    }

    [Fact]
    public void AGameResetDropsWaitingWork()
    {
        var game = Game;
        SetField(overworld: false);
        game.RunAtFieldBoundary(_ => Assert.Fail("ran after the reset"));
        Assert.Equal(1, game.PendingFieldWork);
        typeof(Mod).GetMethod("OnResetting", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(game.Mod), null);
        Assert.Equal(0, game.PendingFieldWork);
        SetField();
        Boundary();
    }

    [Fact]
    public void IsFieldIdleNeedsACurrentContextOnTheGameThread()
    {
        var game = Game;
        SetField();
        bool idle = false;
        Threads.InContext(new RecompContext(), context => idle = game.IsFieldIdle(context));
        Assert.True(idle);
        SetField(battle: true);
        Threads.InContext(new RecompContext(), context => idle = game.IsFieldIdle(context));
        Assert.False(idle);
        SetField();
        Threads.Run(() => GuestContext.Run(new RecompContext(), context => Assert.Throws<InvalidOperationException>(() => game.IsFieldIdle(context))), "UI");
    }

    [Fact]
    public void WorkQueuedFromOtherThreadsWhileTheGameRunsItsBoundaryRunsOnceEachOnTheGameThread()
    {
        const int Rounds = 8, Queuers = 4, ItemsEach = 50;
        SetField();
        for (int round = 0; round < Rounds; round++)
        {
            // A new attach each round: its first RunAtFieldBoundary installs its hook while the game thread runs the function
            var game = Game;
            int ran = 0, offGameThread = 0;
            long boundaries = 0;
            bool stopping = false;
            Exception? gameError = null;
            var gameThread = new Thread(() =>
            {
                try
                {
                    while (!Volatile.Read(ref stopping))
                    {
                        FakeGame.Game.Function("Overworld_SendKeysToLinkIsRunning")(new RecompContext { R0 = 0x55, R13 = 0x03007E00 });
                        Interlocked.Increment(ref boundaries);
                    }
                }
                catch (Exception e)
                {
                    gameError = e;
                }
            }, 16 * 1024 * 1024) { Name = "Game" };
            gameThread.Start();
            Assert.True(SpinWait.SpinUntil(() => Interlocked.Read(ref boundaries) > 100, TimeSpan.FromSeconds(10)), "The game thread did not run.");

            var queuers = Enumerable.Range(0, Queuers).Select(q => new Thread(() =>
            {
                for (int i = 0; i < ItemsEach; i++)
                {
                    game.RunAtFieldBoundary(_ =>
                    {
                        Interlocked.Increment(ref ran);
                        if (Thread.CurrentThread != gameThread)
                        {
                            Interlocked.Increment(ref offGameThread);
                        }
                    });
                }
            }) { Name = $"Mod {q}" }).ToList();
            queuers.ForEach(thread => thread.Start());
            queuers.ForEach(thread => thread.Join());
            bool done = SpinWait.SpinUntil(() => Volatile.Read(ref ran) == Queuers * ItemsEach, TimeSpan.FromSeconds(10));
            Volatile.Write(ref stopping, true);
            gameThread.Join();

            Assert.Null(gameError);
            Assert.True(done, $"Round {round}: {ran} of {Queuers * ItemsEach} items ran.");
            Assert.Equal((Queuers * ItemsEach, 0, 0), (ran, offGameThread, game.PendingFieldWork));
        }
    }
}
