using ADMG101.ModApi.Capabilities;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The SDK's capabilities through the runtime's capability registry: registered by the SDK, judged against each carried build's
/// facts, queried by what they offer and never by which recipe runs.
/// </summary>
public sealed class CapabilityRegistryTests : IDisposable
{
    public CapabilityRegistryTests() => CapabilityRegistry.Reset();

    public void Dispose() => CapabilityRegistry.Reset();

    [Fact]
    public void BuildFortyOneHasEveryCapabilityThroughTheRegistryAsItDoesThroughTheSdk()
    {
        Assert.Equal(Target.GameId, ExpansionSdk.DescribedGameIds.Max(StringComparer.Ordinal));
        SdkTestHost.Bind(TestMods.C, FakeGame.Game.Binding);
        ExpansionSdk.RegisterCapabilities();
        Assert.Equal(Capabilities.Registration.Capabilities.Select(c => c.Id), CapabilityRegistry.Game(ExpansionSdk.ModGameId)!.Capabilities.Keys.Order(StringComparer.Ordinal).Where(Capabilities.Registration.Capabilities.Select(c => c.Id).Contains).OrderBy(id => Capabilities.Registration.Capabilities.Select(c => c.Id).ToList().IndexOf(id)));
        // Pre-release, only build 46 matters: the views are generated from its descriptor alone
        string gameId = Target.GameId;
        var facts = new BuildFacts(new ExampleModTests.EverythingSurface(), ApiDescriptors.Load(gameId), isValidatedBuild: true);
        CapabilityRegistry.RegisterBuild(ExpansionSdk.ModGameId, facts);
        var direct = new RequirementEvaluator(facts, LibRecomp.Capabilities.GameCapabilities.From(Capabilities.Registration));
        foreach (var capability in Capabilities.All)
        {
            var result = CapabilityRegistry.Check(capability.Id);
            Assert.Equal(direct.Check(capability.Id).Outcome, result.Outcome);
            if (!Capabilities.BuildVariants.Any(group => group.Contains(capability.Id)))
            {
                Assert.True(result.Outcome == CompatibilityOutcome.Compatible && result.IsAvailable, $"{capability.Id} on {gameId}: {result.Describe()}");
            }
        }

        // Exactly one capability of each build-variant group
        foreach (var group in Capabilities.BuildVariants)
        {
            Assert.Single(group, id => CapabilityRegistry.Check(id).Outcome == CompatibilityOutcome.Compatible);
        }

        Assert.True(CapabilityRegistry.Has(Capabilities.EventsBattle + "|" + Capabilities.World));
    }

    [Fact]
    public void BuildFortyHasEverythingEveryServiceRequires()
    {
        // Every Requirements list of the SDK (and each battle gimmick's own) holds on build 46: adding a name a build lacks
        // would make the service refuse to start there
        var facts = new BuildFacts(new ExampleModTests.EverythingSurface(), ApiDescriptors.Load(Target.GameId), isValidatedBuild: true);
        var evaluator = new RequirementEvaluator(facts, null);
        const System.Reflection.BindingFlags Static = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var lists = typeof(ExpansionGame).Assembly.GetTypes()
            .SelectMany(type => type.GetProperties(Static).Where(p => p.PropertyType == typeof(ADMG101.ModApi.Capabilities.Requirements) && p.GetIndexParameters().Length == 0)
                .Select(p => ($"{type.Name}.{p.Name}", (ADMG101.ModApi.Capabilities.Requirements)p.GetValue(null)!)))
            .Concat(Enum.GetValues<BattleGimmick>().Select(g => ($"GameBattleGimmicks.RequirementsFor({g})", GameBattleGimmicks.RequirementsFor(g))))
            .ToList();
        Assert.Contains(lists, list => list.Item1 == "GameMegaEvolution.Requirements");
        Assert.NotEqual(CompatibilityOutcome.Compatible, evaluator.Evaluate(ModRequirements.Create(constants: ["ADMG_NO_SUCH_NAME"])).Outcome);
        Assert.NotEqual(CompatibilityOutcome.Compatible, evaluator.Evaluate(ModRequirements.Create(fields: ["BattleStruct.noSuchField"])).Outcome);
        foreach (var (name, requirements) in lists)
        {
            var result = evaluator.Evaluate(ModRequirements.From(requirements));
            Assert.True(result.Outcome == CompatibilityOutcome.Compatible, $"{name} on {Target.GameId}: {result.Describe()}");
        }
    }

    [Fact]
    public void ModsAskWhatTheBuildOffersAndGetTheReasonWhenItIsMissing()
    {
        ExpansionSdk.RegisterCapabilities();

        // Before the host registers the build nothing game-specific is judged, and runtime capabilities still answer
        Assert.Throws<CapabilityRegistryIncompleteException>(() => CapabilityRegistry.Has(Capabilities.Party));
        Assert.True(CapabilityRegistry.Has(RuntimeCapabilities.NativeFunctions));

        // A described build whose code lacks one battle callback
        CapabilityRegistry.RegisterBuild(ExpansionSdk.ModGameId,
            new BuildFacts(new HidingSurface("CB2_InitBattleInternal"), ApiDescriptors.Load(ExpansionSdk.DescribedGameIds[^1]), isValidatedBuild: false));
        Assert.False(CapabilityRegistry.Has(Capabilities.EventsBattle));
        Assert.Equal("sdk.events.battle: function CB2_InitBattleInternal is missing", CapabilityRegistry.Check(Capabilities.EventsBattle).Reason);
        Assert.True(CapabilityRegistry.Has(Capabilities.EventsBattle + "|" + Capabilities.EventsMap));
        Assert.Equal(CompatibilityOutcome.CompatibleUnvalidatedBuild, CapabilityRegistry.Check(Capabilities.Party).Outcome);
        Assert.Equal("capability sdk.teleport is not offered by the emerald-expansion-sdk SDK in this host", CapabilityRegistry.Check("sdk.teleport").Reason);
        Assert.Contains("CB2_InitBattleInternal", Assert.Throws<InvalidOperationException>(() => CapabilityRegistry.Require(Capabilities.EventsBattle)).Message);
    }

    // Every symbol but the named ones
    private sealed class HidingSurface(params string[] hidden) : IGameSurface
    {
        public string Description => "hiding " + string.Join(", ", hidden);

        public SymbolLookup FindData(string name, out uint address)
        {
            address = 0x02000000;
            return hidden.Contains(name) ? SymbolLookup.Missing : SymbolLookup.Found;
        }

        public SymbolLookup FindFunction(string name) => hidden.Contains(name) ? SymbolLookup.Missing : SymbolLookup.Found;

        public bool TryGetFunctionAddress(string name, out uint address)
        {
            address = 0x08000000;
            return !hidden.Contains(name);
        }

        public string? FunctionAt(uint address) => null;

        public LibRecomp.RecompFunc Function(string name) => throw new NotSupportedException();

        public ref LibRecomp.RecompFunc PatchSlot(string name) => throw new NotSupportedException();
    }
}
