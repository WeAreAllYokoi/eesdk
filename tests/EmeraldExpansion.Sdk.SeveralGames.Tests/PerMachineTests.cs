using AGBModern;

namespace EmeraldExpansion.Sdk.SeveralGames.Tests;

/// <summary>What the SDK keeps for each game, in a process that runs several.</summary>
public sealed class PerMachineTests
{
    // The SDK reaches each game's machine through ModApi, which the runtime binds as its module first runs, as in a host
    static PerMachineTests() => System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(typeof(LibRecomp.Recomp).Module.ModuleHandle);

    private static T OnMachine<T>(Machine machine, Func<T> work)
    {
        T result = default!;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var binding = machine.MakeCurrent();
                result = work();
            }
            catch (Exception e)
            {
                failure = e;
            }
        });
        thread.Start();
        thread.Join();
        return failure is null ? result : throw new InvalidOperationException("The game thread failed.", failure);
    }

    [Fact]
    public void ThisSdkRunsOnTheRuntimeThatRunsSeveralGames() => Assert.True(Machine.RunsSeveral);

    [Fact]
    public void EachGameKeepsItsOwnValueAndAThreadWithNoGameHasNone()
    {
        var perMachine = new PerMachine<List<int>>();
        var (first, second) = (new Machine(), new Machine());

        OnMachine(first, () => { perMachine.Current.Add(1); return 0; });
        OnMachine(second, () => { perMachine.Current.Add(2); return 0; });
        OnMachine(first, () => { perMachine.Current.Add(3); return 0; });

        Assert.Equal([1, 3], OnMachine(first, () => perMachine.Current.ToList()));
        Assert.Equal([2], OnMachine(second, () => perMachine.Current.ToList()));

        Exception? unbound = null;
        var thread = new Thread(() => unbound = Record.Exception(() => perMachine.Current));
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(unbound);
    }

    [Fact]
    public void ClearingForgetsEveryGamesValue()
    {
        var perMachine = new PerMachine<List<int>>();
        var (first, second) = (new Machine(), new Machine());
        OnMachine(first, () => { perMachine.Current.Add(1); return 0; });
        OnMachine(second, () => { perMachine.Current.Add(2); return 0; });

        perMachine.Clear();

        Assert.Empty(OnMachine(first, () => perMachine.Current));
        Assert.Empty(OnMachine(second, () => perMachine.Current));
    }
}
