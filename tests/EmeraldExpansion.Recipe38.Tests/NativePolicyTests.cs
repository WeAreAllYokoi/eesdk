using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using ADMG101.HostContracts;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Capabilities;
using LibRecomp.Mods;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

/// <summary>Runs actual prepared game functions in a separate process, so synthetic SDK hook chains cannot contaminate them.</summary>
public sealed partial class NativePolicyTests
{
    private sealed class GameContext() : AssemblyLoadContext("recipe38-native")
    {
        protected override Assembly? Load(AssemblyName name) => null;
    }

    // Emerald Expansion build 46 (Expansion 1.18.0 with upstream's later fixes, tag build-46, commit 520b5191) and its ADMG-101 recipe, the only build these tests bind
    private const string Build46GameId = "emerald-expansion-1.18.0-d3a8882-admg101-r46";
    private const int Build46Recipe = 46;
    // The build 46 source checkout whose ELF and map sources the tests read: EE_R38_NATIVE_SOURCE names it
    private static readonly string NativeSourceDefault = Path.Combine(Path.GetTempPath(), "ee-build46-native-source-not-set");

    // The ADMG-101 checkout the tests run on (AdmgPlatformRoot)
    private static string PlatformRoot => typeof(NativePolicyTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "AdmgPlatform").Value!;

    [Fact]
    public void PreparedSelectorsFishingConsumersAndRecordAdaptersExecuteThroughTheSdk()
    {
        // The prepared game assembly and the ROM it was made from are the ones build 46's profile binds for development
        // (under ADMG_WORKSPACE, read only). EE_R38_VERIFY_WORK: a folder for the private saves, user data and reports.
        string? w = Environment.GetEnvironmentVariable("EE_R38_VERIFY_WORK");
        if (string.IsNullOrWhiteSpace(w))
            Assert.Skip("Set EE_R38_VERIFY_WORK to an output folder (and EE_R38_VERIFY_FEATURE to a selector; run-build46.sh runs them all). This test does not prepare or install a game.");
        string work = Path.GetFullPath(w!);
        var development = GameProfile.Load(Path.Combine(PlatformRoot, "target-profiles", Build46GameId + ".json")).Development;
        string? assemblyPath = development?.GameAssemblyPath, romPath = development?.RomPath;
        if (assemblyPath is null || !File.Exists(assemblyPath) || romPath is null || !File.Exists(romPath))
            Assert.Skip($"Build 46's prepared game is not at {assemblyPath} with its ROM at {romPath}. In the ADMG-101 checkout (AdmgPlatformRoot), build the ROM in WSL with "
                + $"`python3 -B tools/recipe/build_game.py {Build46GameId}`, then the assembly with `target-recipes/build-prepared.ps1 -Recipe {Build46GameId} "
                + "-Rom '<workspace>/romwork/Pokemon Emerald Expansion (USA)/build-46/pokeemerald.admgrom'`.");
        Directory.CreateDirectory(Path.Combine(work, "worker-output"));
        byte[] image = File.ReadAllBytes(assemblyPath);
        byte[] rom = File.ReadAllBytes(romPath);
        string? descriptorPath = Environment.GetEnvironmentVariable("EE_R38_VERIFY_DESCRIPTOR");
        SdkLayout layout;
        if (string.IsNullOrWhiteSpace(descriptorPath)) layout = SdkLayout.From(ADMG101.Modding.Descriptors.DescriptorCatalog.Instance.Load(Build46GameId)); // no host yet
        else
        {
            using var descriptorStream = File.OpenRead(descriptorPath);
            layout = SdkLayout.Parse(descriptorStream);
        }
        Assert.Equal(Build46GameId, layout.Identity.GameId);
        Assert.Equal(Build46Recipe, layout.Identity.Recipe);
        Assert.Equal(layout.Identity.RomSha1, Convert.ToHexStringLower(SHA1.HashData(rom)));
        string nativeSource = Environment.GetEnvironmentVariable("EE_R38_NATIVE_SOURCE") ?? NativeSourceDefault;
        Assert.Equal(layout.Identity.ElfSha256, Hash(File.ReadAllBytes(Path.Combine(nativeSource, "pokeemerald.elf"))));
        // Bind the verified descriptor for generated data views, as the host's target-registration step does.
        ExpansionSdk.Bind(layout, layout.Identity.RomSha1);

        // All configuration and mod files are private test inputs below this checkpoint, with no installation or save lookup.
        string isolated = Path.Combine(work, "native-test-userdata-" + Guid.NewGuid().ToString("N"));
        if ((Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") ?? "").StartsWith(BucketCFeaturePrefix, StringComparison.Ordinal)) // feature tests load the proof mods
            File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(isolated, "mods")).FullName, "emerald-expansion-sdk.zip"), SdkTestHost.ManifestOnlyPackage());
        foreach (string id in new[] { "native-proof-a", "native-proof-b" })
        {
            string folder = Directory.CreateDirectory(Path.Combine(isolated, "mods", id)).FullName;
            File.WriteAllText(Path.Combine(folder, "mod.json"), JsonSerializer.Serialize(new
            {
                id, game_id = "emerald-expansion", display_name = id, version = "1.0.0", authors = new[] { "tests" },
                minimum_recomp_version = "0.1.0", dependencies = new[] { "emerald-expansion-sdk:^0.2.0" },
            }));
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is "summary-party-request" or "overworld-manual-encounter" or "dexnav-gui-request" or "overworld-automatic-encounter" or "dexnav-field-search" or "time-encounters" or "map-preview-scene" or MultichoiceFeature or DynamicShopFeature or ConfigDataFeature or ConfigMoveDataFeature or ConfigFollowerFormsFeature or BehaviourProvidersFeature
            || (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") ?? "").StartsWith(SmokeFeaturePrefix, StringComparison.Ordinal)
            || IsScriptNativeFeature(Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE"))
            || (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") ?? "").StartsWith(FieldFeaturePrefix, StringComparison.Ordinal))
            File.WriteAllBytes(Path.Combine(isolated, "mods", "emerald-expansion-sdk.zip"), SdkTestHost.ManifestOnlyPackage());
        Recomp.RegisterConfigPath(isolated);
        Recomp.Start(new SemanticVersion(0, 1, 0), _ => { });
        // The checks change the mod order many times within milliseconds. Another program, such as a real-time virus
        // scanner, can briefly hold a freshly written mods.json, and the runtime's own retry waits for it instead of
        // failing the save.
        using var heldFiles = new HeldFileRetry();
        var mods = ModManager.Mods.ToDictionary(m => m.Manifest.Id);
        var assembly = new GameContext().LoadFromStream(new MemoryStream(image));
        var binding = GameAssemblyBinding.Find([assembly]);
        var funcs = assembly.GetType("RecompiledFuncs.Funcs")!;
        Recomp.RegisterFunctions(((uint, RecompFunc)[])funcs.GetField("Table")!.GetValue(null)!);
        Recomp.RegisterRAMFunctions(((uint, uint, RecompFunc)[])funcs.GetField("RAMFunctions")!.GetValue(null)!);
        rom.AsSpan(0, Math.Min(rom.Length, ExtendedRomFile.CartridgeSize)).CopyTo(Memory.ROM);
        if (rom.Length > ExtendedRomFile.CartridgeSize) // an extended ROM's data, mapped where the host maps it
            foreach (var segment in ExtendedRomFile.Read(rom))
                NativeMemory.MapImage(segment.Address, romPath, segment.FileOffset, (int)segment.Size, ADMG101.NativeHost.NativeContent.ExtensionOwner);
        SdkTestHost.Bind(ModApiMod.For(mods["native-proof-a"]), binding, layout.Descriptor, layout.Identity.RomSha1);
        var symbols = new GameSymbols(binding);
        uint nativeStart = symbols.Address("__native_start"), nativeEnd = symbols.Address("__native_end");
        NativeMemory.Map(nativeStart, checked((int)(nativeEnd - nativeStart)), "platform:native-section");
        Assert.True(Relocations.Register(assembly));
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is "summary-party-request" or "overworld-manual-encounter" or "dexnav-gui-request" or "overworld-automatic-encounter" or "dexnav-field-search" or "time-encounters" or "map-preview-scene" or MultichoiceFeature or DynamicShopFeature or ConfigDataFeature or ConfigMoveDataFeature or ConfigFollowerFormsFeature or BehaviourProvidersFeature
            || (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") ?? "").StartsWith(SmokeFeaturePrefix, StringComparison.Ordinal)
            || IsScriptNativeFeature(Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE"))
            || (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") ?? "").StartsWith(FieldFeaturePrefix, StringComparison.Ordinal))
            LoadSummaryNativeOwners(layout.Identity.RomSha1);
        bool bucketCTest = (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") ?? "").StartsWith(BucketCFeaturePrefix, StringComparison.Ordinal);
        if (bucketCTest) LoadSummaryNativeOwners(layout.Identity.RomSha1); // before the cores attach, as for the features above
        var first = ExpansionSdk.AttachCore(ModApiMod.For(mods["native-proof-a"]), layout, SdkTestHost.View(binding), false);
        var second = ExpansionSdk.AttachCore(ModApiMod.For(mods["native-proof-b"]), layout, SdkTestHost.View(binding), false);
        // A failed game assertion ends in a crash screen that waits for a button; fail the test with its message instead
        first.Functions.Hook("AssertfCrashScreen", context =>
        {
            var message = new System.Text.StringBuilder();
            for (uint at = context.Argument(1); message.Length < 200 && context.Read8(at) is not 0 and var letter; at++) message.Append((char)letter);
            throw new InvalidOperationException($"The game's assertion failed: {message} ({string.Join(", ", Enumerable.Range(2, 6).Select(context.Argument))}), returning to 0x{context.Argument(0):X8}.");
        });
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is { } smoke && smoke.StartsWith(SmokeFeaturePrefix, StringComparison.Ordinal))
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifySettingsSmoke(first, binding, context, work, smoke[SmokeFeaturePrefix.Length..])));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == ConfigDataFeature)
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyConfigDataVariants(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == ConfigFollowerFormsFeature)
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyFollowerWeatherForms(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is { } field && field.StartsWith(FieldFeaturePrefix, StringComparison.Ordinal))
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyFieldGroup(first, binding, context, work, field[FieldFeaturePrefix.Length..])));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == ConfigMoveDataFeature)
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyConfigMoveData(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == DynamicShopFeature)
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyDynamicShop(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "map-preview-scene")
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyMapPreviewScene(first, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "time-encounters")
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyTimeEncounters(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "dexnav-field-search")
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyDexNavFieldSearch(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is { } scriptFeature && IsScriptNativeFeature(scriptFeature))
        {
            try
            {
                // The host's order: scripts install with the game's functions, the mod defines its scripts and codes while loading,
                // and they compose as the relocations freeze.
                EmeraldExpansion.Sdk.Scripts.ScriptRegistry.Install(EmeraldExpansion.Sdk.Scripts.ScriptEncoding.For(layout), _ => { }, Console.WriteLine,
                    EmeraldExpansion.Sdk.Scripts.ScriptGameFunctions.For(new GameSymbols(binding, layout.Descriptor)));
                var prepared = PrepareScriptNativeFeature(first, scriptFeature);
                Relocations.Freeze();
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyScriptNativeFeature(first, binding, context, work, scriptFeature, prepared)));
            }
            finally
            {
                EmeraldExpansion.Sdk.Scripts.ScriptRegistry.Reset();
                EmeraldExpansion.Sdk.GameCodes.Reset();
                ADMG101.Modding.Persistence.NativeSaveStore.Current = null;
                UnloadSummaryNativeOwners(layout.Identity.RomSha1);
            }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == MultichoiceFeature)
        {
            try
            {
                // The host's order: scripts install, mods prepare theirs while loading, and they compose as the relocations freeze.
                EmeraldExpansion.Sdk.Scripts.ScriptRegistry.Install(EmeraldExpansion.Sdk.Scripts.ScriptEncoding.For(layout), _ => { }, _ => { });
                first.Multichoice.Prepare();
                Relocations.Freeze();
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyDynamicMultichoice(first, second, context)));
            }
            finally
            {
                EmeraldExpansion.Sdk.Scripts.ScriptRegistry.Reset();
                UnloadSummaryNativeOwners(layout.Identity.RomSha1);
            }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "dexnav-gui-request")
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyDexNavGuiRequest(first, binding, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is "overworld-manual-encounter" or "overworld-automatic-encounter" or "dexnav-field-search")
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyDeclaredManualEncounterOnLoadedMap(first, context, work, automatic: Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "overworld-automatic-encounter")));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") is { } bucketC && bucketC.StartsWith(BucketCFeaturePrefix, StringComparison.Ordinal))
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyBucketCFeature(first, second, binding, context, bucketC[BucketCFeaturePrefix.Length..])));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == BehaviourProvidersFeature)
        {
            try
            {
                var probe = PrepareBehaviourProviders(first, second, binding, work);
                Relocations.Freeze(); // the behaviour dispatch hooks the claimed kinds' functions here
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifyBehaviourProviders(first, context, probe, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == MegaEvolutionFeature)
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyMegaEvolution(first, second, context)));
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "battle-gimmicks")
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyBattleGimmicks(first, second, context, work)));
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "enemy-hp-percentage-display")
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyEnemyHpPolicy(first, second, binding, context)));
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "dexnav-registered-selection")
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyDexNavRegisteredSelection(first, binding, context, work)));
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == FeatureBindingSaveFeature)
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyFeatureBindingSave(first, binding, context, work)));
            return;
        }
        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "dexnav-search-levels")
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyDexNavSearchHistory(first, second, binding, context, work)));
            return;
        }

        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "overworld-encounter-controls")
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyOverworldEncounterControls(first, second, binding, context)));
            return;
        }

        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == "summary-party-request")
        {
            try
            {
                OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                    context => VerifySummaryPartyRequest(first, second, context, work)));
            }
            finally { UnloadSummaryNativeOwners(layout.Identity.RomSha1); }
            return;
        }

        if (Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE") == PokemonFactoryFeature)
        {
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 },
                context => VerifyPokemonFactory(first, context, work)));
            return;
        }

        if (layout.Descriptor.FunctionAliases.Count > 0)
        {
            var metadata = GameAssemblyMetadata.Read(new MemoryStream(image), "build-46.dll");
            foreach (var alias in layout.Descriptor.FunctionAliases.Values)
            {
                Assert.True(first.Functions.Exists(alias.Name), alias.Name);
                uint address = first.Symbols.Address(alias.Name);
                Assert.Equal(alias.GeneratedName, binding.FunctionAt(address));
                var pin = alias.Name + layout.Descriptor.Functions[alias.Name].Signature;
                foreach (var surface in new IGameSurface[] { binding, metadata })
                {
                    var result = new RequirementEvaluator(new BuildFacts(surface, layout.Descriptor, false), null)
                        .Evaluate(ModRequirements.Create(functions: [pin]));
                    Assert.True(result.CanLoad, result.Describe());
                }
            }
            OnGameThread(() => GuestContext.Run(new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 }, context =>
            {
                Assert.True(layout.Descriptor.TryGetNamedValue("MOVE_TACKLE", out long tackle));
                Assert.True(layout.Descriptor.TryGetNamedValue("MOVE_SLASH", out long slash));
                foreach (string alias in new[] { "src_battle_ai_items_c__GetMoveCriticalHitStage", "src_battle_ai_main_c__GetMoveCriticalHitStage" })
                {
                    Assert.Equal(0u, first.Functions.Call(context, alias, checked((uint)tackle)).Value);
                    Assert.Equal(1u, first.Functions.Call(context, alias, checked((uint)slash)).Value);
                }
            }));
        }

        OnGameThread(() =>
        {
            var registers = new RecompContext { R13 = 0x03007E00, R14 = 0x08000001 };
            uint streak = symbols.Address("gChainFishingDexNavStreak");
            uint fishing = symbols.Address("gIsFishingEncounter");
            GuestContext.Run(registers, context =>
            {
                foreach (var policy in first.FeaturePolicies.Available)
                {
                    // The build preserves each source default; some Summary controls are enabled upstream.
                    Assert.Equal(first.FeaturePolicies.Default(context, policy), first.FeaturePolicies.Current(context, policy));
                }
                Memory.Write8(streak, 10);
                Memory.Write8(fishing, 1);
                Assert.Equal(0u, first.Functions.Call(context, "CalculateChainFishingShinyRolls").Value);
                first.Functions.Call(context, "UpdateChainFishingStreak");
                Assert.Equal((byte)10, Memory.Read8(streak));
                first.Config.Configure("I_FISHING_CHAIN", 1u);
                first.Config.Configure("POKEDEX_PLUS_HGSS", 1u);
                second.Config.Configure("P_SUMMARY_SCREEN_IV_EV_INFO", 1u);
                second.Config.Configure("OW_BERRY_MUTATIONS", 1u);
                Assert.True((first.Config.Current(context, "I_FISHING_CHAIN") != 0));
                Assert.True((second.Config.Current(context, "POKEDEX_PLUS_HGSS") != 0));
                Assert.True((first.Config.Current(context, "P_SUMMARY_SCREEN_IV_EV_INFO") != 0));
                Assert.True((first.Config.Current(context, "OW_BERRY_MUTATIONS") != 0));
                Assert.False((first.Config.Current(context, "P_CAN_FORGET_HIDDEN_MOVE") != 0));
                Assert.Equal(20u, first.Functions.Call(context, "CalculateChainFishingShinyRolls").Value);
                Memory.Write8(streak, 254);
                first.Functions.Call(context, "UpdateChainFishingStreak");
                first.Functions.Call(context, "UpdateChainFishingStreak");
                Assert.Equal((byte)255, Memory.Read8(streak));
                Assert.Equal(40u, first.Functions.Call(context, "CalculateChainFishingShinyRolls").Value);
                Memory.Write8(fishing, 0);
                Assert.Equal(0u, first.Functions.Call(context, "CalculateChainFishingShinyRolls").Value);
                ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
                second.Config.Configure("I_FISHING_CHAIN", 0u);
                Assert.False((first.Config.Current(context, "I_FISHING_CHAIN") != 0));
                Assert.True((first.Config.Current(context, "POKEDEX_PLUS_HGSS") != 0));

                uint surf = (uint)first.Ids.Moves["MOVE_SURF"], tackle = (uint)first.Ids.Moves["MOVE_TACKLE"];
                Assert.Equal(1u, first.Functions.Call(context, "CannotForgetMove", surf).Value);
                Assert.Equal(0u, first.Functions.Call(context, "CannotForgetMove", tackle).Value);
                second.Config.Configure("P_CAN_FORGET_HIDDEN_MOVE", 1u);
                Assert.Equal(0u, first.Functions.Call(context, "CannotForgetMove", surf).Value);
                second.Config.Configure("P_CAN_FORGET_HIDDEN_MOVE", 0u); // the top mod selects again
                Assert.Equal(1u, first.Functions.Call(context, "CannotForgetMove", surf).Value);

                var outbreak = first.FeatureRecords.StaticOutbreak(context, 0);
                Assert.NotNull(outbreak);
                Assert.Equal((uint)first.Ids.Species["SPECIES_SEEDOT"], outbreak.Species);
                Assert.Equal((byte)3, outbreak.Level);
                Assert.Equal((byte)100, outbreak.Probability);
                Assert.Equal((byte)1, outbreak.Duration);
                Assert.Null(first.FeatureRecords.StaticOutbreak(context, uint.MaxValue));
                uint bulbasaur = (uint)first.Ids.Species["SPECIES_BULBASAUR"];
                Assert.Equal(bulbasaur, first.FeatureRecords.FormChangeTarget(context, new FormChangeQuery { Species = bulbasaur }));

                // Exercise the retained berry consumer against measured tree fields, without a scene or a save file.
                var save1Layout = layout.Descriptor.Struct("SaveBlock1");
                var treeLayout = layout.Descriptor.Struct("BerryTree");
                uint save1 = NativeMemory.Allocate(save1Layout.Size, "native-proof-berry-state");
                Memory.Write32(symbols.Address("gSaveBlock1Ptr"), save1);
                VerifyBindings(first, second, context);
                uint tree = save1 + (uint)save1Layout["berryTrees"].Offset;
                byte[] SetMutation(uint a, uint b, bool stopped = false)
                {
                    var bytes = new byte[treeLayout.Size];
                    RecordWords.Set(treeLayout, bytes, "mutationA", a);
                    RecordWords.Set(treeLayout, bytes, "mutationB", b);
                    RecordWords.Set(treeLayout, bytes, "stopGrowth", stopped ? 1u : 0u);
                    for (int i = 0; i < bytes.Length; i++) Memory.Write8(tree + (uint)i, bytes[i]);
                    return bytes;
                }
                Assert.True(layout.Descriptor.TryGetNamedValue("BERRY_ID_POMEG", out long pomeg));
                SetMutation(1, 0);
                Assert.Equal((uint)pomeg, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);
                SetMutation(1, 0, stopped: true);
                Assert.Equal(0u, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);
                SetMutation(3, 3); // Reserved identity 15 must not index beyond the retained 14-row table.
                Assert.Equal(0u, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);
                byte[] retained = SetMutation(1, 0);
                ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again: its selection wins
                first.Config.Configure("OW_BERRY_MUTATIONS", 0u);
                Assert.Equal(0u, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);
                Assert.Equal(retained, Enumerable.Range(0, retained.Length).Select(i => Memory.Read8(tree + (uint)i)).ToArray());
                first.Config.Configure("OW_BERRY_MUTATIONS", 1u);
                Assert.Equal((uint)pomeg, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);

                uint Named(string name)
                {
                    Assert.True(layout.Descriptor.TryGetNamedValue(name, out long value), name);
                    return checked((uint)value);
                }
                var objectLayout = layout.Descriptor.Struct("ObjectEvent");
                var coordsLayout = layout.Descriptor.Struct("Coords16");
                uint objects = symbols.Address("gObjectEvents");
                void ObjectAt(int index, uint treeId, ushort x, ushort y)
                {
                    var bytes = new byte[objectLayout.Size];
                    RecordWords.Set(objectLayout, bytes, "active", 1);
                    RecordWords.Set(objectLayout, bytes, "movementType", (uint)first.Ids.MovementTypes["MOVEMENT_TYPE_BERRY_TREE_GROWTH"]);
                    RecordWords.Set(objectLayout, bytes, "trainerRange_berryTreeId", treeId);
                    uint address = objects + checked((uint)(index * objectLayout.Size));
                    for (int i = 0; i < bytes.Length; i++) Memory.Write8(address + (uint)i, bytes[i]);
                    uint coords = address + (uint)objectLayout["currentCoords"].Offset;
                    Memory.Write16(coords + (uint)coordsLayout["x"].Offset, x);
                    Memory.Write16(coords + (uint)coordsLayout["y"].Offset, y);
                }
                uint planted = Named("BERRY_STAGE_PLANTED");
                var neighbor = new byte[treeLayout.Size];
                RecordWords.Set(treeLayout, neighbor, "berry", Named("BERRY_ID_MAGO"));
                RecordWords.Set(treeLayout, neighbor, "stage", planted);
                for (int i = 0; i < neighbor.Length; i++) Memory.Write8(tree + (uint)treeLayout.Size + (uint)i, neighbor[i]);
                ObjectAt(0, 0, 10, 10);
                ObjectAt(1, 1, 11, 10);
                uint rng = symbols.Address("gRngValue");
                first.Functions.Call(context, "RemoveBerryTree", 0);
                Memory.Write32(rng, 0);
                first.Functions.Call(context, "PlantBerryTree", 0, Named("BERRY_ID_IAPAPA"), planted, 1);
                Assert.Equal((uint)pomeg, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);

                ObjectAt(1, 1, 20, 10); // Same compatible berry, outside the four adjacent tiles.
                first.Functions.Call(context, "RemoveBerryTree", 0);
                Memory.Write32(rng, 0);
                first.Functions.Call(context, "PlantBerryTree", 0, Named("BERRY_ID_IAPAPA"), planted, 1);
                Assert.Equal(0u, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);

                first.Config.Configure("OW_BERRY_MUTATIONS", 0u);
                ObjectAt(1, 1, 11, 10);
                first.Functions.Call(context, "RemoveBerryTree", 0);
                Memory.Write32(rng, 0);
                first.Functions.Call(context, "PlantBerryTree", 0, Named("BERRY_ID_IAPAPA"), planted, 1);
                Assert.Equal(0u, first.Functions.Call(context, "GetTreeMutationValue", 0).Value);
                Assert.Equal(0u, Memory.Read32(rng)); // Disabled mutation logic must not consume a random roll.
                VerifyScriptIdentity(first, context);
                VerifyFishingShinyFeature(first, second, binding, context, save1);
                // One selected feature can complete without claiming unrelated pending domain scenarios passed.
                string? selectedFeature = Environment.GetEnvironmentVariable("EE_R38_VERIFY_FEATURE");
                if (selectedFeature == "fishing-chain/additional-shiny-checks-while-fishing") return;
                if (selectedFeature == RuntimeConfigFeature) { VerifyRuntimeConfig(first, second, context); return; }
                if (string.IsNullOrWhiteSpace(selectedFeature) || selectedFeature == BerryCultivationFeature)
                    VerifyBerryCultivation(first, second, binding, context, save1);
                if (selectedFeature == BerryCultivationFeature) return;
                if (!string.IsNullOrWhiteSpace(selectedFeature))
                    throw new InvalidOperationException("Unknown native acceptance feature: " + selectedFeature);
                VerifyClockState(first, second, binding, context, work, save1);
            });
            Assert.Equal(0x03007E00u, registers.R13);
        });
        Console.WriteLine("Executed the prepared build 46 policy/binding selectors, difficulty and wild-AI consumers, real script VM/effect boundaries, fishing, HM predicate, berry planting/read, form/outbreak queries, host-backed native clock and native save/state gateway with controlled memory. No boot, normal scene/frame, harvesting or full gameplay qualification is claimed.");
    }

    private static void VerifyScriptIdentity(ExpansionGame game, GuestContext context)
    {
        var encoding = ScriptEncoding.For(game.Layout);
        if (game.Layout.StateLayout is null)
        {
            Assert.False(encoding.HasTextEncoding);
            Assert.Throws<NotSupportedException>(() => encoding.EncodeText("Dialogue"));
        }
        var dialogue = new ContentKey("story", "dialogue");
        var entry = new ContentKey("story", "entry");
        ScriptProgram Build(Action<ScriptBuilder> action)
        {
            var builder = new ScriptBuilder(encoding, "story");
            action(builder);
            return builder.Build();
        }
        var body = Build(s => s.SetVar("VAR_0x8006", 0x3456).Return());
        var main = Build(s => s.Call("story:dialogue").End());
        void Write(uint address, byte[] bytes)
        {
            Assert.True(NativeMemory.TryGetSpan(address, bytes.Length, out var span));
            bytes.CopyTo(span);
        }
        var first = new ScriptRegistry(encoding, _ => { }, _ => { }).Place(
            [(new ContentKey("a", "unrelated"), Build(s => s.End())), (dialogue, body), (entry, main)],
            ScriptRegistry.AllocateScript, Write);
        Assert.True(game.Layout.Descriptor.TryGetNamedValue("SCREFF_V1", out long effects));
        Assert.True(game.Layout.Descriptor.TryGetNamedValue("VAR_0x8006", out long markerId));
        ushort marker = checked((ushort)markerId);
        game.Vars.Set(context, marker, 0);
        game.Functions.Call(context, "RunScriptImmediatelyUntilEffect_Internal", (uint)effects, first.Placed[entry], 0);
        Assert.Equal(0x3456u, game.Vars.Get(context, marker));
        var pointers = new GuestPointers(_ => true);
        byte[] reference;
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                pointers.Write(writer, first.Placed[entry], "fixture.dialogue");
            reference = stream.ToArray();
        }
        // Controlled resource-lifetime fixture: all references have been encoded before releasing the first composition.
        foreach (uint address in first.Placed.Values) NativeMemory.Free(address);
        uint interloper = NativeMemory.Allocate(70000, "native-proof-script-identity-interloper");
        using (var reader = new BinaryReader(new MemoryStream(reference)))
            Assert.Throws<UnavailableDurableReferenceException>(() => pointers.Read(reader, "fixture.dialogue"));
        var second = new ScriptRegistry(encoding, _ => { }, _ => { }).Place(
            [(entry, main), (dialogue, body)], ScriptRegistry.AllocateScript, Write);
        uint restored;
        using (var reader = new BinaryReader(new MemoryStream(reference))) restored = pointers.Read(reader, "fixture.dialogue");
        Assert.Equal(second.Placed[entry], restored);
        Assert.NotEqual(first.Placed[entry], restored);
        game.Vars.Set(context, marker, 0);
        game.Functions.Call(context, "RunScriptImmediatelyUntilEffect_Internal", (uint)effects, restored, 0);
        Assert.Equal(0x3456u, game.Vars.Get(context, marker));
        foreach (uint address in second.Placed.Values) NativeMemory.Free(address);
        NativeMemory.Free(interloper);
    }

    private static void VerifyFishingShinyFeature(ExpansionGame first, ExpansionGame second, GameAssemblyBinding binding, GuestContext context, uint save1)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint streak = first.Symbols.Address("gChainFishingDexNavStreak"), fishing = first.Symbols.Address("gIsFishingEncounter");
        uint dexnav = first.Symbols.Address("gDexNavSpecies");
        byte oldStreak = Memory.Read8(streak), oldFishing = Memory.Read8(fishing);
        uint oldDexnav = Memory.Read32(dexnav);
        ushort repel = checked((ushort)Named("VAR_REPEL_STEP_COUNT"));
        uint oldRepel = first.Vars.Get(context, repel);
        RecompFunc oldRandom = binding.PatchSlot("Random32");
        bool charm = false, independentBonusActive = true;
        var descriptor = first.Layout.Descriptor;
        uint save2Pointer = first.Symbols.Address("gSaveBlock2Ptr");
        uint save2 = Memory.Read32(save2Pointer);
        if (save2 == 0)
        {
            save2 = NativeMemory.Allocate(descriptor.Struct("SaveBlock2").Size, "native-proof-fishing-saveblock2");
            Memory.Write32(save2Pointer, save2); // A valid native query context, retained for the isolated process lifetime.
        }
        var slot = descriptor.Struct("ItemSlot");
        uint charmSlot = save1 + (uint)descriptor.Struct("SaveBlock1")["bag"].Offset + (uint)descriptor.Struct("Bag")["keyItems"].Offset;
        Assert.True(NativeMemory.TryGetSpan(charmSlot, slot.Size, out var previousCharmBytes));
        byte[] previousCharm = previousCharmBytes.ToArray();
        int draws = 0, successAt = 0, dexCalls = 0;
        var cases = new List<object>();
        try
        {
            binding.PatchSlot("Random32") = call => { draws++; call.R0 = draws == successAt ? 0u : 0xFFFFu; };
            Call("SetBagItemsPointers");
            // A second mod's owned public wrapper supplies an independent bonus. No DexNav scene is claimed.
            second.Functions.Wrap("CalculateDexNavShinyRolls", (call, next) =>
            {
                if (!independentBonusActive) { next(); return; }
                dexCalls++;
                call.Result = 3;
            });
            first.Vars.Set(context, repel, 0);
            Memory.Write32(dexnav, 0);
            Assert.False((first.Config.Default(context, "I_FISHING_CHAIN") != 0));
            void Select(bool enabled)
            {
                ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again
                first.Config.Configure("I_FISHING_CHAIN", (enabled) ? 1u : 0u);
            }
            void Probe(string label, byte chain, bool isFishing, int expectedRolls, int success = 0, bool initiallyShiny = false)
            {
                Memory.Write8(streak, chain);
                Memory.Write8(fishing, isFishing ? (byte)1 : (byte)0);
                Memory.Write32(charmSlot + (uint)slot["itemId"].Offset, charm ? Named("ITEM_SHINY_CHARM") : Named("ITEM_NONE"));
                Memory.Write16(charmSlot + (uint)slot["quantity"].Offset,
                    checked((ushort)((charm ? 1u : 0u) ^ Memory.Read32(save2 + (uint)descriptor.Struct("SaveBlock2")["encryptionKey"].Offset))));
                Assert.Equal(charm ? 1u : 0u, Call("CheckBagHasItem", Named("ITEM_SHINY_CHARM"), 1));
                Assert.True(NativeMemory.TryGetSpan(save1, descriptor.Struct("SaveBlock1").Size, out var beforeWorld));
                byte[] savedWorld = beforeWorld.ToArray();
                draws = dexCalls = 0;
                successAt = success;
                uint result = Call("ComputePlayerShinyOdds", initiallyShiny ? 0u : 0xFFFFu, 0);
                int expectedDraws = initiallyShiny ? 0 : success > 0 && success <= expectedRolls ? success : expectedRolls;
                Assert.Equal(expectedDraws, draws);
                Assert.Equal(initiallyShiny || success > 0 && success <= expectedRolls ? 1u : 0u, result);
                Assert.Equal(chain, Memory.Read8(streak)); // Queries do not clear or advance shared encounter state.
                Assert.True(NativeMemory.TryGetSpan(save1, savedWorld.Length, out var afterWorld));
                Assert.Equal(savedWorld, afterWorld.ToArray());
                Assert.Equal(Memory.Read32(dexnav) == 0 ? 0 : 1, dexCalls);
                cases.Add(new { label, chain, isFishing, expectedRolls, success, initiallyShiny, actualDraws = draws, shiny = result == 1 });
            }
            Select(false);
            Probe("disabled", 20, true, 0);
            Select(true);
            foreach (byte chain in new byte[] { 0, 1, 19, 20, 21, 255 })
            {
                int rolls = 2 * Math.Min((int)chain, 20); // Exact pinned source cap: fishing.c FISHING_CHAIN_SHINY_STREAK_MAX.
                Probe("enabled-exhausted", chain, true, rolls);
                Probe("non-fishing", chain, false, 0);
                if (rolls > 0) Probe("last-extra-roll-succeeds", chain, true, rolls, success: rolls);
            }
            Probe("early-extra-roll-succeeds", 20, true, 40, success: 1);
            Probe("initial-personality-already-shiny", 20, true, 40, initiallyShiny: true);
            ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
            second.Config.Configure("I_FISHING_CHAIN", 0u);
            Probe("second-mod-disables-without-clearing-chain", 20, true, 0);
            Select(true);
            Probe("reenabled-dormant-chain", 20, true, 40, success: 40);
            charm = true;
            Probe("shiny-charm-adds-two-rolls", 20, true, 42, success: 42);
            Memory.Write32(dexnav, Named("SPECIES_BULBASAUR"));
            Probe("independent-dexnav-hook-and-charm-add-to-fishing", 20, true, 45, success: 45);
            Select(false);
            Probe("disabling-fishing-preserves-other-bonuses", 20, true, 5, success: 5);
            string? report = Environment.GetEnvironmentVariable("EE_R38_FISHING_REPORT");
            if (!string.IsNullOrWhiteSpace(report))
            {
                Assert.False(File.Exists(report));
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
                File.WriteAllText(report, JsonSerializer.Serialize(new { featureKey = "fishing-chain/additional-shiny-checks-while-fishing", cases }, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        finally
        {
            binding.PatchSlot("Random32") = oldRandom;
            independentBonusActive = false;
            for (int i = 0; i < previousCharm.Length; i++) Memory.Write8(charmSlot + (uint)i, previousCharm[i]);
            Memory.Write8(streak, oldStreak);
            Memory.Write8(fishing, oldFishing);
            Memory.Write32(dexnav, oldDexnav);
            first.Vars.Set(context, repel, oldRepel);
            ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again
            first.Config.Configure("I_FISHING_CHAIN", 1u);
        }
    }

    private static void VerifyClockState(ExpansionGame first, ExpansionGame second, GameAssemblyBinding binding, GuestContext context, string work, uint save1)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        void WeekdayScript(uint weekday, bool changesSavedTime)
        {
            ushort marker = checked((ushort)Named("VAR_0x8006"));
            uint script = NativeMemory.Allocate(15, "native-proof-weekday-script");
            var bytes = new List<byte> { checked((byte)Named("SCR_OP_CALLNATIVE")) };
            bytes.AddRange(BitConverter.GetBytes(checked((first.Symbols.Address("ScrCmd_fwdweekday") | 1u) + Named("SCRIPT_NATIVE_EFFECTS_OFFSET"))));
            bytes.AddRange(BitConverter.GetBytes(weekday));
            bytes.Add(checked((byte)Named("SCR_OP_SETVAR")));
            bytes.AddRange(BitConverter.GetBytes(marker));
            bytes.AddRange(BitConverter.GetBytes((ushort)0xCAFE));
            bytes.Add(checked((byte)Named("SCR_OP_END")));
            Assert.Equal(15, bytes.Count);
            for (int i = 0; i < bytes.Count; i++) Memory.Write8(script + (uint)i, bytes[i]);
            ushort resultVariable = checked((ushort)Named("VAR_RESULT"));
            first.Vars.Set(context, resultVariable, 0xBEAD);
            Assert.Equal(changesSavedTime ? 0u : 1u, Call("Script_HasNoEffect", script));
            first.Vars.Set(context, marker, 0);
            Call("RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), script, 0);
            Assert.Equal(0xCAFEu, first.Vars.Get(context, marker)); // The handler consumed the whole word before the next opcode.
            Assert.Equal(0xBEADu, first.Vars.Get(context, resultVariable));
        }
        void TimeScript(uint hour, uint minute, bool changesSavedTime)
        {
            ushort marker = checked((ushort)Named("VAR_0x8006"));
            ushort resultVariable = checked((ushort)Named("VAR_RESULT"));
            uint script = NativeMemory.Allocate(19, "native-proof-time-script");
            var bytes = new List<byte> { checked((byte)Named("SCR_OP_CALLNATIVE")) };
            bytes.AddRange(BitConverter.GetBytes(checked((first.Symbols.Address("ScrCmd_fwdtime") | 1u) + Named("SCRIPT_NATIVE_EFFECTS_OFFSET"))));
            bytes.AddRange(BitConverter.GetBytes(hour));
            bytes.AddRange(BitConverter.GetBytes(minute));
            bytes.Add(checked((byte)Named("SCR_OP_SETVAR")));
            bytes.AddRange(BitConverter.GetBytes(marker));
            bytes.AddRange(BitConverter.GetBytes((ushort)0xCAFE));
            bytes.Add(checked((byte)Named("SCR_OP_END")));
            Assert.Equal(19, bytes.Count);
            for (int i = 0; i < bytes.Count; i++) Memory.Write8(script + (uint)i, bytes[i]);
            first.Vars.Set(context, resultVariable, 0xBEAD);
            Assert.Equal(changesSavedTime ? 0u : 1u, Call("Script_HasNoEffect", script));
            first.Vars.Set(context, marker, 0);
            Call("RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), script, 0);
            Assert.Equal(0xCAFEu, first.Vars.Get(context, marker));
            Assert.Equal(0xBEADu, first.Vars.Get(context, resultVariable));
        }
        void FollowerNoopScript(string command, byte[] operands)
        {
            ushort marker = checked((ushort)Named("VAR_0x8006"));
            var bytes = new List<byte> { checked((byte)Named("SCR_OP_CALLNATIVE")) };
            bytes.AddRange(BitConverter.GetBytes(checked((first.Symbols.Address(command) | 1u) + Named("SCRIPT_NATIVE_EFFECTS_OFFSET"))));
            bytes.AddRange(operands);
            bytes.Add(checked((byte)Named("SCR_OP_SETVAR")));
            bytes.AddRange(BitConverter.GetBytes(marker));
            bytes.AddRange(BitConverter.GetBytes((ushort)0xBEEF));
            bytes.Add(checked((byte)Named("SCR_OP_END")));
            uint script = NativeMemory.Allocate(bytes.Count, "native-proof-follower-noop");
            for (int i = 0; i < bytes.Count; i++) Memory.Write8(script + (uint)i, bytes[i]);
            Assert.Equal(1u, Call("Script_HasNoEffect", script));
            first.Vars.Set(context, marker, 0);
            Call("RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), script, 0);
            Assert.Equal(0xBEEFu, first.Vars.Get(context, marker));
            NativeMemory.Free(script);
        }
        Assert.Equal(0u, Call("ADMG_NPCFollowerStateAvailable"));
        FollowerNoopScript("ScriptHideNPCFollower", [3]);
        FollowerNoopScript("ScriptChangeFollowerNPCBattlePartner", [1, 0]);
        first.Config.Configure("FNPC_ENABLE_NPC_FOLLOWERS", 1u);
        Assert.Equal(0u, Call("ADMG_NPCFollowerStateAvailable")); // Policy cannot invent the missing host provider.
        Assert.Equal(0u, Call("GetFollowerNPCData", Named("FNPC_DATA_GFX_ID")));
        Call("SetFollowerNPCData", Named("FNPC_DATA_GFX_ID"), 70000);
        first.Config.Configure("FNPC_ENABLE_NPC_FOLLOWERS", 0u);
        Assert.Equal(0u, Call("ADMG_GetFeatureStateBridgeVersion"));
        Assert.Equal(0u, Call("FakeRtc_CanAdvanceTimeBy", 0, 0, 0, 1));
        Assert.Equal(0u, Call("FakeRtc_TryAdvanceTimeBy", 0, 0, 0, 1));
        Assert.Equal(0u, Call("FakeRtc_TryForwardTimeTo", 0, 0, 0));
        Assert.Equal(0u, Call("FakeRtc_TryManuallySetTime", 0, 0, 0, 0));
        Assert.Equal(0u, Call("ADMG_ResetFeatureState", Named("ADMG_FEATURE_STATE_CLOCK")));
        first.Config.Configure("OW_USE_FAKE_RTC", 1u);
        Assert.Equal(0u, Call("FakeRtc_IsActive")); // A selected policy cannot invent the missing provider.
        WeekdayScript(Named("WEEKDAY_SUN"), false);
        TimeScript(1, 2, false);
        Assert.Equal(24u, Call("ConvertBcdToBinary", 0x24)); // Missing provider preserves real-clock conversion.
        var descriptor = first.Layout.Descriptor;
        var schema = FeatureStateSchema.From(descriptor)!;
        Assert.Equal("In-game clock", schema.Regions["clock"].DisplayName);
        string directory = Directory.CreateDirectory(Path.Combine(work, "clock-native-save-" + Guid.NewGuid().ToString("N"))).FullName;
        string path = Path.Combine(directory, NativeSaveContainer.FileName);
        // A fresh same-recipe ID-map fixture reserves a high item identity. Actual registry composition must grow
        // the real table and count; the test never patches a count while leaving the table too small.
        const uint highItem = 70000;
        var highKey = new ContentKey("native-proof-a", "high-item-seen");
        var seededMap = new RegistryMap(descriptor.Identity.GameId);
        seededMap.Set(ExpansionContent.Items, highKey, highItem);
        var seed = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        seed.Store.RegisterPlatformSection(RegistryMap.Section, seededMap.Serialize);
        seed.Store.Commit(new Dictionary<string, byte[]>(), _ => false);
        Assert.Equal(Named("OW_ITEM_DESCRIPTIONS_OFF"), first.Config.Current(context, "OW_SHOW_ITEM_DESCRIPTIONS"));
        first.Config.ConfigureNamed("OW_SHOW_ITEM_DESCRIPTIONS", "OW_ITEM_DESCRIPTIONS_FIRST_TIME");
        Assert.Equal(0u, Call("ADMG_ItemDescriptionsEnabled")); // A selected first-time mode cannot invent its provider.
        ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
        second.Config.ConfigureNamed("OW_SHOW_ITEM_DESCRIPTIONS", "OW_ITEM_DESCRIPTIONS_ALWAYS");
        Assert.Equal(1u, Call("ADMG_ItemDescriptionsEnabled"));
        ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again
        first.Config.ConfigureNamed("OW_SHOW_ITEM_DESCRIPTIONS", "OW_ITEM_DESCRIPTIONS_OFF");
        Assert.Equal(0u, Call("ADMG_ItemDescriptionsEnabled"));
        uint descriptionMode = Named("OW_ITEM_DESCRIPTIONS_FIRST_TIME");
        uint descriptionSetting = Named("ADMG_SETTING_ITEM_DESCRIPTION_MODE");
        // Controlled native-consumer fixture for mode transitions, after checking the real owned SDK claims above.
        // Install the fixture at the private assembly's live slot so existing selection wrappers cannot short-circuit it.
        RecompFunc settingBeforeFixture = binding.PatchSlot("ADMG_GetFeatureSetting");
        binding.PatchSlot("ADMG_GetFeatureSetting") = call =>
        {
            if (call.R0 == descriptionSetting) call.R0 = descriptionMode;
            else settingBeforeFixture(call);
        };
        Assert.Equal(descriptionMode, first.Config.Current(context, "OW_SHOW_ITEM_DESCRIPTIONS"));
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor).Where(kind => kind.Name == ExpansionContent.Items),
            _ => throw new InvalidOperationException("This fixture copies an existing item and declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);
        var registered = registry.For("native-proof-a").Add(ExpansionContent.Items, highKey.Name, row => row.CopyFrom(ContentRef.Base("ITEM_POTION")));
        var itemsBeforeComposition = first.Items;
        int declaredItemCount = itemsBeforeComposition.Count;
        uint originalItemsAddress = itemsBeforeComposition.Address;
        uint potion = Named("ITEM_POTION");
        uint potionPrice = itemsBeforeComposition[(int)potion].Price;
        long beforeInstall = NativeMemory.AllocatedBytes;
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        Assert.Equal(beforeInstall, NativeMemory.AllocatedBytes); // Installation describes state; it does not provision it before guest first use.
        Assert.Equal(schema.BridgeVersion, Call("ADMG_GetFeatureStateBridgeVersion"));
        long beforeReset = NativeMemory.AllocatedBytes;
        Assert.Equal(1u, Call("ADMG_ResetFeatureState", Named("ADMG_FEATURE_STATE_CLOCK")));
        Assert.Equal(1u, Call("ADMG_ResetFeatureState", Named("ADMG_FEATURE_STATE_ITEMS_SEEN")));
        Assert.Equal(beforeReset, NativeMemory.AllocatedBytes);
        Assert.Equal(0u, Call("ADMG_ResetFeatureState", uint.MaxValue));
        Assert.Equal(1u, Call("FakeRtc_IsActive"));
        uint clock = Call("FakeRtc_GetCurrentTime");
        Assert.NotEqual(0u, clock);
        var rtc = descriptor.Struct("SiiRtcInfo");
        byte Field(string name) => Memory.Read8(clock + (uint)rtc[name].Offset);
        byte[] ClockBytes() => Enumerable.Range(0, rtc.Size).Select(i => Memory.Read8(clock + (uint)i)).ToArray();
        Memory.Write8(clock + (uint)rtc["hour"].Offset, 18);
        Assert.Equal(1u, Call("ADMG_ResetFeatureState", Named("ADMG_FEATURE_STATE_ITEMS_SEEN")));
        Assert.Equal((byte)18, Field("hour")); // Resetting another domain must not clear the clock.
        Assert.Equal(1u, Call("ADMG_ResetFeatureState", Named("ADMG_FEATURE_STATE_CLOCK")));
        Assert.Equal(clock, Call("FakeRtc_GetCurrentTime"));
        Assert.Equal((byte)0, Field("hour"));
        Assert.Equal((byte)0, Field("year"));
        Assert.Equal((byte)Named("MONTH_JAN"), Field("month"));
        Assert.Equal((byte)1, Field("day"));
        Assert.Equal((byte)Named("WEEKDAY_SAT"), Field("dayOfWeek"));
        WeekdayScript(Named("WEEKDAY_SUN"), true);
        Assert.Equal((byte)2, Field("day"));
        Assert.Equal((byte)Named("WEEKDAY_SUN"), Field("dayOfWeek"));
        byte[] sameWeekday = ClockBytes();
        WeekdayScript(Named("WEEKDAY_SUN"), false);
        Assert.Equal(sameWeekday, ClockBytes());
        WeekdayScript(Named("WEEKDAY_SAT"), true);
        Assert.Equal((byte)8, Field("day"));
        WeekdayScript(Named("WEEKDAY_MON"), true);
        Assert.Equal((byte)10, Field("day"));
        byte[] beforeInvalidWeekday = ClockBytes();
        WeekdayScript(Named("WEEKDAY_COUNT"), false);
        WeekdayScript(uint.MaxValue, false);
        Assert.Equal(beforeInvalidWeekday, ClockBytes());
        uint weekdayField = clock + (uint)rtc["dayOfWeek"].Offset;
        byte validWeekday = Memory.Read8(weekdayField);
        Memory.Write8(weekdayField, byte.MaxValue);
        byte[] malformedWeekday = ClockBytes();
        WeekdayScript(Named("WEEKDAY_MON"), false);
        Assert.Equal(malformedWeekday, ClockBytes());
        Memory.Write8(weekdayField, validWeekday);
        byte[] beforeInvalidTime = ClockBytes();
        foreach (var (hour, minute) in new[] { (24u, 0u), (0u, 60u), (uint.MaxValue, uint.MaxValue) })
            TimeScript(hour, minute, false);
        Assert.Equal(beforeInvalidTime, ClockBytes());
        TimeScript(0, 0, false); // Initial clock is midnight, so this is an exact match.
        foreach (var (field, invalid) in new[] { ("hour", (byte)24), ("minute", (byte)60), ("second", (byte)60) })
        {
            uint address = clock + (uint)rtc[field].Offset;
            byte valid = Memory.Read8(address);
            Memory.Write8(address, invalid);
            byte[] malformedTime = ClockBytes();
            TimeScript(1, 2, false);
            Assert.Equal(malformedTime, ClockBytes());
            Memory.Write8(address, valid);
        }
        TimeScript(23, 59, true);
        Assert.Equal((byte)10, Field("day"));
        Assert.Equal((byte)23, Field("hour"));
        Assert.Equal((byte)59, Field("minute"));
        TimeScript(0, 1, true);
        Assert.Equal((byte)11, Field("day"));
        Assert.Equal((byte)0, Field("hour"));
        Assert.Equal((byte)1, Field("minute"));
        Assert.Equal(36u, Call("ConvertBcdToBinary", 0x24)); // The same native routing now treats fake-clock bytes as binary.
        uint days = checked((uint)(new DateTime(2024, 2, 28) - new DateTime(2000, 1, 1)).Days);
        Call("FakeRtc_ManuallySetTime", days, 23, 59, 59);
        Assert.Equal((byte)24, Field("year"));
        Assert.Equal((byte)28, Field("day"));
        uint secondsPerTick = Call("FakeRtc_GetSecondsRatio");
        Assert.Equal(20u, secondsPerTick); // The compiled default of the build 46 source.
        DateTime expected = new DateTime(2024, 2, 28, 23, 59, 59).AddSeconds(secondsPerTick);
        Call("FakeRtc_TickTimeForward");
        Assert.Equal((byte)29, Field("day"));
        Assert.Equal((byte)0, Field("hour"));
        Assert.Equal((byte)expected.Minute, Field("minute"));
        Assert.Equal((byte)expected.Second, Field("second"));
        ushort pause = first.Config.SlotOf("OW_FLAG_PAUSE_TIME");
        first.Config.Configure("OW_FLAG_PAUSE_TIME", 1u);
        first.Flags.Set(context, pause);
        WeekdayScript((Field("dayOfWeek") + 1u) % Named("WEEKDAY_COUNT"), true);
        expected = expected.AddDays(1);
        Assert.True(first.Flags.Get(context, pause));
        byte[] paused = ClockBytes();
        Call("FakeRtc_TickTimeForward");
        Assert.Equal(paused, ClockBytes());
        first.Flags.Clear(context, pause);
        Call("FakeRtc_TickTimeForward");
        expected = expected.AddSeconds(secondsPerTick);
        Assert.Equal((byte)expected.Minute, Field("minute"));
        Assert.Equal((byte)expected.Second, Field("second"));
        first.Clock.ConfigureRate(1);
        Assert.Equal(1u, first.Clock.SecondsPerTick(context));
        Call("FakeRtc_TickTimeForward");
        expected = expected.AddSeconds(1);
        Assert.Equal((byte)expected.Second, Field("second")); // Actual tick must dispatch through the selected getter.
        ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
        second.Clock.ConfigureRate(86400);
        Call("FakeRtc_TickTimeForward");
        expected = expected.AddDays(1);
        Assert.Equal((byte)expected.Month, Field("month"));
        Assert.Equal((byte)expected.Day, Field("day"));
        Assert.Equal((byte)expected.Second, Field("second"));
        first.Clock.SetTime(context, new DateTime(2024, 2, 28, 12, 34, 56));
        TimeScript(12, 34, true); // The macro's seconds target is zero, so this advances to the next day.
        Assert.Equal((byte)29, Field("day"));
        Assert.Equal((byte)0, Field("second"));
        TimeScript(12, 34, false);
        WeekdayScript(Named("WEEKDAY_SUN"), true);
        Assert.Equal((byte)Named("MONTH_MAR"), Field("month"));
        Assert.Equal((byte)3, Field("day"));
        Assert.Equal((byte)12, Field("hour"));
        Assert.Equal((byte)34, Field("minute"));
        Assert.Equal((byte)0, Field("second"));
        first.Clock.SetTime(context, new DateTime(2255, 12, 31, 23, 59, 59));
        Assert.Equal(byte.MaxValue, Field("year"));
        Assert.Equal((byte)31, Field("day"));
        first.Clock.SetTime(context, new DateTime(2024, 2, 28, 23, 59, 59));
        first.Flags.Set(context, pause);
        TimeScript(0, 0, true);
        Assert.True(first.Flags.Get(context, pause));
        first.Clock.SetTime(context, new DateTime(2024, 2, 28, 23, 59, 59));
        first.Clock.ForwardTo(context, 1, 2, 3);
        Assert.True(first.Flags.Get(context, pause));
        Assert.Equal((byte)29, Field("day"));
        Assert.Equal((byte)1, Field("hour"));
        Assert.Equal((byte)2, Field("minute"));
        Assert.Equal((byte)3, Field("second"));
        byte[] forwarded = ClockBytes();
        first.Clock.ForwardTo(context, 1, 2, 3);
        Assert.Equal(forwarded, ClockBytes());
        Call("FakeRtc_ForwardTimeTo", 24, 0, 0);
        Call("FakeRtc_ForwardTimeTo", 0, 60, 0);
        Call("FakeRtc_ForwardTimeTo", 0, 0, 60);
        Assert.Equal(forwarded, ClockBytes());
        first.Flags.Clear(context, pause);
        first.Clock.AdvanceSeconds(context, 86400);
        Assert.Equal((byte)Named("MONTH_MAR"), Field("month"));
        Assert.Equal((byte)1, Field("day"));
        Assert.Equal((byte)3, Field("second"));
        Call("FakeRtc_AdvanceTimeBy", 0, 0, 300, 0);
        Assert.Equal((byte)6, Field("hour"));
        Call("FakeRtc_AdvanceTimeBy", 0, 300, 0, 0);
        Assert.Equal((byte)13, Field("day"));
        Assert.Equal((byte)18, Field("hour"));
        second.Config.Configure("OW_USE_FAKE_RTC", 0u);
        byte[] dormant = ClockBytes();
        WeekdayScript(Named("WEEKDAY_SUN"), false);
        WeekdayScript(uint.MaxValue, false);
        TimeScript(1, 2, false);
        TimeScript(uint.MaxValue, uint.MaxValue, false);
        Assert.Equal(0u, Call("FakeRtc_IsActive"));
        Assert.Throws<InvalidOperationException>(() => first.Clock.AdvanceSeconds(context, 1));
        Call("FakeRtc_ManuallySetTime", 0, 0, 0, 0);
        Call("FakeRtc_AdvanceTimeBy", 1, 0, 0, 0);
        Assert.Equal(dormant, ClockBytes());
        Assert.Equal(1u, Call("ADMG_ResetFeatureState", Named("ADMG_FEATURE_STATE_CLOCK")));
        Assert.Equal(0u, Call("FakeRtc_IsActive")); // Explicit reset works independently of activation.
        Assert.Equal((byte)0, Field("year"));
        Assert.Equal((byte)1, Field("day"));
        second.Config.Configure("OW_USE_FAKE_RTC", 1u); // the top mod selects again; its rate stays
        Assert.Equal(clock, Call("FakeRtc_GetCurrentTime"));

        // Qualify rate selection through the real play-time cadence, not the replaceable getter alone.
        {
            uint save2 = Memory.Read32(first.Symbols.Address("gSaveBlock2Ptr"));
            Assert.NotEqual(0u, save2);
            var save2Layout = descriptor.Struct("SaveBlock2");
            Assert.True(NativeMemory.TryGetSpan(save2, save2Layout.Size, out var beforePlay));
            byte[] playSnapshot = beforePlay.ToArray(), clockSnapshot = ClockBytes();
            uint playState = first.Symbols.Address("sPlayTimeCounterState");
            byte previousPlayState = Memory.Read8(playState);
            bool previousPause = first.Flags.Get(context, pause);
            var rateCases = new List<object>();
            DateTime start = new(2024, 2, 28, 23, 59, 50);
            DateTime CurrentClock() => new(2000 + Field("year"), Field("month"), Field("day"), Field("hour"), Field("minute"), Field("second"));
            byte PlayField(string name) => Memory.Read8(save2 + (uint)save2Layout[name].Offset);
            void Frames(int frames) { for (int i = 0; i < frames; i++) Call("PlayTimeCounter_Update"); }
            void Begin() { first.Clock.SetTime(context, start); Call("PlayTimeCounter_Reset"); Call("PlayTimeCounter_Start"); }
            try
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => first.Clock.ConfigureRate(0));
                Assert.Throws<ArgumentOutOfRangeException>(() => first.Clock.ConfigureRate(86401));
                Assert.Throws<ArgumentOutOfRangeException>(() => first.Clock.ConfigureRate(uint.MaxValue));
                Assert.Equal(86400u, first.Clock.SecondsPerTick(context)); // Rejected selections leave the existing claim intact.
                rateCases.Add(new { label = "invalid-selection-keeps-prior-rate", selected = 86400 });
                first.Flags.Clear(context, pause);
                ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again
                foreach (uint rate in new uint[] { 1, 20, 60, 86400 })
                {
                    first.Clock.ConfigureRate(rate);
                    Assert.Equal(rate, second.Clock.SecondsPerTick(context));
                    Begin();
                    Frames(59);
                    Assert.Equal(start, CurrentClock());
                    Assert.Equal((byte)59, PlayField("playTimeVBlanks"));
                    Assert.Equal((byte)0, PlayField("playTimeSeconds"));
                    Frames(1);
                    Assert.Equal(start.AddSeconds(rate), CurrentClock());
                    Assert.Equal((byte)0, PlayField("playTimeVBlanks"));
                    Assert.Equal((byte)1, PlayField("playTimeSeconds"));
                    Frames(60);
                    Assert.Equal(start.AddSeconds(2 * rate), CurrentClock());
                    Assert.Equal((byte)2, PlayField("playTimeSeconds"));
                    rateCases.Add(new { label = "native-60-update-cadence", rate, after59 = start, after60 = start.AddSeconds(rate), after120 = CurrentClock() });
                }
                first.Clock.ConfigureRate(60);
                Begin();
                first.Flags.Set(context, pause);
                Frames(60);
                Assert.Equal(start, CurrentClock());
                Assert.Equal((byte)1, PlayField("playTimeSeconds"));
                first.Flags.Clear(context, pause);
                Frames(60);
                Assert.Equal(start.AddSeconds(60), CurrentClock()); // Paused time is not caught up later.
                rateCases.Add(new { label = "calendar-pause-preserves-play-time-cadence", rate = 60, elapsedPlaySeconds = 2, advancedCalendarSeconds = 60 });
                Begin();
                first.Config.Configure("OW_USE_FAKE_RTC", 0u); // the top mod turns the clock off
                Frames(60);
                Assert.Equal(start, CurrentClock());
                Assert.Equal((byte)1, PlayField("playTimeSeconds"));
                first.Clock.ConfigureRate(1);
                Assert.False(first.Clock.IsActive(context));
                Frames(60);
                Assert.Equal(start, CurrentClock());
                rateCases.Add(new { label = "selecting-rate-does-not-enable-disabled-clock", rate = 1, elapsedPlaySeconds = 2, advancedCalendarSeconds = 0 });
                first.Config.Configure("OW_USE_FAKE_RTC", 1u);
                Frames(60);
                Assert.Equal(start.AddSeconds(1), CurrentClock());
                rateCases.Add(new { label = "reenable-uses-selected-rate-without-catchup", rate = 1, advancedCalendarSeconds = 1 });
                ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
                second.Clock.ConfigureRate(60);
                Begin();
                Frames(60);
                Assert.Equal(start.AddSeconds(60), CurrentClock());
                Assert.Equal(60u, first.Clock.SecondsPerTick(context));
                rateCases.Add(new { label = "second-mod-rate-priority", rate = 60, advancedCalendarSeconds = 60 });
                first.Clock.SetTime(context, start);
                Call("PlayTimeCounter_Reset");
                Frames(120);
                Assert.Equal(start, CurrentClock());
                rateCases.Add(new { label = "stopped-play-counter", updates = 120, advancedCalendarSeconds = 0 });
                Call("PlayTimeCounter_SetToMax");
                Frames(120);
                Assert.Equal(start, CurrentClock());
                rateCases.Add(new { label = "maxed-play-counter", updates = 120, advancedCalendarSeconds = 0 });
                string? report = Environment.GetEnvironmentVariable("EE_R38_CLOCK_RATE_REPORT");
                if (!string.IsNullOrWhiteSpace(report))
                {
                    Assert.False(File.Exists(report));
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
                    File.WriteAllText(report, JsonSerializer.Serialize(new { featureKey = "fake-rtc/time-progression-ratio", defaultSecondsPerTick = secondsPerTick, cases = rateCases }, new JsonSerializerOptions { WriteIndented = true }));
                }
            }
            finally
            {
                ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again
                first.Config.Configure("OW_USE_FAKE_RTC", 1u);
                first.Clock.ConfigureRate(86400);
                if (previousPause) first.Flags.Set(context, pause); else first.Flags.Clear(context, pause);
                for (int i = 0; i < playSnapshot.Length; i++) Memory.Write8(save2 + (uint)i, playSnapshot[i]);
                for (int i = 0; i < clockSnapshot.Length; i++) Memory.Write8(clock + (uint)i, clockSnapshot[i]);
                Memory.Write8(playState, previousPlayState);
            }
        }

        // The advertised calendar range must survive the game's RTC/local-time consumer, not just the byte-year record.
        {
            uint local = first.Symbols.Address("gLocalTime");
            var timeLayout = descriptor.Struct("Time");
            Assert.True(Memory.TryGetSpan(local, timeLayout.Size, out var localBytes));
            byte[] savedLocal = localBytes.ToArray(), savedCalendar = ClockBytes();
            var results = new List<(int Expected, uint RtcDays, int LocalDays)>();
            ushort receivedDay = checked((ushort)Named("VAR_PACIFIDLOG_TM_RECEIVED_DAY"));
            ushort birchState = checked((ushort)Named("VAR_BIRCH_STATE"));
            uint previousReceivedDay = first.Vars.Get(context, receivedDay), previousBirchState = first.Vars.Get(context, birchState);
            var rngVariables = new[] { "VAR_POKELOT_RND1", "VAR_POKELOT_RND2", "VAR_MIRAGE_RND_H", "VAR_MIRAGE_RND_L" }
                .Select(name => checked((ushort)Named(name))).ToDictionary(id => id, id => first.Vars.Get(context, id));
            RecompFunc calendarRandom = binding.PatchSlot("Random32");
            try
            {
                foreach (int day in new[] { 1, 32767, 32768, 65535, 65536, 93502 })
                {
                    DateTime date = new DateTime(2000, 1, 1).AddDays(day - 1);
                    first.Clock.SetTime(context, date);
                    Assert.Equal(date, first.Clock.GetTime(context));
                    uint rtcDays = Call("RtcGetDayCount", clock);
                    Call("RtcCalcLocalTime");
                    uint address = local + (uint)timeLayout["days"].Offset;
                    int localDays = timeLayout["days"].Size == 2 ? unchecked((short)Memory.Read16(address)) : unchecked((int)Memory.Read32(address));
                    results.Add((day, rtcDays, localDays));
                }
                string? report = Environment.GetEnvironmentVariable("EE_R38_CALENDAR_REPORT");
                if (!string.IsNullOrWhiteSpace(report))
                {
                    Assert.False(File.Exists(report));
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
                    File.WriteAllText(report, JsonSerializer.Serialize(new { featureKey = "fake-rtc/game-controlled-clock", cases = results.Select(r => new { expectedDay = r.Expected, rtcDay = r.RtcDays, localDay = r.LocalDays }) }, new JsonSerializerOptions { WriteIndented = true }));
                }
                foreach (var result in results)
                {
                    Assert.Equal((uint)result.Expected, result.RtcDays);
                    Assert.Equal(result.Expected, result.LocalDays);
                }
                // Independent full-width arithmetic covers carries, century leap rules and rejection without mutation.
                foreach (DateTime startDate in new[] { new DateTime(2000, 1, 1), new DateTime(2000, 2, 28, 23, 59, 59),
                    new DateTime(2100, 2, 28, 23, 59, 59), new DateTime(2200, 2, 28, 23, 59, 59), new DateTime(2255, 12, 30, 23, 59, 59) })
                foreach (uint[] increment in new uint[][] { [0, 0, 0, 0], [0, 0, 0, 1], [0, 300, 300, 86400],
                    [0, 0, 0, uint.MaxValue], [0, uint.MaxValue, 0, 0], [0, 0, uint.MaxValue, 0], [93501, 0, 0, 0] })
                {
                    first.Clock.SetTime(context, startDate);
                    byte[] beforeAdvance = ClockBytes();
                    double seconds = (double)increment[0] * 86400 + (double)increment[1] * 3600 + (double)increment[2] * 60 + increment[3];
                    bool valid = seconds <= (new DateTime(2255, 12, 31, 23, 59, 59) - startDate).TotalSeconds;
                    Assert.Equal(valid ? 1u : 0u, Call("FakeRtc_CanAdvanceTimeBy", increment));
                    Assert.Equal(beforeAdvance, ClockBytes()); // Query is read-only.
                    Assert.Equal(valid ? 1u : 0u, Call("FakeRtc_TryAdvanceTimeBy", increment));
                    if (valid) Assert.Equal(startDate.AddSeconds(seconds), first.Clock.GetTime(context));
                    else Assert.Equal(beforeAdvance, ClockBytes());
                }
                // Reject a request that would wrap the byte-sized year back to 2000.
                DateTime finalSecond = new(2255, 12, 31, 23, 59, 59);
                first.Clock.SetTime(context, finalSecond);
                byte[] endCalendar = ClockBytes();
                Call("FakeRtc_AdvanceTimeBy", 0, 0, 0, 1);
                string? limitReport = Environment.GetEnvironmentVariable("EE_R38_CALENDAR_LIMIT_REPORT");
                if (!string.IsNullOrWhiteSpace(limitReport))
                {
                    Assert.False(File.Exists(limitReport));
                    File.WriteAllText(limitReport, JsonSerializer.Serialize(new { operation = "advance-one-second-at-final-supported-date", before = finalSecond, after = first.Clock.GetTime(context), unchanged = endCalendar.SequenceEqual(ClockBytes()) }, new JsonSerializerOptions { WriteIndented = true }));
                }
                Assert.Equal(endCalendar, ClockBytes());
                Assert.Equal(1u, Call("FakeRtc_CanAdvanceTimeBy", 0, 0, 0, 0));
                Assert.Equal(1u, Call("FakeRtc_TryAdvanceTimeBy", 0, 0, 0, 0));
                foreach (uint[] increment in new uint[][] { [1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1],
                    [uint.MaxValue, 0, 0, 0], [0, uint.MaxValue, 0, 0], [0, 0, uint.MaxValue, 0], [0, 0, 0, uint.MaxValue] })
                {
                    Assert.Equal(0u, Call("FakeRtc_CanAdvanceTimeBy", increment));
                    Assert.Equal(0u, Call("FakeRtc_TryAdvanceTimeBy", increment));
                    Assert.Equal(endCalendar, ClockBytes());
                }
                Assert.Equal(0u, Call("FakeRtc_TryForwardTimeTo", 0, 0, 0));
                Call("FakeRtc_ForwardTimeTo", 0, 0, 0);
                Assert.Equal(endCalendar, ClockBytes());
                foreach (uint[] target in new uint[][] { [93502, 0, 0, 0], [uint.MaxValue, 0, 0, 0], [0, uint.MaxValue, 0, 0] })
                {
                    Assert.Equal(0u, Call("FakeRtc_TryManuallySetTime", target));
                    Call("FakeRtc_ManuallySetTime", target);
                    Assert.Equal(endCalendar, ClockBytes());
                }
                Assert.Throws<InvalidOperationException>(() => first.Clock.AdvanceSeconds(context, 1));
                Assert.Throws<InvalidOperationException>(() => first.Clock.ForwardTo(context, 0, 0, 0));
                Assert.Equal(endCalendar, ClockBytes());
                TimeScript(0, 0, false);
                WeekdayScript(0, false); // December 31, 2255 is Monday; Sunday would exceed the range.
                Assert.Equal(endCalendar, ClockBytes());
                bool pausedAtLimit = first.Flags.Get(context, pause);
                first.Flags.Clear(context, pause);
                Call("FakeRtc_TickTimeForward");
                if (pausedAtLimit) first.Flags.Set(context, pause);
                Assert.Equal(endCalendar, ClockBytes());
                first.Clock.SetTime(context, finalSecond.AddSeconds(-1));
                first.Clock.AdvanceSeconds(context, 1);
                Assert.Equal(finalSecond, first.Clock.GetTime(context));
                first.Clock.SetTime(context, new DateTime(2000, 1, 1));
                Assert.Equal(1u, Call("FakeRtc_TryAdvanceTimeBy", 93501, 23, 59, 59));
                Assert.Equal(finalSecond, first.Clock.GetTime(context));
                Memory.Write8(clock + (uint)first.Layout.Struct("SiiRtcInfo")["month"].Offset, 13);
                byte[] invalidCalendar = ClockBytes();
                Assert.Equal(0u, Call("FakeRtc_TryAdvanceTimeBy", 0, 0, 0, 1));
                Assert.Equal(invalidCalendar, ClockBytes());
                first.Clock.SetTime(context, new DateTime(2255, 12, 31));
                Assert.Equal(4, timeLayout["days"].Size);
                Assert.Equal(93502u, Call("SetPacifidlogTMReceivedDay"));
                Assert.Equal(93502u, first.Vars.Get(context, receivedDay));
                Assert.Equal(7u, Call("GetDaysUntilPacifidlogTMAvailable"));
                first.Vars.Set(context, receivedDay, 93495);
                Assert.Equal(0u, Call("GetDaysUntilPacifidlogTMAvailable"));
                first.Vars.Set(context, receivedDay, 93502);
                Memory.Write32(local + (uint)timeLayout["days"].Offset, 0);
                Assert.Equal(93509u, Call("GetDaysUntilPacifidlogTMAvailable"));
                Memory.Write32(local + (uint)timeLayout["days"].Offset, uint.MaxValue);
                Assert.Equal(8u, Call("GetDaysUntilPacifidlogTMAvailable"));
                first.Vars.Set(context, birchState, 0);
                Call("UpdateBirchState", 70001);
                Assert.Equal(1u, first.Vars.Get(context, birchState));
                int randomCalls = 0;
                binding.PatchSlot("Random32") = call => { randomCalls++; call.R0 = 0x12340000; };
                foreach (uint delta in new uint[] { 0, 1, 65536, 70000 })
                {
                    uint expectedLottery = 0x1234;
                    for (uint i = 0; i < delta; i++) expectedLottery = unchecked(expectedLottery * 1103515245u + 12345u);
                    randomCalls = 0;
                    Call("SetRandomLotteryNumber", delta);
                    Assert.Equal(1, randomCalls);
                    Assert.Equal(expectedLottery, Call("GetLotteryNumber"));
                    first.Vars.Set(context, checked((ushort)Named("VAR_MIRAGE_RND_H")), 0xA5A5);
                    first.Vars.Set(context, checked((ushort)Named("VAR_MIRAGE_RND_L")), 0x1234);
                    uint expectedMirage = 0xA5A51234;
                    for (uint i = 0; i < delta; i++) expectedMirage = unchecked(expectedMirage * 1103515245u + 12345u);
                    Call("UpdateMirageRnd", delta);
                    uint actualMirage = first.Vars.Get(context, checked((ushort)Named("VAR_MIRAGE_RND_H"))) << 16
                        | (first.Vars.Get(context, checked((ushort)Named("VAR_MIRAGE_RND_L"))) & 0xFFFF);
                    Assert.Equal(expectedMirage, actualMirage);
                }
            }
            finally
            {
                binding.PatchSlot("Random32") = calendarRandom;
                foreach (var (id, value) in rngVariables) first.Vars.Set(context, id, value);
                first.Vars.Set(context, receivedDay, previousReceivedDay);
                first.Vars.Set(context, birchState, previousBirchState);
                for (int i = 0; i < savedLocal.Length; i++) Memory.Write8(local + (uint)i, savedLocal[i]);
                for (int i = 0; i < savedCalendar.Length; i++) Memory.Write8(clock + (uint)i, savedCalendar[i]);
            }
        }

        // Actual native companion record, before scene/activation integration. The existing pointer codec
        // must preserve the complete domain when its dialogue owner is absent, rather than scalar placeholders.
        uint npcId = Named("ADMG_FEATURE_STATE_NPC_FOLLOWER");
        var npcLayout = descriptor.Struct("ADMG_NPCFollower");
        Assert.Equal(1u, Call("ADMG_GetFeatureStateCount", npcId));
        Assert.Equal((uint)npcLayout.Size, Call("ADMG_GetFeatureStateRecordSize", npcId));
        long beforeNpcReset = NativeMemory.AllocatedBytes;
        Assert.Equal(1u, Call("ADMG_ResetFeatureState", npcId));
        Assert.Equal(beforeNpcReset, NativeMemory.AllocatedBytes);
        uint npc = Call("ADMG_GetFeatureState", npcId);
        Assert.NotEqual(0u, npc);
        Assert.Equal(0u, Call("ADMG_InitializeFeatureState", npcId, 0, 1));
        Assert.Equal(0u, Call("ADMG_InitializeFeatureState", npcId, npc, 2));
        uint NpcField(string name) => npc + (uint)npcLayout[name].Offset;
        Assert.Equal((byte)Named("OBJECT_EVENTS_COUNT"), Memory.Read8(NpcField("objId")));
        foreach (string name in new[] { "graphicsId", "battlePartner", "flag", "flags" })
        {
            Assert.Equal(4, npcLayout[name].Size);
            Assert.Equal(0u, Memory.Read32(NpcField(name)));
            Memory.Write32(NpcField(name), 70000);
        }
        Assert.Equal(0u, Call("ADMG_NPCFollowerStateAvailable"));
        Assert.Equal(0u, Call("GetFollowerNPCData", Named("FNPC_DATA_GFX_ID")));
        first.Config.Configure("FNPC_ENABLE_NPC_FOLLOWERS", 1u);
        Assert.Equal(1u, Call("ADMG_NPCFollowerStateAvailable"));
        foreach (string field in new[] { "FNPC_DATA_GFX_ID", "FNPC_DATA_EVENT_FLAG", "FNPC_DATA_BATTLE_PARTNER" })
        {
            Call("SetFollowerNPCData", Named(field), 70000);
            Assert.Equal(70000u, Call("GetFollowerNPCData", Named(field)));
        }
        Assert.True(NativeMemory.TryGetSpan(npc, npcLayout.Size, out var beforeDispatch));
        byte[] dispatchState = beforeDispatch.ToArray();
        foreach (var (selector, member, value) in new[] {
            ("FNPC_DATA_IN_PROGRESS", "inProgress", 1u), ("FNPC_DATA_WARP_END", "warpEnd", 1u),
            ("FNPC_DATA_SURF_BLOB", "createSurfBlob", 3u), ("FNPC_DATA_COME_OUT_DOOR", "comeOutDoorStairs", 2u),
            ("FNPC_DATA_FORCED_MOVEMENT", "forcedMovement", 2u), ("FNPC_DATA_OBJ_ID", "objId", 0u),
            ("FNPC_DATA_CURRENT_SPRITE", "currentSprite", 4u), ("FNPC_DATA_DELAYED_STATE", "delayedState", 255u),
            ("FNPC_DATA_EVENT_FLAG", "flag", 70000u), ("FNPC_DATA_GFX_ID", "graphicsId", 70001u),
            ("FNPC_DATA_FOLLOWER_FLAGS", "flags", 0xBFu), ("FNPC_DATA_BATTLE_PARTNER", "battlePartner", 70002u) })
        {
            Call("SetFollowerNPCData", Named(selector), value);
            Assert.Equal(value, Call("GetFollowerNPCData", Named(selector)));
            // Independent measured memory check: matching mistakes in the setter/getter cannot mask a wrong target.
            Assert.Equal(value, npcLayout[member].Size == 1 ? Memory.Read8(NpcField(member)) : Memory.Read32(NpcField(member)));
        }
        for (int i = 0; i < dispatchState.Length; i++) Memory.Write8(npc + (uint)i, dispatchState[i]);
        foreach (var (field, invalid) in new[] { ("FNPC_DATA_IN_PROGRESS", 2u), ("FNPC_DATA_WARP_END", 2u),
            ("FNPC_DATA_SURF_BLOB", 4u), ("FNPC_DATA_COME_OUT_DOOR", 3u), ("FNPC_DATA_FORCED_MOVEMENT", 3u),
            ("FNPC_DATA_OBJ_ID", Named("OBJECT_EVENTS_COUNT") + 1), ("FNPC_DATA_CURRENT_SPRITE", 5u),
            ("FNPC_DATA_DELAYED_STATE", 256u), ("FNPC_DATA_FOLLOWER_FLAGS", 0x40u) })
        {
            uint id = Named(field), before = Call("GetFollowerNPCData", id);
            Call("SetFollowerNPCData", id, invalid);
            Assert.Equal(before, Call("GetFollowerNPCData", id));
        }
        Call("SetFollowerNPCData", uint.MaxValue, 1);
        Assert.Equal(0u, Call("GetFollowerNPCData", uint.MaxValue));
        first.Config.Configure("FNPC_ENABLE_NPC_FOLLOWERS", 0u);
        Assert.Equal(0u, Call("ADMG_NPCFollowerStateAvailable"));
        Call("SetFollowerNPCData", Named("FNPC_DATA_GFX_ID"), 9);
        Assert.Equal(70000u, Memory.Read32(NpcField("graphicsId")));
        FollowerNoopScript("ScriptHideNPCFollower", [3]);
        FollowerNoopScript("ScriptChangeFollowerNPCBattlePartner", [1, 0]);
        first.Config.Configure("FNPC_ENABLE_NPC_FOLLOWERS", 1u);
        // Preserve the live named getter hook even inside the compiled native presence query.
        RecompFunc nativeGetter = binding.PatchSlot("GetFollowerNPCData");
        try
        {
            binding.PatchSlot("GetFollowerNPCData") = call => call.R0 = 1;
            Assert.Equal(1u, Call("PlayerHasFollowerNPC"));
        }
        finally { binding.PatchSlot("GetFollowerNPCData") = nativeGetter; }
        Assert.Equal(0u, Call("PlayerHasFollowerNPC"));
        // Inject only the allocation failure. This does not qualify real sprite or scene creation.
        RecompFunc nativeSpawn = binding.PatchSlot("TrySpawnObjectEventTemplate");
        int spawnCalls = 0;
        uint playerObject = first.Symbols.Address("gPlayerAvatar") + (uint)descriptor.Struct("PlayerAvatar")["objectEventId"].Offset;
        byte previousPlayerObject = Memory.Read8(playerObject);
        try
        {
            Memory.Write8(playerObject, 0);
            binding.PatchSlot("TrySpawnObjectEventTemplate") = call => { spawnCalls++; call.R0 = Named("OBJECT_EVENTS_COUNT"); };
            Call("CreateFollowerNPC", 70000, 0, 0);
            Assert.Equal(0, spawnCalls); // No implicit graphics-ID truncation.
            Call("CreateFollowerNPC", 1, 0, 0);
            Assert.Equal(1, spawnCalls);
            Assert.Equal(0u, Call("PlayerHasFollowerNPC"));
            Assert.Equal(Named("OBJECT_EVENTS_COUNT"), Call("GetFollowerNPCData", Named("FNPC_DATA_OBJ_ID")));
        }
        finally
        {
            binding.PatchSlot("TrySpawnObjectEventTemplate") = nativeSpawn;
            Memory.Write8(playerObject, previousPlayerObject);
        }
        uint dialogue = NativeMemory.Allocate(8, "native-proof-companion-dialogue");
        Memory.Write32(NpcField("script"), dialogue + 3);

        Relocations.Freeze();
        Assert.Throws<InvalidOperationException>(() => first.Clock.ConfigureRate(20));
        Assert.Equal(86400u, first.Clock.SecondsPerTick(context));
        Assert.Equal(highItem, registry.Report!.Added[ExpansionContent.Items][registered]);
        Assert.Equal(highItem + 1, registry.Report.Counts[ExpansionContent.Items]);
        Assert.Equal(declaredItemCount, itemsBeforeComposition.Count); // The ordinary view deliberately preserves the declared build count.
        Assert.NotEqual(originalItemsAddress, itemsBeforeComposition.Address);
        Assert.Equal(potionPrice, itemsBeforeComposition[(int)potion].Price);
        var composedItems = itemsBeforeComposition.WithComposedContent();
        Assert.Equal(checked((int)highItem + 1), composedItems.Count);
        Assert.Equal(potionPrice, composedItems[(int)highItem].Price);
        Assert.Equal(Call("GetItemName", potion), Call("GetItemName", highItem));
        Assert.Equal(potionPrice, Call("GetItemPrice", highItem));
        uint getSeen = Named("FLAG_GET_ITEM_OBTAINED"), setSeen = Named("FLAG_SET_ITEM_OBTAINED");
        uint Seen(uint item) => Call("GetSetItemObtained", item, getSeen);
        Assert.Equal(1u, Call("ADMG_ItemDescriptionsEnabled"));
        Assert.Equal(0u, Seen(highItem));
        Assert.Equal(1u, Call("GetSetItemObtained", highItem, setSeen));
        Assert.Equal(1u, Seen(highItem));
        Assert.Equal(0u, Seen(highItem % 2048)); // The old u8 byte index would alias this lower item's bit.
        Assert.Equal(0u, Call("GetSetItemObtained", uint.MaxValue, setSeen));
        Assert.Equal(0u, Call("GetSetItemObtained", highItem + 1, setSeen));
        Assert.Equal(0u, Call("GetSetItemObtained", Named("ITEMS_COUNT"), setSeen));
        uint seenAddress = Call("ADMG_GetFeatureState", Named("ADMG_FEATURE_STATE_ITEMS_SEEN"));
        var seenRecord = descriptor.Struct("ADMG_ItemSeenByte");
        Assert.Equal((uint)seenRecord.Size, Call("ADMG_GetFeatureStateRecordSize", Named("ADMG_FEATURE_STATE_ITEMS_SEEN")));
        uint highSeenByte = checked(seenAddress + highItem / 8 * (uint)seenRecord.Size + (uint)seenRecord["bits"].Offset);
        Assert.Equal((highItem + 1 + 7) / 8, Call("ADMG_GetFeatureStateCount", Named("ADMG_FEATURE_STATE_ITEMS_SEEN")));
        descriptionMode = Named("OW_ITEM_DESCRIPTIONS_ALWAYS");
        Assert.Equal(0u, Seen(highItem));
        descriptionMode = Named("OW_ITEM_DESCRIPTIONS_OFF");
        Assert.Equal(0u, Call("ADMG_ItemDescriptionsEnabled"));
        Assert.Equal(0u, Seen(highItem));
        descriptionMode = Named("OW_ITEM_DESCRIPTIONS_FIRST_TIME");
        Assert.Equal(1u, Seen(highItem));
        Assert.Equal(seenAddress, Call("ADMG_GetFeatureState", Named("ADMG_FEATURE_STATE_ITEMS_SEEN")));
        // Real VM context and assembled-macro operand widths: the retained helper selects a branch without changing VAR_RESULT.
        uint modeScript = NativeMemory.Allocate(23, "native-proof-item-mode-script");
        var modeBytes = new List<byte> { checked((byte)Named("SCR_OP_CALLNATIVE")) };
        modeBytes.AddRange(BitConverter.GetBytes(checked((first.Symbols.Address("ADMG_ScriptTestItemDescriptions") | 1u) + Named("SCRIPT_NATIVE_EFFECTS_OFFSET"))));
        modeBytes.Add(checked((byte)Named("SCR_OP_GOTO_IF")));
        modeBytes.Add(checked((byte)Named("EQUAL")));
        modeBytes.AddRange(BitConverter.GetBytes(modeScript + 17));
        ushort modeDestination = checked((ushort)Named("VAR_0x8007"));
        foreach (ushort outcome in new ushort[] { 0x1111, 0x2222 })
        {
            modeBytes.Add(checked((byte)Named("SCR_OP_SETVAR")));
            modeBytes.AddRange(BitConverter.GetBytes(modeDestination));
            modeBytes.AddRange(BitConverter.GetBytes(outcome));
            modeBytes.Add(checked((byte)Named("SCR_OP_END")));
        }
        Assert.Equal(23, modeBytes.Count);
        for (int i = 0; i < modeBytes.Count; i++) Memory.Write8(modeScript + (uint)i, modeBytes[i]);
        ushort resultVariable = checked((ushort)Named("VAR_RESULT"));
        foreach (var (mode, expectedOutcome) in new[]
        {
            (Named("OW_ITEM_DESCRIPTIONS_OFF"), 0x1111u),
            (Named("OW_ITEM_DESCRIPTIONS_ALWAYS"), 0x2222u),
            (Named("OW_ITEM_DESCRIPTIONS_FIRST_TIME"), 0x2222u),
            (uint.MaxValue, 0x1111u),
        })
        {
            descriptionMode = mode;
            first.Vars.Set(context, resultVariable, 0xCAFE);
            Call("RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), modeScript, 0);
            Assert.Equal(expectedOutcome, first.Vars.Get(context, modeDestination));
            Assert.Equal(0xCAFEu, first.Vars.Get(context, resultVariable));
        }
        descriptionMode = Named("OW_ITEM_DESCRIPTIONS_FIRST_TIME");

        int worldSize = descriptor.Struct("SaveBlock1").Size;
        Assert.True(NativeMemory.TryGetSpan(save1, worldSize, out var world));
        byte[] savedWorld = world.ToArray(), savedClock = ClockBytes();
        ushort variable = first.Config.SlotOf("B_VAR_WILD_AI_FLAGS");
        first.Vars.Set(context, variable, 70000);
        uint table = NativeMemory.Allocate(12, "native-proof-feature-save-regions");
        Memory.Write32(table, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
        Memory.Write32(table + 4, save1);
        Memory.Write32(table + 8, (uint)worldSize);
        Assert.Equal(1u, Call("ADMG_NativeSaveWrite", table, 1, 0));
        long savedGeneration = save.Store.Committed!.Identity.Generation;
        Assert.True(File.Exists(path));
        var stored = FeatureStateSnapshot.Parse(schema, save.Store.Read(FeatureStateSchema.SectionName)!);
        Assert.Equal(70000u, stored.Bindings["ADMG_BINDING_" + "B_VAR_WILD_AI_FLAGS"]);

        Memory.Write32(NpcField("graphicsId"), 555);
        Memory.Write8(save1, 99);
        first.Vars.Set(context, variable, 7);
        Call("FakeRtc_AdvanceTimeBy", 0, 0, 0, 71);
        Assert.Equal(seenAddress, Call("ADMG_GetFeatureState", Named("ADMG_FEATURE_STATE_ITEMS_SEEN")));
        Assert.Equal((byte)1, Memory.Read8(highSeenByte));
        Memory.Write8(highSeenByte, 0);
        Assert.Equal((byte)0, Memory.Read8(highSeenByte));
        Assert.Equal(0u, Seen(highItem));
        byte[] unsavedClock = ClockBytes();
        Memory.Write32(table + 4, 0xFFFFFFF0);
        Assert.Equal(2u, Call("ADMG_NativeSaveRead", table, 1));
        Assert.Equal((byte)99, Memory.Read8(save1));
        Assert.Equal(555u, Memory.Read32(NpcField("graphicsId")));
        Assert.Equal(7u, first.Vars.Get(context, variable));
        Assert.Equal(unsavedClock, ClockBytes()); // Failed destination validation cannot partially restore platform state.
        Assert.Equal(0u, Seen(highItem));
        Assert.Equal(savedGeneration, save.Store.Committed!.Identity.Generation); // A bad request is not a corrupt save or a reason to select the backup.
        Memory.Write32(table + 4, save1);
        Assert.Equal(1u, Call("ADMG_NativeSaveRead", table, 1));
        Assert.Equal(savedClock, ClockBytes());
        Assert.Equal(70000u, first.Vars.Get(context, variable));
        Assert.Equal(1u, Seen(highItem));
        Assert.True(NativeMemory.TryGetSpan(save1, worldSize, out var restoredWorld));
        Assert.Equal(savedWorld, restoredWorld.ToArray());
        Assert.Equal(0u, Memory.Read32(NpcField("graphicsId"))); // Pointer-bearing state waits for first use.
        Assert.Equal(npc, Call("ADMG_GetFeatureState", npcId));
        foreach (string name in new[] { "graphicsId", "battlePartner", "flag", "flags" })
            Assert.Equal(70000u, Memory.Read32(NpcField(name)));
        Assert.Equal(dialogue + 3, Memory.Read32(NpcField("script")));
        byte[] savedNpc = stored.Records["npc-follower"];
        NativeMemory.Free(dialogue);
        Assert.Equal(1u, Call("ADMG_NativeSaveRead", table, 1));
        Assert.Equal(0u, Call("ADMG_GetFeatureState", npcId));
        Assert.Equal(savedClock, ClockBytes());
        Assert.Equal(1u, Call("ADMG_NativeSaveWrite", table, 1, 0));
        var dormantNpc = FeatureStateSnapshot.Parse(schema, save.Store.Read(FeatureStateSchema.SectionName)!);
        Assert.Equal(savedNpc, dormantNpc.Records["npc-follower"]);

        // Reopen the same recipe's file with a fresh gateway. Pending records are validated at load and allocated only at native first use.
        var reopened = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        long beforeReopen = NativeMemory.AllocatedBytes;
        reopened.AttachFeatureState(binding);
        reopened.InstallHooks(binding);
        Assert.Equal(beforeReopen, NativeMemory.AllocatedBytes);
        Assert.Equal(1u, Call("ADMG_NativeSaveRead", table, 1));
        Assert.Equal(beforeReopen, NativeMemory.AllocatedBytes);
        clock = Call("FakeRtc_GetCurrentTime");
        Assert.Equal(savedClock, ClockBytes());
        Assert.Equal(1u, Seen(highItem)); // The fresh gateway restores the pending item record at its own first use.
        Assert.Equal(86400u, first.Clock.SecondsPerTick(context)); // Save/load restores calendar state without replacing mod rate claims.
        Assert.Equal(0u, Call("ADMG_GetFeatureState", npcId)); // Missing dialogue survives gateway reopen.
        Assert.Equal(0u, Call("ADMG_NPCFollowerStateAvailable"));
        Call("ClearFollowerNPCData");
        npc = Call("ADMG_GetFeatureState", npcId);
        Assert.NotEqual(0u, npc);
        Assert.Equal((byte)Named("OBJECT_EVENTS_COUNT"), Memory.Read8(NpcField("objId")));
        Assert.Equal(0u, Memory.Read32(NpcField("script")));
        Assert.Equal(0u, Memory.Read32(NpcField("graphicsId")));
        Assert.Equal(savedClock, ClockBytes());
        Call("ADMG_NativeSaveErase");
        Assert.Equal(0u, first.Vars.Get(context, variable));
        Assert.Equal((byte)0, Field("year"));
        Assert.Equal((byte)1, Field("day"));
        Assert.Equal(0u, Seen(highItem));
        Assert.Empty(reopened.Store.Committed!.Sections.Keys.Where(name => name.StartsWith("game/", StringComparison.Ordinal)));
    }

    private static void VerifyBindings(ExpansionGame first, ExpansionGame second, GuestContext context)
    {
        var bindings = first.FeatureBindings;
        uint Named(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        // 55 bindings: the reservation was extended on 2026-10-23 by five flags (the badge stat boosts) and four variables
        // (B_EV_CAP_VARIABLE and the three OW_FOLLOWERS_ALLOWED_* variables). Those nine name a real flag or variable in the
        // source (the badge flags, variable 8) or 0; every other binding is 0 in the source.
        Assert.Equal(55, bindings.Available.Count());
        var sourceDefaults = new Dictionary<string, uint>
        {
            ["B_FLAG_BADGE_BOOST_ATTACK"] = Named("FLAG_BADGE01_GET"), ["B_FLAG_BADGE_BOOST_DEFENSE"] = Named("FLAG_BADGE05_GET"),
            ["B_FLAG_BADGE_BOOST_SPEED"] = Named("FLAG_BADGE03_GET"), ["B_FLAG_BADGE_BOOST_SPATK"] = Named("FLAG_BADGE07_GET"),
            ["B_FLAG_BADGE_BOOST_SPDEF"] = Named("FLAG_BADGE07_GET"), ["B_EV_CAP_VARIABLE"] = 8,
        };
        foreach (var binding in GameFeatureBindings.All)
        {
            uint expected = sourceDefaults.GetValueOrDefault(binding);
            Assert.Equal(expected, (uint)bindings.Default(context, binding));
            Assert.Equal(expected, (uint)bindings.Current(context, binding));
        }
        // The banks end at the extended identities: no slot outside them is a binding or a valid flag or variable
        Assert.Equal(1u, first.Functions.Call(context, "ADMG_GetFeatureBindingKind", 0x128A).Value);
        Assert.Equal(0u, first.Functions.Call(context, "ADMG_GetFeatureBindingKind", 0x128B).Value);
        Assert.Equal(2u, first.Functions.Call(context, "ADMG_GetFeatureBindingKind", 0x41EB).Value);
        Assert.Equal(0u, first.Functions.Call(context, "ADMG_GetFeatureBindingKind", 0x41EC).Value);
        Assert.Equal(0u, first.Functions.Call(context, "ADMG_GetFeatureBindingSlot", uint.MaxValue).Value);
        Assert.True(first.Layout.Flags.IsValid(0x128A));
        Assert.False(first.Layout.Flags.IsValid(0x128B));
        Assert.True(first.Layout.Vars.IsValid(0x41EB));
        Assert.False(first.Layout.Vars.IsValid(0x41EC));
        // No two bindings share a slot, and each slot is its own storage: setting one changes no other
        var slots = GameFeatureBindings.All.ToDictionary(binding => binding, binding => bindings.Slot(binding));
        Assert.Equal(slots.Count, slots.Values.Distinct().Count());
        var flagSlots = slots.Values.Where(slot => slot < 0x4000).ToList();
        var varSlots = slots.Values.Where(slot => slot >= 0x4000).ToList();
        Assert.Equal((43, 12), (flagSlots.Count, varSlots.Count));
        foreach (ushort slot in flagSlots) first.Flags.Clear(context, slot);
        foreach (ushort slot in flagSlots)
        {
            first.Flags.Set(context, slot);
            Assert.All(flagSlots, other => Assert.Equal(other == slot, first.Flags.Get(context, other)));
            first.Flags.Clear(context, slot);
        }
        for (int i = 0; i < varSlots.Count; i++) first.Vars.Set(context, varSlots[i], (ushort)(0x100 + i));
        for (int i = 0; i < varSlots.Count; i++) Assert.Equal((ushort)(0x100 + i), first.Vars.Get(context, varSlots[i]));
        foreach (ushort slot in varSlots) first.Vars.Set(context, slot, 0);
        foreach (var binding in GameFeatureBindings.All)
        {
            bindings.Configure(binding, true);
            Assert.Equal(bindings.Slot(binding), second.FeatureBindings.Current(context, binding));
            bindings.Configure(binding, false);
            Assert.Equal(0, second.FeatureBindings.Current(context, binding));
        }
        ushort ai = bindings.Slot("WE_SMART_WILD_AI_FLAG");
        bindings.Configure("WE_SMART_WILD_AI_FLAG", true);
        Assert.Equal(0u, first.Functions.Call(context, "IsWildMonSmart").Value);
        first.Flags.Set(context, ai);
        Assert.Equal(1u, first.Functions.Call(context, "IsWildMonSmart").Value);
        ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
        second.Config.Configure("WE_SMART_WILD_AI_FLAG", 0u);
        Assert.Equal(0u, first.Functions.Call(context, "IsWildMonSmart").Value);
        Assert.True(first.Flags.Get(context, ai)); // Unbinding must not destroy dormant storage.
        ModManager.SetIndex(first.Mod.Manifest.Id, 0); // the first mod above the second again
        bindings.Configure("WE_SMART_WILD_AI_FLAG", true);
        Assert.Equal(1u, first.Functions.Call(context, "IsWildMonSmart").Value);

        uint normal = Named("DIFFICULTY_NORMAL"), hard = Named("DIFFICULTY_HARD");
        Assert.Equal(normal, first.Functions.Call(context, "GetCurrentDifficultyLevel").Value);
        first.Functions.Call(context, "SetCurrentDifficultyLevel", hard);
        bindings.Configure("B_VAR_DIFFICULTY", true);
        first.Functions.Call(context, "SetCurrentDifficultyLevel", hard);
        Assert.Equal(hard, first.Functions.Call(context, "GetCurrentDifficultyLevel").Value);
        Assert.Equal(hard, first.Vars.Get(context, bindings.Slot("B_VAR_DIFFICULTY")));
        ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
        second.Config.Configure("B_VAR_DIFFICULTY", 0u);
        Assert.Equal(normal, first.Functions.Call(context, "GetCurrentDifficultyLevel").Value);
        Assert.Equal(hard, first.Vars.Get(context, bindings.Slot("B_VAR_DIFFICULTY")));

        uint seeker = Named("ITEM_VS_SEEKER");
        uint unavailable = first.Functions.Call(context, "GetItemFieldFunc", seeker).Value;
        Assert.Equal(first.Symbols.Address("ItemUseOutOfBattle_CannotUse") & ~1u, unavailable & ~1u);
        bindings.Configure("I_VS_SEEKER_CHARGING", true);
        Assert.Equal(first.Symbols.Address("FieldUseFunc_VsSeeker") & ~1u, first.Functions.Call(context, "GetItemFieldFunc", seeker).Value & ~1u);
        second.Config.Configure("I_VS_SEEKER_CHARGING", 0u);
        Assert.Equal(unavailable, first.Functions.Call(context, "GetItemFieldFunc", seeker).Value);

        // The nine extended bindings through their consumers: selected TRUE each reads its own slot, FALSE turns it off.
        // Badge stat boosts (B_BADGE_BOOST at GEN_3): the Speed boost in GetBattlerTotalSpeedStat follows the bound flag
        second.Config.ConfigureNamed("B_BADGE_BOOST", "GEN_3");
        uint battleMons = first.Symbols.Address("gBattleMons"), speedOffset = (uint)first.Layout.Struct("BattlePokemon")["speed"].Offset;
        Memory.Write16(battleMons + speedOffset, 200);
        Memory.Write8(first.Symbols.Address("gBattlerPositions"), 0); // battler 0 is the player's (B_POSITION_PLAYER_LEFT)
        Memory.Write32(first.Symbols.Address("gBattleTypeFlags"), 0); // not a link, Frontier or trainer battle
        uint Speed() => first.Functions.Call(context, "GetBattlerTotalSpeedStat", 0, Named("ABILITY_NONE"), Named("HOLD_EFFECT_NONE")).Value;
        bindings.Configure("B_FLAG_BADGE_BOOST_SPEED", true);
        ushort speedFlag = bindings.Slot("B_FLAG_BADGE_BOOST_SPEED");
        first.Flags.Clear(context, speedFlag);
        uint plainSpeed = Speed();
        first.Flags.Set(context, speedFlag);
        Assert.Equal(plainSpeed * 11 / 10, Speed()); // the badge boost is x1.1, rounded down
        bindings.Configure("B_FLAG_BADGE_BOOST_SPEED", false);
        Assert.Equal(plainSpeed, Speed());
        first.Flags.Clear(context, speedFlag);
        foreach (string badge in (string[])["B_FLAG_BADGE_BOOST_ATTACK", "B_FLAG_BADGE_BOOST_DEFENSE", "B_FLAG_BADGE_BOOST_SPATK", "B_FLAG_BADGE_BOOST_SPDEF"])
        {
            bindings.Configure(badge, true);
            ushort badgeFlag = bindings.Slot(badge);
            Assert.Equal(badgeFlag, (ushort)bindings.Current(context, badge));
            first.Flags.Clear(context, badgeFlag);
            Assert.Equal(0u, first.Functions.Call(context, "ShouldGetStatBadgeBoost", badgeFlag, 0).Value);
            first.Flags.Set(context, badgeFlag);
            Assert.Equal(1u, first.Functions.Call(context, "ShouldGetStatBadgeBoost", badgeFlag, 0).Value);
            first.Flags.Clear(context, badgeFlag);
        }
        // B_EV_CAP_VARIABLE with B_EV_CAP_TYPE at EV_CAP_VARIABLE: GetCurrentEVCap reads the bound variable
        second.Config.ConfigureNamed("B_EV_CAP_TYPE", "EV_CAP_VARIABLE");
        bindings.Configure("B_EV_CAP_VARIABLE", true);
        first.Vars.Set(context, bindings.Slot("B_EV_CAP_VARIABLE"), 123);
        Assert.Equal(123u, first.Functions.Call(context, "GetCurrentEVCap").Value);
        first.Vars.Set(context, bindings.Slot("B_EV_CAP_VARIABLE"), 0);
        // Later checks in this run expect these two at their source values
        foreach (string option in (string[])["B_BADGE_BOOST", "B_EV_CAP_TYPE"])
            second.Config.Configure(option, second.Config.Default(context, option));
        // The follower allow-list variables: GetFirstLiveMon keeps only the party Pokemon the bound variables allow
        first.Functions.Call(context, "ZeroPlayerPartyMons");
        uint zigzagoon = (uint)first.Ids.Species["SPECIES_ZIGZAGOON"];
        first.Functions.Call(context, "CreateRandomMon", first.Party.Address, zigzagoon, 5);
        uint FirstLive() => first.Functions.Call(context, "GetFirstLiveMon").Value;
        Assert.Equal(first.Party.Address, FirstLive()); // unbound (0 in the source): any live Pokemon
        foreach (string allowed in (string[])["OW_FOLLOWERS_ALLOWED_SPECIES", "OW_FOLLOWERS_ALLOWED_MET_LVL", "OW_FOLLOWERS_ALLOWED_MET_LOC"])
            bindings.Configure(allowed, true);
        ushort speciesVar = bindings.Slot("OW_FOLLOWERS_ALLOWED_SPECIES"), levelVar = bindings.Slot("OW_FOLLOWERS_ALLOWED_MET_LVL"),
            locationVar = bindings.Slot("OW_FOLLOWERS_ALLOWED_MET_LOC");
        uint metLevel = first.Functions.Call(context, "GetMonData2", first.Party.Address, Named("MON_DATA_MET_LEVEL")).Value;
        uint metLocation = first.Functions.Call(context, "GetMonData2", first.Party.Address, Named("MON_DATA_MET_LOCATION")).Value;
        first.Vars.Set(context, speciesVar, (ushort)zigzagoon);
        first.Vars.Set(context, levelVar, (ushort)metLevel);
        first.Vars.Set(context, locationVar, (ushort)metLocation);
        Assert.Equal(first.Party.Address, FirstLive());
        first.Vars.Set(context, speciesVar, (ushort)(zigzagoon + 1));
        Assert.Equal(0u, FirstLive());
        first.Vars.Set(context, speciesVar, (ushort)zigzagoon);
        first.Vars.Set(context, levelVar, (ushort)(metLevel + 1));
        Assert.Equal(0u, FirstLive());
        first.Vars.Set(context, levelVar, (ushort)metLevel);
        first.Vars.Set(context, locationVar, (ushort)(metLocation + 1));
        Assert.Equal(0u, FirstLive());
        foreach (string allowed in (string[])["OW_FOLLOWERS_ALLOWED_SPECIES", "OW_FOLLOWERS_ALLOWED_MET_LVL", "OW_FOLLOWERS_ALLOWED_MET_LOC"])
            bindings.Configure(allowed, false);
        Assert.Equal(first.Party.Address, FirstLive()); // FALSE leaves the allow-list off
        first.Functions.Call(context, "ZeroPlayerPartyMons");

        // Native-owned immediate contexts run real bytecode; no ScriptContext is constructed by the test.
        uint Script(string native, ushort selector, params byte[] operands)
        {
            var bytes = new List<byte> { checked((byte)Named("SCR_OP_CALLNATIVE")) };
            bytes.AddRange(BitConverter.GetBytes(checked((first.Symbols.Address(native) | 1u) + Named("SCRIPT_NATIVE_EFFECTS_OFFSET"))));
            bytes.AddRange(BitConverter.GetBytes(selector));
            bytes.AddRange(operands);
            bytes.Add(checked((byte)Named("SCR_OP_END")));
            uint address = NativeMemory.Allocate(bytes.Count, "native-proof-binding-script");
            for (int i = 0; i < bytes.Count; i++) Memory.Write8(address + (uint)i, bytes[i]);
            return address;
        }
        ushort flag = bindings.Slot("OW_FLAG_MOVE_UNION_ROOM_CHECK");
        uint write = Script("ADMG_ScriptWriteFeatureFlag", flag, 1);
        Assert.Equal(1u, first.Functions.Call(context, "Script_HasNoEffect", write).Value); // Absent binding: no save effect.
        Assert.False(first.Flags.Get(context, flag));
        bindings.Configure("OW_FLAG_MOVE_UNION_ROOM_CHECK", true);
        Assert.Equal(0u, first.Functions.Call(context, "Script_HasNoEffect", write).Value); // Bound: stop before mutation.
        Assert.False(first.Flags.Get(context, flag));
        Assert.Equal(0u, first.Functions.Call(context, "RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), write, 0).Value);
        Assert.True(first.Flags.Get(context, flag));
        uint clear = Script("ADMG_ScriptWriteFeatureFlag", flag, 0);
        first.Functions.Call(context, "RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), clear, 0);
        Assert.False(first.Flags.Get(context, flag));

        ushort remembered = bindings.Slot("VAR_LAST_REPEL_LURE_USED");
        bindings.Configure("VAR_LAST_REPEL_LURE_USED", true);
        uint superRepel = Named("ITEM_SUPER_REPEL");
        first.Vars.Set(context, remembered, superRepel);
        Assert.Equal(0u, first.Functions.Call(context, "RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"),
            first.Symbols.Address("EventScript_BufferSprayName"), 0).Value);
        uint expectedName = first.Functions.Call(context, "GetItemName", superRepel).Value;
        uint bufferedName = first.Symbols.Address("gStringVar1");
        Assert.Equal(Enumerable.Range(0, 8).Select(i => Memory.Read8(expectedName + (uint)i)),
            Enumerable.Range(0, 8).Select(i => Memory.Read8(bufferedName + (uint)i)));
        first.Vars.Set(context, remembered, 70000); // Adapter must preserve full-width variable values.
        ushort destination = checked((ushort)Named("VAR_0x8004"));
        uint copy = Script("ADMG_ScriptCopyFeatureVar", remembered, BitConverter.GetBytes(destination));
        Assert.Equal(1u, first.Functions.Call(context, "Script_HasNoEffect", copy).Value);
        Assert.Equal(70000u, first.Vars.Get(context, destination));
        ushort dormantDestination = bindings.Slot("B_VAR_DIFFICULTY");
        uint savedCopy = Script("ADMG_ScriptCopyFeatureVar", remembered, BitConverter.GetBytes(dormantDestination));
        Assert.Equal(0u, first.Functions.Call(context, "Script_HasNoEffect", savedCopy).Value);
        Assert.Equal(hard, first.Vars.Get(context, dormantDestination)); // Analysis stops before changing a saved-class destination.
        second.Config.Configure("VAR_LAST_REPEL_LURE_USED", 0u);
        first.Functions.Call(context, "RunScriptImmediatelyUntilEffect_Internal", Named("SCREFF_V1"), copy, 0);
        Assert.Equal(0u, first.Vars.Get(context, destination));
        Assert.Equal(70000u, first.Vars.Get(context, remembered));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    // While one exists, saves of the mod order and mod settings keep trying for about 0.7 seconds when another program
    // holds the file. Disposing it puts the earlier setting back.
    private sealed class HeldFileRetry : IDisposable
    {
        private readonly bool _previous = ModManager.RetriesHeldFiles;

        public HeldFileRetry() => ModManager.RetriesHeldFiles = true;

        public void Dispose() => ModManager.RetriesHeldFiles = _previous;
    }

    private static void OnGameThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = error; }
        }, 16 * 1024 * 1024) { Name = "Game" };
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
