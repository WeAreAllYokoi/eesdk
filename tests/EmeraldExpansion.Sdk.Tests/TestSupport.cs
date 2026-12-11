using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json.Nodes;
using ADMG101.HostContracts;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ADMG101.ModApi.Descriptors;

// The runtime's hardware, hook chains and mod list are process-wide statics.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Compiles C# into assemblies, the way the runtime's Recompilation.Tests compile generated game code.</summary>
internal static class Compiler
{
    private static readonly MetadataReference[] References =
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(RecompContext).Assembly.Location)
            .Append(typeof(Memory).Assembly.Location)
            .Distinct()
            .Select(path => MetadataReference.CreateFromFile(path))];

    public static byte[] Compile(string assemblyName, string source, params byte[][] references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source)],
            References.Concat(references.Select(image => MetadataReference.CreateFromImage(image))),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        if (!result.Success)
        {
            throw new InvalidOperationException(string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        }

        return image.ToArray();
    }
}

/// <summary>A load context of its own, so two builds of EmeraldExpansion.GameFunctions can be loaded side by side.</summary>
internal sealed class GameLoadContext(string name) : AssemblyLoadContext(name)
{
    private readonly Dictionary<string, Assembly> _loaded = [];

    public Assembly Add(byte[] image)
    {
        var assembly = LoadFromStream(new MemoryStream(image));
        _loaded[assembly.GetName().Name!] = assembly;
        return assembly;
    }

    protected override Assembly? Load(AssemblyName assemblyName) => _loaded.GetValueOrDefault(assemblyName.Name!);
}

/// <summary>
/// A synthetic game assembly with the shape GBARecomp generates: <c>RecompiledFuncs.Data</c> constants, and for every function
/// <c>Funcs.X</c> dispatching through <c>Funcs.Patches.X</c> to <c>Funcs.Original.X</c>, plus <c>Funcs.Table</c>.
/// </summary>
internal sealed class SyntheticGame
{
    public const string AssemblyName = "EmeraldExpansion.GameFunctions";

    private SyntheticGame(byte[] image, Assembly assembly)
    {
        Image = image;
        Assembly = assembly;
        Funcs = assembly.GetType("RecompiledFuncs.Funcs")!;
    }

    public byte[] Image { get; }

    public Assembly Assembly { get; }

    public Type Funcs { get; }

    public GameAssemblyBinding Binding => GameAssemblyBinding.Find([Assembly]);

    public static string Source(IEnumerable<(string Name, uint Address)> data, IEnumerable<(string Name, uint Address, string Body)> functions)
    {
        var s = new StringBuilder();
        s.AppendLine("using System; using System.Collections.Generic; using AGBModern; using LibRecomp;");
        s.AppendLine("namespace RecompiledFuncs;");
        s.AppendLine("public static class Data {");
        foreach (var (name, address) in data)
        {
            s.AppendLine($"    public const uint {name} = 0x{address:X8};");
        }

        s.AppendLine("}");
        var list = functions.ToList();
        s.AppendLine("public static partial class Funcs {");
        s.AppendLine("    public static uint[] Seen = new uint[32];");
        s.AppendLine("    public static List<string> Log = new List<string>();");
        s.AppendLine("    public static readonly (uint Address, RecompFunc Function)[] Table = new (uint, RecompFunc)[] {");
        foreach (var f in list)
        {
            s.AppendLine($"        (0x{f.Address:X8}, {f.Name}),");
        }

        s.AppendLine("    };");
        s.AppendLine("    public static readonly (uint Address, uint Size, RecompFunc Function)[] RAMFunctions = new (uint, uint, RecompFunc)[0];");
        foreach (var f in list)
        {
            s.AppendLine($"    public static void {f.Name}(RecompContext ctx) => Patches.{f.Name}(ctx);");
        }

        s.AppendLine("    public static class Patches {");
        foreach (var f in list)
        {
            s.AppendLine($"        public static RecompFunc {f.Name} = Original.{f.Name};");
        }

        s.AppendLine("    }");
        s.AppendLine("    public static partial class Original {");
        foreach (var f in list)
        {
            s.AppendLine($"        public static void {f.Name}(RecompContext ctx) {{ {f.Body} }}");
        }

        s.AppendLine("    }");
        s.AppendLine("}");
        return s.ToString();
    }

    public static SyntheticGame Load(GameLoadContext context, string source)
    {
        byte[] image = Compiler.Compile(AssemblyName, source);
        return new SyntheticGame(image, context.Add(image));
    }

    public RecompFunc Function(string name) => Funcs.GetMethod(name, [typeof(RecompContext)])!.CreateDelegate<RecompFunc>();

    public uint[] Seen => (uint[])Funcs.GetField("Seen")!.GetValue(null)!;

    public List<string> Log => (List<string>)Funcs.GetField("Log")!.GetValue(null)!;
}

/// <summary>
/// The game every hook, guest-call and field-boundary test runs against, loaded once: the mod runtime keys hook chains by
/// function name for the whole process. It has every symbol the SDK requires for build 46 and a few test functions.
/// </summary>
internal static class FakeGame
{
    public const uint Main = 0x03001000;
    public const uint ScriptFlag = 0x02020000;
    public const uint LockFlag = 0x02020001;
    public const uint UnwindTarget = 0x08FFFF00;

    // The battle and field state the wrapper tests' functions keep: an SFC32 state, the fishing streak, the time of day
    public const uint RngValue = 0x02020200;
    public const uint FishingStreak = 0x02020220;
    public const uint TimeOfDay = 0x02020224;
    public const uint BattlersCount = 0x02020228;

    // What the fake game's IsLinkMaster returns; build 46 decides it in battle init, so a test sets it at the boundary
    public const uint LinkMaster = 0x02020230;

    private static readonly Lazy<SyntheticGame> Shared = new(Build);

    public static SyntheticGame Game => Shared.Value;

    /// <summary>
    /// Build 46's descriptor plus the prototypes of the test functions, so calls of them are checked like any other. Its flag
    /// accessors take a <c>u32</c> id and <c>CreateBoxMon</c> a <c>u32</c> species; the added trainers' defeat flags start at
    /// <c>0x10000</c>, as many as <c>gADMG_RegistryCounts.addedTrainers</c> says (<see cref="FakeAccessors.SetAddedTrainers"/>),
    /// and the save keeps them in a section of their own.
    /// </summary>
    public static SdkLayout Layout { get; } = SdkLayout.From(TestDescriptors.Edited(root =>
    {
        var functions = root["functions"]!.AsObject();
        foreach (var (name, prototype) in TestFunctionPrototypes)
            functions[name] = TestDescriptors.Prototype(prototype);
    }));

    /// <summary><c>gADMG_RegistryCounts</c> of the fake game.</summary>
    public const uint RegistryCounts = 0x0203F000;

    /// <summary>The test functions' prototypes, in the pin form.</summary>
    public static (string Name, string Prototype)[] TestFunctionPrototypes =>
    [
        ("Probe", "(u32)->u32"), ("Probe6", "(u32,u32,u32,u32,u32,u32)->u32"), ("Thrower", "(u32)->void"), ("Unwinder", "()->void"),
        ("Outer", "()->u32"), ("Inner", "()->u32"), ("WriteOut", "(ptr,ptr,ptr)->u8"), ("ChainTarget", "()->u32"),
        ("ThrowTarget", "()->void"), ("ReplaceTarget", "()->u32"), ("ReplacedTwice", "()->u32"),
        ("StackArgs", "(u32,u32,u32,u32,u32,u32)->void"), ("StackArgsHooked", "(u32,u32,u32,u32,u32,u32)->void"), ("WrappedAfterReserve", "()->void"),
        ("Resetter", "()->void"), ("DirectOnly", "()->void"),
        ("ShowPokemonSummaryScreen", "(u8,ptr,u8,u8,ptr)->void"), ("SetMainCallback2", "(ptr)->void"), ("CB2_ReturnToField", "()->void"),
    ];

    private static uint s_overworld;

    public static uint CB2OverworldAddress
    {
        get
        {
            _ = Game;
            return s_overworld;
        }
    }

    private static SyntheticGame Build()
    {
        var data = new List<(string, uint)>
        {
            ("gMain", Main), ("gLastViewedMonIndex", 0x02020010), ("gInitialSummaryScreenCallback", 0x02020030),
            ("gSpecialVar_MonBoxId", 0x02020034), ("gSpecialVar_MonBoxPos", 0x02020038), ("sDup", 0x02010000), ("sDup_02010100", 0x02010100), ("gUnknown_0203CF5C", 0x0203CF5C),
            ("gRngValue", RngValue), ("gChainFishingDexNavStreak", FishingStreak), ("gADMG_RegistryCounts", RegistryCounts),
            ("gBattlersCount", BattlersCount),
        };
        var existing = new HashSet<string>(data.Select(d => d.Item1), StringComparer.Ordinal);
        uint next = 0x02000000;
        foreach (string name in RequiredSymbols.Data(Layout).Where(n => !existing.Contains(n)))
        {
            data.Add((name, next));
            next += 0x100;
        }

        var bodies = new Dictionary<string, string>
        {
            ["Overworld_SendKeysToLinkIsRunning"] = "ctx.R0 = 0;",
            ["IsLinkMaster"] = $"ctx.R0 = Memory.Read8(0x{LinkMaster:X8}u);",
            // The real GetBattlerTrainer (src/battle_controllers.c) maps battlers to the four parties from gBattleTypeFlags;
            // these tests use singles and doubles, where the even battlers are the player's and the odd ones the opponents'
            ["GetBattlerTrainer"] = "ctx.R0 = ctx.R0 & 1;",
            ["ScriptContext_IsEnabled"] = $"ctx.R0 = Memory.Read8(0x{ScriptFlag:X8}u);",
            ["ArePlayerFieldControlsLocked"] = $"ctx.R0 = Memory.Read8(0x{LockFlag:X8}u);",
            ["Probe"] = """
                Seen[0] = ctx.R0; Seen[1] = ctx.R1; Seen[2] = ctx.R2; Seen[3] = ctx.R3; Seen[4] = ctx.R13;
                Seen[5] = Memory.Read32(ctx.R13); Seen[6] = Memory.Read32(ctx.R13 + 4); Seen[7] = ctx.R14;
                ctx.R1 = 0xDEAD0001; ctx.R2 = 0xDEAD0002; ctx.R3 = 0xDEAD0003; ctx.R4 = 0xDEAD0004; ctx.R5 = 0xDEAD0005;
                ctx.R6 = 0xDEAD0006; ctx.R7 = 0xDEAD0007; ctx.R8 = 0xDEAD0008; ctx.R9 = 0xDEAD0009; ctx.R10 = 0xDEAD000A;
                ctx.R11 = 0xDEAD000B; ctx.R12 = 0xDEAD000C; ctx.R13 = 0x03000004; ctx.R14 = 0xDEAD000E;
                ctx.N = !ctx.N; ctx.Z = !ctx.Z; ctx.C = !ctx.C; ctx.V = !ctx.V;
                ctx.R0 = 0x00C0FFEE;
                """,
            ["Thrower"] = "ctx.R4 = 0xBAD; ctx.R13 = 0x03000008; ctx.Z = !ctx.Z; throw new InvalidOperationException(\"boom\");",
            ["Unwinder"] = $"ctx.R5 = 0xBAD; Recomp.IndirectJump(ctx, 0x{UnwindTarget:X8}u);",
            ["Outer"] = "Funcs.Inner(ctx);",
            ["Inner"] = "ctx.R0 = 7;",
            ["WriteOut"] = "Memory.Write16(ctx.R0, 0x0019); Memory.Write32(ctx.R1, 1); Memory.Write32(ctx.R2, 0); ctx.R0 = 1;",
            ["ChainTarget"] = "Log.Add(\"body\"); ctx.R0 = 10;",
            ["ThrowTarget"] = "",
            ["ReplaceTarget"] = "ctx.R0 = 1;",
            ["ReplacedTwice"] = "ctx.R0 = 1;",
            ["StackArgs"] = "Seen[8] = ctx.R13; Seen[9] = Memory.Read32(ctx.R13); Seen[10] = Memory.Read32(ctx.R13 + 4);",
            ["StackArgsHooked"] = "Seen[8] = ctx.R13; Seen[9] = Memory.Read32(ctx.R13); Seen[10] = Memory.Read32(ctx.R13 + 4);",
            ["Resetter"] = "Recomp.SWI(ctx, 0);",
            ["DirectOnly"] = "Log.Add(\"direct-only\");",
            ["ShowPokemonSummaryScreen"] = $"if (Seen[23] != 0) throw new InvalidOperationException(\"summary open failed\"); Seen[12]++; Seen[13] = ctx.R0; Seen[14] = ctx.R1; Seen[15] = ctx.R2; Seen[16] = ctx.R3; Seen[17] = Memory.Read32(ctx.R13); Memory.Write32(0x{Main + 4:X8}u, 0x08F00001u);",
            ["SetMainCallback2"] = $"Seen[20] = ctx.R0; Memory.Write32(0x{Main + 4:X8}u, ctx.R0);",
            ["CB2_ReturnToField"] = "",
            ["GetBoxedMonPtr"] = "ctx.R0 = 0;",   // the stored Pokémon's summary: present, not driven by these tests
            ["GetBoxMonData2"] = "ctx.R0 = 0;",

            ["WrappedAfterReserve"] = "Log.Add(\"wrapped-after-reserve\");",

            // The game functions the SDK's battle, random and field wrappers wrap or call, reduced to what the tests observe. The
            // RNG is src/random.c's SFC32 step over gRngValue; SeedRng sets a state from the seed (the real one also mixes it).
            ["SeedRng"] = $"Memory.Write32(0x{RngValue:X8}u, 0); Memory.Write32(0x{RngValue + 4:X8}u, 0); Memory.Write32(0x{RngValue + 8:X8}u, ctx.R0); Memory.Write32(0x{RngValue + 12:X8}u, 1);",
            ["Random32"] = $"""
                uint a = Memory.Read32(0x{RngValue:X8}u), b = Memory.Read32(0x{RngValue + 4:X8}u), c = Memory.Read32(0x{RngValue + 8:X8}u), n = Memory.Read32(0x{RngValue + 12:X8}u);
                uint r = a + b + n;
                Memory.Write32(0x{RngValue:X8}u, b ^ (b >> 9)); Memory.Write32(0x{RngValue + 4:X8}u, c * 9); Memory.Write32(0x{RngValue + 8:X8}u, r + ((c << 21) | (c >> 11))); Memory.Write32(0x{RngValue + 12:X8}u, n + 1);
                ctx.R0 = r;
                """,
            ["RandomWeightedIndex"] = """
                var weights = new List<string>(); uint best = 0;
                for (uint i = 0; i < ctx.R1; i++) { weights.Add(Memory.Read8(ctx.R0 + i).ToString()); if (Memory.Read8(ctx.R0 + i) > Memory.Read8(ctx.R0 + best)) best = i; }
                Log.Add("weights " + string.Join(",", weights)); ctx.R0 = best;
                """,
            ["DoTrainerPartyPool"] = "Funcs.Random32(ctx); Log.Add(\"pool draw \" + ctx.R0);",
            ["IsAceMon"] = "ctx.R0 = ctx.R1 == 5 ? 1u : 0u;",
            ["AI_DynamicFunc"] = "ctx.R0 = ctx.R3; ctx.R1 = 0xBAD; ctx.R2 = 0xBAD;",
            ["SetStartingStatus"] = "Log.Add(\"starting status \" + ctx.R0);",
            ["SwitchInClearSetData"] = "Log.Add(\"switch in \" + ctx.R0); ctx.R0 = 0xBAD;",
            ["TryDoEventsBeforeFirstTurn"] = "Log.Add(\"first turn\");",
            // Build 46's text speed: GCC split GetPlayerTextSpeed into its forceMidTextSpeed head and GetPlayerTextSpeed.part.0 (the
            // saved option, here MID), and every getter inlines the head and calls the clone, never GetPlayerTextSpeed itself
            ["GetPlayerTextSpeed_part_0"] = "ctx.R0 = 1;",
            ["GetPlayerTextSpeed"] = "Funcs.GetPlayerTextSpeed_part_0(ctx);",
            ["GetPlayerTextSpeedDelay"] = "Funcs.GetPlayerTextSpeed_part_0(ctx); ctx.R0 = new uint[] { 8, 4, 1, 0 }[ctx.R0];",
            ["GetPlayerTextSpeedModifier"] = "Funcs.GetPlayerTextSpeed_part_0(ctx); ctx.R0 = new uint[] { 1, 2, 4, 8 }[ctx.R0];",
            ["GetPlayerTextScrollSpeed"] = "Funcs.GetPlayerTextSpeed_part_0(ctx); ctx.R0 = new uint[] { 1, 2, 4, 6 }[ctx.R0];",
            ["IsPlayerTextSpeedInstant"] = "Funcs.GetPlayerTextSpeed_part_0(ctx); ctx.R0 = ctx.R0 == 3 ? 1u : 0u;",
            ["GetLocationMusic"] = "ctx.R0 = 0x100;",
            // The sprite text printer: logs its arguments (sprite, font, x in r0, r1, r3; y, speed, callback on the stack) and the text's first bytes
            ["AddSpriteTextPrinterParameterized"] = "Log.Add($\"sprite text {ctx.R0} {ctx.R1} at {ctx.R3},{Memory.Read32(ctx.R13)} speed {Memory.Read32(ctx.R13 + 4)} callback {Memory.Read32(ctx.R13 + 8)} text {Memory.Read8(ctx.R2):X2} {Memory.Read8(ctx.R2 + 1):X2} {Memory.Read8(ctx.R2 + 2):X2}\"); ctx.R0 = 1;",
            ["GetTimeOfDay"] = $"ctx.R0 = Memory.Read8(0x{TimeOfDay:X8}u);",
            ["UpdateChainFishingStreak"] = $"byte s = Memory.Read8(0x{FishingStreak:X8}u); if (s < 255) Memory.Write8(0x{FishingStreak:X8}u, (byte)(s + 1));",

            // Followers: the compiled-out UpdateFollowingPokemon, and a party lead (species Seen[28]) with no map graphics
            ["UpdateFollowingPokemon"] = "Log.Add(\"compiled out\"); Funcs.RemoveFollowingPokemon(ctx);",
            ["RemoveFollowingPokemon"] = "Log.Add(\"remove follower\");",
            ["GetFollowerObject"] = "ctx.R0 = 0;",
            ["GetFollowerInfo"] = "Memory.Write16(ctx.R0, (ushort)Seen[28]); Memory.Write32(ctx.R1, 0); Memory.Write32(ctx.R2, 0); ctx.R0 = Seen[28] != 0 ? 1u : 0u;",
            ["SpeciesToGraphicsInfo"] = "Log.Add(\"graphics for \" + ctx.R0); ctx.R0 = 0;",
            ["PlayerHasFollowerNPC"] = "ctx.R0 = 0;",
            ["GetGraphicsIdForMon"] = "",
            ["SpawnSpecialObjectEventParameterized"] = "",
            ["MoveObjectEventToMapCoords"] = "",
            ["FollowerSetGraphics"] = "",
        };
        bodies["Probe6"] = bodies["Probe"];
        var functions = new List<(string, uint, string)> { ("sFunc", 0x08000500, ""), ("sFunc_08000600", 0x08000600, "") };
        uint address = 0x08100000;
        foreach (string name in RequiredSymbols.Functions.Concat(bodies.Keys).Distinct())
        {
            if (name == "CB2_Overworld")
            {
                s_overworld = address;
            }

            functions.Add((name, address, bodies.GetValueOrDefault(name, "")));
            address += 0x40;
        }

        return SyntheticGame.Load(new GameLoadContext("fake-game"), SyntheticGame.Source(data, functions));
    }
}

/// <summary>Build 46, the build the SDK supports.</summary>
internal static class Target
{
    /// <summary>Emerald Expansion build 46, the build the SDK targets and the fake game's descriptor.</summary>
    public const string GameId = "emerald-expansion-1.18.0-d3a8882-admg101-r46";
    public const string RomSha1 = "5a45e68530ff1854b3ee51fd9133c3cec5d0cc6f";
    public const string ElfSha256 = "c39737ec694f037dbbb1c83f0662ae6c0e1338c03e1cfa7be997b2059f99da8b";
    public const string PreparedDllSha256 = "4cb31e1628d06235af508462b4f941cf9da2e1f0a85bdf64b4b7be344372251c";

    /// <summary>How a contributor makes the prepared assembly and the ROM the profile's development binding names.</summary>
    public const string HowToPrepare =
        "In the ADMG-101 checkout (AdmgPlatformRoot), build the ROM in WSL with `python3 -B tools/recipe/build_game.py " + GameId + "`, then the assembly with " +
        "`target-recipes/build-prepared.ps1 -Recipe " + GameId + " -Rom '<workspace>/romwork/Pokemon Emerald Expansion (USA)/build-46/pokeemerald.admgrom'`.";

    // Build 46's profile binds the prepared assembly and the ROM it was made from (repository-relative development paths)
    private static readonly Lazy<DevelopmentBinding?> Binding = new(() =>
        GameProfile.Load(Path.Combine(PlatformRoot, "target-profiles", GameId + ".json")).Development);

    /// <summary>The prepared build 46 game assembly the r46 profile's development binding names; EE_SDK_DLL overrides it.</summary>
    public static string PreparedDll => Environment.GetEnvironmentVariable("EE_SDK_DLL") is { Length: > 0 } dll ? dll
        : Binding.Value?.GameAssemblyPath ?? throw new InvalidOperationException($"{GameId}'s profile has no development assembly binding.");

    /// <summary>The build 46 ROM the r46 profile's development binding names; EE_SDK_ROM overrides it.</summary>
    public static string Rom => Environment.GetEnvironmentVariable("EE_SDK_ROM") is { Length: > 0 } rom ? rom
        : Binding.Value?.RomPath ?? throw new InvalidOperationException($"{GameId}'s profile has no development ROM binding.");

    /// <summary>Build 46's symbols.json.gz, as the platform the tests run on carries it.</summary>
    public static string Symbols => Path.Combine(PlatformRoot, "target-recipes", GameId, "symbols.json.gz");

    /// <summary>The ADMG-101 checkout the tests run on (AdmgPlatformRoot): build 46's profile and recipe are there.</summary>
    public static string PlatformRoot => Path.GetFullPath(typeof(Target).Assembly.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "AdmgPlatform").Value!);
}

/// <summary>Mods with a mod.json and no code, opened by the real runtime scanner, so hooks go through real <see cref="Mod"/>s.</summary>
internal static class TestMods
{
    private static readonly Lazy<IReadOnlyDictionary<string, Mod>> Mods = new(Scan);

    public static ADMG101.ModApi.Mod A => Get("sdk-test-a");

    public static ADMG101.ModApi.Mod B => Get("sdk-test-b");

    public static ADMG101.ModApi.Mod C => Get("sdk-test-c");

    public static ADMG101.ModApi.Mod WithoutSdkDependency => Get("sdk-test-nodep");

    /// <summary>A test mod's handle, as the SDK receives it.</summary>
    public static ADMG101.ModApi.Mod Get(string id) => ModApiMod.For(Mods.Value[id]);

    /// <summary>A test mod as the runtime holds it.</summary>
    public static Mod Runtime(string id) => Mods.Value[id];

    private static string? s_root;

    /// <summary>
    /// Puts these mods back in the runtime's list (other tests' sessions replace it), in their folders' order: each "-a" mod
    /// above its "-b" mod. For tests that compare two of them, which the player's order decides.
    /// </summary>
    public static void InTheList()
    {
        _ = Mods.Value;
        Recomp.RegisterConfigPath(s_root!);
        Recomp.Start(new SemanticVersion(0, 1, 0), _ => { });
    }

    private static IReadOnlyDictionary<string, Mod> Scan()
    {
        string root = s_root = Path.Combine(Path.GetTempPath(), $"ee-sdk-tests-{Environment.ProcessId}-{Guid.NewGuid():N}");
        foreach (string id in (string[])["sdk-test-a", "sdk-test-b", "sdk-test-c", "sdk-test-nodep", "sdk-test-policy-a", "sdk-test-policy-b", "sdk-test-policy-c", "sdk-test-clock-a", "sdk-test-clock-b", "sdk-test-binding-a", "sdk-test-binding-b", "sdk-test-binding-c", "sdk-test-setting-a", "sdk-test-setting-b", "sdk-test-owe-a", "sdk-test-owe-b", "sdk-test-berry-a", "sdk-test-berry-b"])
        {
            string folder = Directory.CreateDirectory(Path.Combine(root, "mods", id)).FullName;
            string dependencies = id == "sdk-test-nodep" ? "[]" : "[\"emerald-expansion-sdk:^0.2.0\"]";
            File.WriteAllText(Path.Combine(folder, "mod.json"),
                $$"""{"id": "{{id}}", "game_id": "emerald-expansion", "display_name": "{{id}}", "version": "1.0.0", "authors": ["tests"], "minimum_recomp_version": "0.1.0", "dependencies": {{dependencies}}}""");
        }

        Recomp.RegisterConfigPath(root);
        Recomp.Start(new SemanticVersion(0, 1, 0), _ => { });
        return ModManager.Mods.ToDictionary(mod => mod.Manifest.Id);
    }
}

internal static class Threads
{
    /// <summary>Runs <paramref name="action"/> on a new thread named <paramref name="name"/> (the runtime's game thread is "Game") and rethrows what it threw.</summary>
    public static void Run(Action action, string name = "Game")
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                error = e;
            }
        }, 16 * 1024 * 1024) { Name = name };
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    /// <summary>Runs <paramref name="callback"/> on the game thread inside a guest context, as a hook does.</summary>
    public static void InContext(RecompContext registers, Action<GuestContext> callback) => Run(() => GuestContext.Run(registers, callback));
}

/// <summary>Descriptors for tests: build 46's committed descriptor, edited.</summary>
internal static class TestDescriptors
{
    /// <summary>Build 46's committed descriptor.</summary>
    public static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "layouts", Target.GameId + ".json");

    private static readonly Lazy<string> Text = new(() => File.ReadAllText(Path));

    /// <summary>Build 46's descriptor after <paramref name="edit"/>.</summary>
    public static GameApiDescriptor Edited(Action<JsonObject> edit)
    {
        var root = JsonNode.Parse(Text.Value)!.AsObject();
        edit(root);
        return GameApiDescriptor.Parse(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString())));
    }

    /// <summary>
    /// Removes build 46's own named values starting with <paramref name="prefix"/> (constants, and names in the id tables, which
    /// named lookups also read), for a test that measures its own set of them (deliberately unrelated values) and must not
    /// collide with the build's.
    /// </summary>
    public static void RemoveConstants(JsonObject root, string prefix)
    {
        bool Matches(string key) => key.StartsWith(prefix, StringComparison.Ordinal);
        var tables = root["ids"]!.AsObject().Select(t => t.Value?["names"] as JsonObject).OfType<JsonObject>();
        foreach (var names in tables.Prepend(root["constants"]!.AsObject()).ToList())
        {
            foreach (string name in names.Select(n => n.Key).Where(Matches).ToList())
            {
                names.Remove(name);
            }
        }
    }

    /// <summary>A descriptor function entry for a pin-form signature like <c>(u16,u8)-&gt;u8</c>.</summary>
    public static JsonObject Prototype(string signature)
    {
        var (_, normalised) = FunctionRequirement.Parse("F" + signature);
        string inner = normalised![1..normalised!.IndexOf(')')];
        string ret = normalised[(normalised.IndexOf("->", StringComparison.Ordinal) + 2)..];
        var parameters = new JsonArray([.. (inner.Length == 0 ? [] : inner.Split(',')).Select(p => (JsonNode)JsonValue.Create(p)!)]);
        return new JsonObject { ["c"] = "test " + signature, ["ret"] = ret, ["params"] = parameters };
    }
}
