using EmeraldExpansion.Sdk.Layout;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Feature objects are made once per game however many threads read them first together: their constructors register native
/// functions (a fresh guest address each time, never reused) and subscribe to Mod.Resetting, so a second construction would
/// leave a stray registration behind.
/// </summary>
public sealed class InitializationTests
{
    [Fact]
    public async Task TwoRacingFirstReadsRunTheFactoryOnce()
    {
        var game = SdkTestHost.Attach(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, false);
        object? target = null;
        int created = 0;
        using var secondEntered = new ManualResetEventSlim();
        using var firstInside = new ManualResetEventSlim();
        object Create()
        {
            if (Interlocked.Increment(ref created) == 1)
            {
                firstInside.Set();
                // The first factory waits for a second to start. A racy initialiser starts one at once; a single-run one never
                // does, and this wait ends at its timeout.
                secondEntered.Wait(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
            }
            else
            {
                secondEntered.Set();
            }

            return new object();
        }

        var first = Task.Run(() => game.CreateOnce(ref target, Create), TestContext.Current.CancellationToken);
        firstInside.Wait(TestContext.Current.CancellationToken);
        var second = Task.Run(() => game.CreateOnce(ref target, Create), TestContext.Current.CancellationToken);
        object[] results = await Task.WhenAll(first, second);

        Assert.Equal(1, created);
        Assert.Same(results[0], results[1]);
        Assert.Same(target, results[0]);
    }

    [Fact]
    public void AFactoryThatThrowsStoresNothingAndTheNextReadTriesAgain()
    {
        var game = SdkTestHost.Attach(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, false);
        object? target = null;
        Assert.Throws<InvalidOperationException>(() => game.CreateOnce<object>(ref target, () => throw new InvalidOperationException("missing")));
        Assert.Null(target);
        Assert.NotNull(game.CreateOnce(ref target, () => new object()));
    }

    [Fact]
    public async Task RacingFirstReadsOfAFeatureRegisterItsNativeFunctionOnce()
    {
        ExpansionGame? attached = null;
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["constants"]!["SUMMARY_MODE_NORMAL"] = 11;
            root["constants"]!["SUMMARY_MODE_LOCK_MOVES"] = 23;
        }));
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), layout, FakeGame.Game.Binding, false));
        Assert.Empty(session.Errors);
        var game = attached!;

        // Guest addresses for native functions are given out 4 apart, in order: the gap between two probes counts what was registered
        uint before = game.Mod.RegisterNativeFunction("probe-before", "void()", _ => 0);
        const int Readers = 8;
        using var start = new Barrier(Readers);
        var reads = Enumerable.Range(0, Readers).Select(_ => Task.Run(() =>
        {
            start.SignalAndWait(TestContext.Current.CancellationToken);
            return game.Summary;
        }, TestContext.Current.CancellationToken)).ToArray();
        GameSummary[] summaries = await Task.WhenAll(reads);
        uint after = game.Mod.RegisterNativeFunction("probe-after", "void()", _ => 0);

        Assert.All(summaries, summary => Assert.Same(game.Summary, summary));
        Assert.Equal(2u * 4, after - before); // the summary's one return-to-field callback, then the second probe
    }

    [Fact]
    public void NoSdkSourceUsesTheRacyTwoArgumentInitializer()
    {
        string sdk = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "EmeraldExpansion.Sdk"));
        Assert.True(Directory.Exists(sdk), sdk);
        var racy = Directory.EnumerateFiles(sdk, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"LazyInitializer\.EnsureInitialized\(\s*ref\s+\w+\s*,\s*\("))
            .ToList();
        Assert.Empty(racy);
    }
}
