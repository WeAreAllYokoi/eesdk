using System.IO.Compression;
using LibRecomp;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class AttachTests
{
    [Fact]
    public void RegisterTargetSelectsTheDescriptorByRomSha1AndNeverRefusesABuild()
    {
        try
        {
            // Build 46: described (facts selected); nothing is refused for being another build
            Assert.True(ExpansionSdk.RegisterTarget(Target.RomSha1));
            Assert.Equal(Target.GameId, ExpansionSdk.Layout!.Identity.GameId);
            // Build 46 is the only described build
            Assert.Equal(Target.GameId, ExpansionSdk.DescribedGameIds.Max(StringComparer.Ordinal));

            // A ROM no descriptor describes: no layout, no error
            Assert.False(ExpansionSdk.RegisterTarget(new string('0', 40)));
            Assert.Null(ExpansionSdk.Layout);

            Assert.True(ExpansionSdk.RegisterTarget(Target.RomSha1.ToUpperInvariant()));
            Assert.Equal(Target.GameId, ExpansionSdk.Layout!.Identity.GameId);
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void TwoBuildsWithDifferentAddressesBothAttachAndEachResolvesItsOwn()
    {
        try
        {
            ExpansionSdk.ResetForTests();
            string Source(uint main) => SyntheticGame.Source([("gMain", main), ("gSaveBlock1Ptr", main + 0x100)], [("FlagSet", 0x08100000, ""), ("NewGameInitData", 0x08100040, "")]);
            var first = SyntheticGame.Load(new GameLoadContext("attach-first"), Source(0x03001000));
            var moved = SyntheticGame.Load(new GameLoadContext("attach-moved"), Source(0x03001010));
            var embedded = SdkLayout.LoadEmbedded(Target.GameId);

            // No identity gate: the test layout over one assembly, the embedded build 46 layout over another whose data moved; nothing is refused
            var a = SdkTestHost.Attach(TestMods.B, FakeGame.Layout, first.Binding, isValidatedBuild: false);
            var b = SdkTestHost.Attach(TestMods.C, embedded, moved.Binding, isValidatedBuild: false);
            Assert.Equal((0x03001000u, 0x03001010u), (a.Symbols.Address("gMain"), b.Symbols.Address("gMain")));
            Assert.Equal((Target.GameId, Target.GameId), (a.Identity.GameId, b.Identity.GameId));
            Assert.Equal(a.Layout.Access("Main", "inBattle").Field!.Offset, b.Layout.Access("Main", "inBattle").Field!.Offset);
            b.RequireCapability(Capabilities.EventsNewGame);
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void WithoutADescriptorSymbolsAndHooksWorkAndFactsAreRefused()
    {
        try
        {
            ExpansionSdk.ResetForTests();
            var game = SdkTestHost.Attach(TestMods.C, null, FakeGame.Game.Binding, isValidatedBuild: false);
            Assert.False(game.HasDescriptor);
            Assert.Equal(FakeGame.Main, game.Symbols.Address("gMain"));
            Assert.True(game.Functions.Exists("FlagSet"));
            Assert.Null(game.Functions.Descriptor);
            var layout = Assert.Throws<NotSupportedException>(() => game.Layout);
            Assert.Contains("this build has no API descriptor", layout.Message);
            var prototype = Assert.Throws<NotSupportedException>(() => game.Functions.Prototype("FlagSet"));
            Assert.Contains("this build has no API descriptor", prototype.Message);
            var flags = Assert.Throws<NotSupportedException>(() => game.Flags);
            Assert.Contains("this build has no API descriptor", flags.Message);
            Assert.Throws<NotSupportedException>(() => game.RunAtFieldBoundary(_ => { }));

            // The data tables, the parties and the world all need the build's facts; the events object itself does not
            Assert.Contains("sdk.data", Assert.Throws<NotSupportedException>(() => game.Species).Message);
            Assert.Contains("sdk.party", Assert.Throws<NotSupportedException>(() => game.Party).Message);
            Assert.Contains("sdk.world", Assert.Throws<NotSupportedException>(() => game.Location).Message);
            Assert.NotNull(game.Events);
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void ABuildWithoutAnAnchorAttachesAndOnlyTheFeatureThatNeedsItRefuses()
    {
        try
        {
            ExpansionSdk.ResetForTests();
            var surface = new HidingSurface(FakeGame.Game.Binding, "FlagSet", "gSaveBlock1Ptr");
            var game = SdkTestHost.Attach(TestMods.C, FakeGame.Layout, surface, isValidatedBuild: false);
            Assert.Equal(FakeGame.Main, game.Symbols.Address("gMain"));
            var e = Assert.Throws<InvalidOperationException>(() => game.Flags);
            Assert.Contains("sdk.flags", e.Message);
            Assert.Contains("function FlagSet is missing", e.Message);
            Assert.Contains("symbol gSaveBlock1Ptr is missing", e.Message);
            game.RequireCapability(Capabilities.EventsNewGame);   // everything it needs is there
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void AModMustDeclareTheSdkDependency()
    {
        var e = Assert.Throws<InvalidOperationException>(() => SdkTestHost.Attach(TestMods.WithoutSdkDependency, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false));
        Assert.Contains("\"emerald-expansion-sdk:^0.2.0\"", e.Message);
    }

    [Fact]
    public void AttachingTwiceGivesTheSameGame()
    {
        var first = SdkTestHost.Attach(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);
        Assert.Same(first, SdkTestHost.Attach(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false));        Assert.Same(TestMods.A, first.Mod);
        Assert.Same(FakeGame.Layout, first.Layout);
        Assert.Equal(Target.GameId, first.Identity.GameId);
        Assert.Equal(1, first.Ids.Species["SPECIES_BULBASAUR"]);
        Assert.Equal(FakeGame.Main, first.Symbols.Address("gMain"));
    }

    [Fact]
    public void AttachingAgainToAnotherLayoutOrGameIsRefused()
    {
        try
        {
            ExpansionSdk.ResetForTests();
            var game = SdkTestHost.Attach(TestMods.C, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);
            var otherLayout = SdkLayout.From(TestDescriptors.Edited(_ => { }));
            var otherGame = SyntheticGame.Load(new GameLoadContext("attach-again"),
                SyntheticGame.Source([("gMain", 0x03001020), ("gSaveBlock1Ptr", 0x03001120)], [("FlagSet", 0x08100000, ""), ("NewGameInitData", 0x08100040, "")]));

            Assert.Contains("attached already", Assert.Throws<InvalidOperationException>(() => SdkTestHost.Attach(TestMods.C, otherLayout, FakeGame.Game.Binding, isValidatedBuild: false)).Message);
            Assert.Throws<InvalidOperationException>(() => SdkTestHost.Attach(TestMods.C, null, FakeGame.Game.Binding, isValidatedBuild: false));
            Assert.Throws<InvalidOperationException>(() => SdkTestHost.Attach(TestMods.C, FakeGame.Layout, otherGame.Binding, isValidatedBuild: false));
            // The same build again is the same game
            Assert.Same(game, SdkTestHost.Attach(TestMods.C, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false));
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void ThePluginsManifestIsTheSdksModAtTheSdksVersion()
    {
        Assert.Equal("emerald-expansion-sdk", ExpansionSdk.ModId);
        Assert.Equal(new ADMG101.ModApi.SemanticVersion(0, 2, 11), ExpansionSdk.Version);
        var manifest = ModManifest.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "emerald-expansion-sdk.mod.json")));
        Assert.Equal((ExpansionSdk.ModId, ExpansionSdk.ModGameId, ExpansionSdk.Version.ToString()), (manifest.Id, manifest.GameId, manifest.Version.ToString()));
        Assert.Empty(manifest.Dependencies);
        Assert.Equal(ExpansionSdk.ModGameId, new ExpansionSdkPlugin().GameId);
    }

    /// <summary>A game surface that lacks some names, as an older or different build would.</summary>
    private sealed class HidingSurface(IGameSurface inner, params string[] hidden) : IGameSurface
    {
        public string Description => "hiding " + inner.Description;

        public SymbolLookup FindData(string name, out uint address)
        {
            address = 0;
            return hidden.Contains(name) ? SymbolLookup.Missing : inner.FindData(name, out address);
        }

        public SymbolLookup FindFunction(string name) => hidden.Contains(name) ? SymbolLookup.Missing : inner.FindFunction(name);

        public bool TryGetFunctionAddress(string name, out uint address)
        {
            address = 0;
            return !hidden.Contains(name) && inner.TryGetFunctionAddress(name, out address);
        }

        public string? FunctionAt(uint address) => inner.FunctionAt(address);

        public RecompFunc Function(string name) => inner.Function(name);

        public ref RecompFunc PatchSlot(string name) => ref inner.PatchSlot(name);
    }
}
