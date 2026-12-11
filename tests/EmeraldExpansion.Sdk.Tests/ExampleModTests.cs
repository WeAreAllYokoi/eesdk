using System.IO.Compression;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using LibRecomp.Mods;
using ADMG101.ModApi.Capabilities;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The example mods and the scenario drivers as built (mods/emerald-expansion/sdk-examples): read as files, never loaded. None
/// of them may carry a build's addresses, so none may reference the game assembly or its Data constants.
/// </summary>
public sealed class ExampleModTests
{
    // Each mod's folder under sdk-examples and its id, which is also its assembly's name
    private static readonly (string Folder, string Id)[] Examples =
    [
        ("sdk-tour", "sdk-tour"),
        ("battle-journal", "battle-journal"),
        ("link-journal", "link-journal"),
        ("link-cancel-check", "link-cancel-check"),
        ("flag-milestones", "flag-milestones"),
        ("follower-pokemon-sdk", "follower-pokemon-sdk"),
        ("failure-isolation/flag-conflict-a", "sdk-flag-conflict-a"),
        ("failure-isolation/flag-conflict-b", "sdk-flag-conflict-b"),
    ];

    public static TheoryData<string, string> Mods => new(Examples);

    private static string Root => Metadata("SdkExamples");

    private static string Configuration => Metadata("SdkExamplesConfiguration");

    [Theory]
    [MemberData(nameof(Mods))]
    public void AnExampleReferencesTheSdkAndNeverTheGame(string folder, string id)
    {
        var (assemblies, types) = References(Output(folder, id));
        Assert.Contains("EmeraldExpansion.Sdk", assemblies);
        Assert.Contains("ADMG101.ModApi", assemblies);
        Assert.DoesNotContain(assemblies, name => name is "LibRecomp" or "AGBModern" or "ADMG101.Modding");
        Assert.DoesNotContain(assemblies, name => name.EndsWith("GameFunctions", StringComparison.Ordinal));
        Assert.DoesNotContain(types, name => name.StartsWith("RecompiledFuncs.", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Mods))]
    public void AnExamplePackageIsItsManifestAndItsAssemblyAndDependsOnTheSdk(string folder, string id)
    {
        string zip = Path.Combine(Root, folder, "bin", Configuration, "net10.0", "package", $"{id}-1.0.0.zip");
        using var archive = ZipFile.OpenRead(zip);
        Assert.Equal(new[] { "mod.json", $"{id}.dll" }.Order(StringComparer.Ordinal), archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));

        using var stream = archive.GetEntry("mod.json")!.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var manifest = ModManifest.Parse(buffer.ToArray());
        Assert.Equal(id, manifest.Id);
        Assert.Equal("emerald-expansion", manifest.GameId);

        // The caret range; hosts without the SDK refuse the mod for the missing dependency
        Assert.Equal([ExpansionSdk.Dependency], manifest.Dependencies);
        var (_, versions, isMinimumOnly) = ModReference.Parse(manifest.Dependencies[0]);
        Assert.False(isMinimumOnly);
        Assert.True(versions!.IsSatisfiedBy(new LibRecomp.SemanticVersion(ExpansionSdk.Version.Major, ExpansionSdk.Version.Minor, ExpansionSdk.Version.Patch)));
    }

    [Fact]
    public void EveryExampleManifestIsValidJsonWithTheSameIdAsItsAssembly()
    {
        foreach (var (folder, id) in Examples)
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Root, folder, "mod.json")));
            Assert.Equal(id, json.RootElement.GetProperty("id").GetString());
            Assert.True(File.Exists(Output(folder, id)), $"{id} is not built at {Output(folder, id)}.");
        }
    }

    /// <summary>
    /// Each example's and the template's <c>requires</c> block, and every SDK capability, hold on build 46's descriptor: every
    /// function prototype, member, constant and capability. This needs no prepared game, so a prototype the build changed (the
    /// follower example's 16-bit species and flag arguments, which build 39 widened to 32 bits) always fails here. (Validation is
    /// a separate verdict: isValidatedBuild is set so that an outcome other than Compatible is a requirement failure.)
    /// </summary>
    [Fact]
    public void EveryExampleAndEveryCapabilityHoldsOnBuild46sDescriptor() =>
        AssertEveryExampleHolds(new RequirementEvaluator(new BuildFacts(new EverythingSurface(), ApiDescriptors.Load(Target.GameId), isValidatedBuild: true), LibRecomp.Capabilities.GameCapabilities.From(Capabilities.Registration)));

    /// <summary>The same over build 46's prepared game assembly (read as metadata, never loaded), so every symbol exists too.</summary>
    [Fact]
    public void EveryExampleAndEveryCapabilityHoldsOnThePreparedBuild46Assembly()
    {
        string dll = Target.PreparedDll;
        if (!File.Exists(dll))
        {
            Assert.Skip($"The prepared build 46 game assembly is not at {dll} (EE_SDK_DLL overrides it). {Target.HowToPrepare}");
        }

        // Build 46 keeps its relocatable tables (gSpeciesInfo and the rest of sdk.data's) as Data properties over
        // RecompiledFuncs.Reloc fields; the metadata view, like the host's --mods check, finds them there
        var metadata = GameAssemblyMetadata.Read(dll);
        AssertEveryExampleHolds(new RequirementEvaluator(new BuildFacts(metadata, ApiDescriptors.Load(Target.GameId), isValidatedBuild: true), LibRecomp.Capabilities.GameCapabilities.From(Capabilities.Registration)));
    }

    private static void AssertEveryExampleHolds(RequirementEvaluator validator)
    {
        string gameId = Target.GameId;
        AssertEveryCapability(validator, gameId);

        foreach (var (folder, id) in Examples)
        {
            var requirements = ModRequirements.FromManifest(File.ReadAllBytes(Path.Combine(Root, folder, "mod.json")));
            Assert.False(requirements.IsEmpty, $"{id} declares no requirements.");
            var result = validator.Evaluate(requirements);
            Assert.True(result.Outcome == CompatibilityOutcome.Compatible, $"{id} on {gameId}: {result.Describe()}");
        }

        var template = validator.Evaluate(ModRequirements.FromManifest(File.ReadAllBytes(Path.Combine(TemplateRoot, "mod.json"))));
        Assert.True(template.Outcome == CompatibilityOutcome.Compatible, $"the template on {gameId}: {template.Describe()}");
    }

    /// <summary>
    /// The third-party template builds from the SDK package alone, which is for compiling only, and has no game assembly, the SDK
    /// dependency, and an id that is the assembly's name. (It isn't built here: it uses the released SDK
    /// package, not the SDK built here.)
    /// </summary>
    [Fact]
    public void TheTemplateBuildsFromTheSdkPackageAloneAndPackagesOnlyItself()
    {
        var project = System.Xml.Linq.XDocument.Load(Path.Combine(TemplateRoot, "MyMod.csproj"));
        var package = Assert.Single(project.Descendants("PackageReference"));
        Assert.Equal(("EmeraldExpansion.Sdk", "all", "runtime"),
            ((string?)package.Attribute("Include"), (string?)package.Attribute("PrivateAssets"), (string?)package.Attribute("ExcludeAssets")));
        Assert.Empty(project.Descendants("Reference"));
        Assert.Empty(project.Descendants("ProjectReference"));
        Assert.Contains("RejectGameAssemblyReference", project.Descendants("Target").Select(t => (string)t.Attribute("Name")!));

        var manifest = ModManifest.Parse(File.ReadAllBytes(Path.Combine(TemplateRoot, "mod.json")));
        Assert.Equal([ExpansionSdk.Dependency], manifest.Dependencies);
        Assert.Equal(manifest.Id, project.Descendants("ModId").Single().Value);
        Assert.Equal(manifest.Version.ToString(), project.Descendants("Version").Single().Value);
    }

    private static string TemplateRoot => Path.GetFullPath(Path.Combine(Root, "..", "..", "..", "templates", "emerald-expansion-mod"));

    [Fact]
    public void EveryCapabilityHoldsOnBuildFortysDescriptor()
    {
        // The descriptor-side facts (members and their API types, constants, prototypes) of build 46, the only build that
        // matters pre-release: the views are generated from its descriptor alone
        var validator = new RequirementEvaluator(new BuildFacts(new EverythingSurface(), ApiDescriptors.Load(Target.GameId), isValidatedBuild: true), LibRecomp.Capabilities.GameCapabilities.From(Capabilities.Registration));
        AssertEveryCapability(validator, Target.GameId);
    }

    // Every SDK feature holds on the build, and exactly one capability of each build-variant group does
    private static void AssertEveryCapability(RequirementEvaluator validator, string gameId)
    {
        bool Holds(string id) => validator.Evaluate(ModRequirements.Create(capabilities: [id])).Outcome == CompatibilityOutcome.Compatible;
        foreach (var capability in Capabilities.All.Where(c => !Capabilities.BuildVariants.Any(group => group.Contains(c.Id))))
        {
            var result = validator.Evaluate(ModRequirements.Create(capabilities: [capability.Id]));
            Assert.True(result.Outcome == CompatibilityOutcome.Compatible, $"{capability.Id} on {gameId}: {result.Describe()}");
        }

        foreach (var group in Capabilities.BuildVariants)
        {
            Assert.True(group.Count(Holds) == 1, $"{gameId} has {string.Join(", ", group.Where(Holds))} of {string.Join(" | ", group)}");
        }
    }

    [Theory]
    [MemberData(nameof(Mods))]
    public void AnExampleRequiresWhatItsSourceUses(string folder, string id)
    {
        var requirements = ModRequirements.FromManifest(File.ReadAllBytes(Path.Combine(Root, folder, "mod.json")));
        var files = Directory.GetFiles(Path.Combine(Root, folder), "*.cs").ToList();
        if (folder.StartsWith("failure-isolation", StringComparison.Ordinal))
        {
            files.AddRange(Directory.GetFiles(Path.Combine(Root, "failure-isolation"), "*.cs"));
        }

        string source = string.Join('\n', files.Select(File.ReadAllText));
        var capabilities = requirements.Capabilities.ToHashSet(StringComparer.Ordinal);

        // Every game function the source names in a call or hook is pinned with its prototype
        foreach (Match call in Regex.Matches(source, """[Ff]unctions\.(?:Call|Replace|Wrap|Hook|HookReturn)\(\s*(?:ctx,\s*)?"(\w+)"""))
        {
            Assert.Contains(requirements.Functions, f => f.Name == call.Groups[1].Value && f.Signature is not null);
        }

        // Every SDK feature it touches is declared
        (string Pattern, string Capability)[] features =
        [
            (@"Events\.SaveLoaded|Events\.Saving", Capabilities.EventsSave),
            (@"Events\.ContinueGame", Capabilities.EventsContinue),
            (@"Events\.NewGame", Capabilities.EventsNewGame),
            (@"Events\.MapEntered", Capabilities.EventsMap),
            (@"Events\.BattleStarted|Events\.BattleEnded", Capabilities.EventsBattle),
            (@"Events\.MonCreated", Capabilities.EventsMonCreated),
            (@"Events\.FlagChanged|Events\.VarChanged", Capabilities.EventsFlags),
            (@"\.Flags\.|\.Vars\.", Capabilities.Flags),
            (@"RunAtFieldBoundary|IsFieldIdle", Capabilities.FieldBoundary),
            (@"\.(Party|EnemyParty)\b", Capabilities.Party),
            (@"_game\.(Location|SaveBlocks|ObjectEvents|MapHeader|Main|State)\b", Capabilities.World),
            (@"\.(Species|Moves|Items|Abilities|Types|Natures|Trainers|WildEncounters|BattleMoveEffects)\[|TypeEffectiveness\(", Capabilities.Data),
        ];
        foreach (var (pattern, capability) in features)
        {
            if (Regex.IsMatch(source, pattern))
            {
                Assert.True(capabilities.Contains(capability), $"{id} uses {capability} ({pattern}) but does not require it.");
            }
        }
    }

    [Fact]
    public void TheFollowerExampleCarriesNoBuildFacts()
    {
        string source = File.ReadAllText(Path.Combine(Root, "follower-pokemon-sdk", "FollowerPokemonSdkMod.cs"));

        // No address, no ROM check, no recipe constants: the SDK resolves all of it in the running build
        Assert.DoesNotMatch(@"0x0[2389][0-9A-Fa-f]{6}", source);
        Assert.DoesNotContain("Recipe33", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SHA1", source, StringComparison.Ordinal);
        Assert.DoesNotContain("CallUnvalidated", source, StringComparison.Ordinal);

        var requirements = ModRequirements.FromManifest(File.ReadAllBytes(Path.Combine(Root, "follower-pokemon-sdk", "mod.json")));

        // s16 coordinates are converted to s16 as the C call converts them; the static FollowerSetGraphics is pinned like the rest
        Assert.Contains("(uint)(short)(x + _mapOffset), (uint)(short)(y + _mapOffset)", source, StringComparison.Ordinal);
        Assert.Contains(requirements.Functions, f => f.ToString() == "SpawnSpecialObjectEventParameterized(u16,u8,u8,s16,s16,u8)->u8");
        Assert.Contains(requirements.Functions, f => f.ToString() == "MoveObjectEventToMapCoords(ptr,s16,s16)->void");
        Assert.Contains(requirements.Functions, f => f.ToString() == "FollowerSetGraphics(ptr,u32,u32,u32)->void");
    }

    // Every function and data symbol exists: for checks of descriptor facts alone
    internal sealed class EverythingSurface : IGameSurface
    {
        public string Description => "every symbol";

        public SymbolLookup FindData(string name, out uint address)
        {
            address = 0x02000000;
            return SymbolLookup.Found;
        }

        public SymbolLookup FindFunction(string name) => SymbolLookup.Found;

        public bool TryGetFunctionAddress(string name, out uint address)
        {
            address = 0x08000000;
            return true;
        }

        public string? FunctionAt(uint address) => null;

        public LibRecomp.RecompFunc Function(string name) => throw new NotSupportedException();

        public ref LibRecomp.RecompFunc PatchSlot(string name) => throw new NotSupportedException();
    }

    private static string Output(string folder, string id) => Path.Combine(Root, folder, "bin", Configuration, "net10.0", $"{id}.dll");

    private static (List<string> Assemblies, List<string> Types) References(string path)
    {
        using var pe = new PEReader(File.OpenRead(path));
        var reader = pe.GetMetadataReader();
        var assemblies = reader.AssemblyReferences.Select(h => reader.GetString(reader.GetAssemblyReference(h).Name)).ToList();
        var types = reader.TypeReferences.Select(h => reader.GetTypeReference(h)).Select(t => reader.GetString(t.Namespace) + "." + reader.GetString(t.Name)).ToList();
        return (assemblies, types);
    }

    private static string Metadata(string key) => typeof(ExampleModTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == key).Value!;
}
