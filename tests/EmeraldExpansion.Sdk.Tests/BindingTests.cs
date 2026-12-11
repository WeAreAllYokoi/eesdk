using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using LibRecomp;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class BindingTests
{
    private delegate ref RecompFunc SlotGetter();

    private static readonly Lazy<(SyntheticGame A, SyntheticGame B, Assembly ModAgainstA)> Builds = new(() =>
    {
        // Two builds of the same game assembly whose data moved (+0x10 for every ROM symbol)
        static string Build(uint main, uint species) => SyntheticGame.Source(
            [("gMain", main), ("gSpeciesInfo", species)],
            [("SharedFunction", 0x08000200, "ctx.R0 = 1;"), ("CB2_Overworld", 0x08000300, "")]);
        var contextA = new GameLoadContext("build-a");
        var a = SyntheticGame.Load(contextA, Build(0x03001000, 0x087B962C));
        var contextB = new GameLoadContext("build-b");
        var b = SyntheticGame.Load(contextB, Build(0x03001000, 0x087B963C));

        // A mod compiled against build A, as a mod referencing EmeraldExpansion.GameFunctions would be, then loaded with build B
        byte[] mod = Compiler.Compile("CompiledAgainstA", """
            public static class CompiledMod
            {
                public static uint SpeciesInfo() => RecompiledFuncs.Data.gSpeciesInfo;
            }
            """, a.Image);
        return (a, b, contextB.Add(mod));
    });

    [Fact]
    public void DataAddressesAreTheLoadedBuildsAndNeverCompiledIn()
    {
        var (a, b, modAgainstA) = Builds.Value;
        Assert.Equal(SymbolLookup.Found, a.Binding.FindData("gSpeciesInfo", out uint inA));
        Assert.Equal(SymbolLookup.Found, b.Binding.FindData("gSpeciesInfo", out uint inB));
        Assert.Equal(0x087B962Cu, inA);
        Assert.Equal(0x087B963Cu, inB);
        Assert.Equal(new GameSymbols(b.Binding).Address("gSpeciesInfo"), inB);

        // The hazard the SDK avoids: Data's constants are baked into whatever compiles against them
        uint baked = (uint)modAgainstA.GetType("CompiledMod")!.GetMethod("SpeciesInfo")!.Invoke(null, null)!;
        Assert.Equal(inA, baked);
        Assert.NotEqual(inB, baked);
    }

    [Fact]
    public void ExactlyOneLoadedGameAssemblyIsBound()
    {
        var (a, b, _) = Builds.Value;
        Assert.Same(a.Assembly, GameAssemblyBinding.Find([typeof(BindingTests).Assembly, a.Assembly]).Assembly);
        Assert.Contains("More than one", Assert.Throws<InvalidOperationException>(() => GameAssemblyBinding.Find([a.Assembly, b.Assembly])).Message);
        Assert.Contains("No game assembly", Assert.Throws<InvalidOperationException>(() => GameAssemblyBinding.Find([typeof(BindingTests).Assembly])).Message);
    }

    [Fact]
    public void PatchSlotsAreTheLoadedBuildsOwnFields()
    {
        var (a, b, _) = Builds.Value;
        ref RecompFunc slotA = ref a.Binding.PatchSlot("SharedFunction");
        ref RecompFunc slotB = ref b.Binding.PatchSlot("SharedFunction");
        Assert.False(Unsafe.AreSame(ref slotA, ref slotB));
        Assert.Same(a.Assembly, slotA.Method.DeclaringType!.Assembly);
        Assert.Same(b.Assembly, slotB.Method.DeclaringType!.Assembly);
        Assert.Equal("Original", slotA.Method.DeclaringType!.Name);

        // The ref is the field itself, the same storage `ref Funcs.Patches.X` gives compiled code
        var getter = Compiler.Compile("SlotGetter", """
            public static class Getter
            {
                public static ref LibRecomp.RecompFunc Slot() => ref RecompiledFuncs.Funcs.Patches.SharedFunction;
            }
            """, a.Image);
        var context = new GameLoadContext("slot-getter");
        context.Add(a.Image);
        var compiled = context.Add(getter).GetType("Getter")!.GetMethod("Slot")!.CreateDelegate<SlotGetter>();
        var bindingInContext = GameAssemblyBinding.Find([context.Assemblies.First(x => x.GetName().Name == SyntheticGame.AssemblyName)]);
        Assert.True(Unsafe.AreSame(ref compiled(), ref bindingInContext.PatchSlot("SharedFunction")));
        Assert.Equal(0x08000300u, new GameSymbols(a.Binding).Address("CB2_Overworld"));
        Assert.Equal("CB2_Overworld", new GameSymbols(a.Binding).Function(0x08000301));
    }

    [Fact]
    public void NamesTheRecompilerMadeUniqueAreRefused()
    {
        var binding = FakeGame.Game.Binding;
        Assert.Equal(SymbolLookup.Ambiguous, binding.FindData("sDup", out _));
        Assert.Equal(SymbolLookup.Ambiguous, binding.FindData("sDup_02010100", out _));
        Assert.Equal(SymbolLookup.Found, binding.FindData("gUnknown_0203CF5C", out uint unknown));
        Assert.Equal(0x0203CF5Cu, unknown);
        Assert.Equal(SymbolLookup.Missing, binding.FindData("gNotInThisBuild", out _));
        Assert.Equal(SymbolLookup.Ambiguous, binding.FindFunction("sFunc"));
        Assert.Equal(SymbolLookup.Ambiguous, binding.FindFunction("sFunc_08000600"));
        Assert.False(binding.TryGetFunctionAddress("sFunc", out _));

        var symbols = new GameSymbols(binding);
        Assert.Contains("more than one", Assert.Throws<ArgumentException>(() => symbols.Address("sDup")).Message);
        Assert.Contains("has no symbol", Assert.Throws<ArgumentException>(() => symbols.Address("gNotInThisBuild")).Message);
        Assert.Equal(FakeGame.Main, symbols.Address("gMain"));
        Assert.Equal("_8bit", GameAssemblyBinding.GeneratedName("8bit"));
        Assert.Equal("CSWTCH_12", GameAssemblyBinding.GeneratedName("CSWTCH.12"));
    }

    [Fact]
    public void TheSdkAssemblyNeverReferencesTheGame()
    {
        using var pe = new PEReader(File.OpenRead(typeof(ExpansionSdk).Assembly.Location));
        var reader = pe.GetMetadataReader();
        var assemblies = reader.AssemblyReferences.Select(h => reader.GetString(reader.GetAssemblyReference(h).Name)).ToList();
        Assert.DoesNotContain("EmeraldExpansion.GameFunctions", assemblies);
        Assert.DoesNotContain(assemblies, name => name.EndsWith("GameFunctions", StringComparison.Ordinal));
        var types = reader.TypeReferences.Select(h => reader.GetTypeReference(h)).Select(t => reader.GetString(t.Namespace) + "." + reader.GetString(t.Name)).ToList();
        Assert.DoesNotContain(types, name => name.StartsWith("RecompiledFuncs.", StringComparison.Ordinal));
        // The SDK builds on ModApi alone: the host's runtime and platform stay behind the plugin context
        Assert.Contains("ADMG101.ModApi", assemblies);
        Assert.DoesNotContain(assemblies, name => name is "LibRecomp" or "AGBModern" or "ADMG101.Modding");
    }

    [Fact]
    public void ThePreparedBuild46AssemblyHasEverySymbolTheSdkUses()
    {
        string dll = Target.PreparedDll;
        if (!File.Exists(dll))
        {
            Assert.Skip($"The prepared build 46 game assembly is not at {dll} (EE_SDK_DLL overrides it). {Target.HowToPrepare}");
        }

        byte[] image = File.ReadAllBytes(dll);
        Assert.Equal(Target.PreparedDllSha256, Convert.ToHexStringLower(SHA256.HashData(image)));

        // Metadata only, as the host's --mods check reads it: the assembly is never loaded or run. Build 46's relocatable tables
        // are Data properties over RecompiledFuncs.Reloc fields, the rest Data constants.
        var metadata = GameAssemblyMetadata.Read(new MemoryStream(image), "build 46");
        var layout = FakeGame.Layout;
        var addresses = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (string name in RequiredSymbols.Data(layout))
        {
            Assert.True(metadata.FindData(name, out uint address) == SymbolLookup.Found, $"Data.{name} is not one unique symbol");
            addresses[name] = address;
        }

        foreach (string name in RequiredSymbols.Functions)
        {
            Assert.True(metadata.FindFunction(name) == SymbolLookup.Found, $"Funcs.{name} and Funcs.Patches.{name}");
        }

        // The addresses are the build 46 ELF's (the repository's symbols.json.gz of that build)
        using var gz = new System.IO.Compression.GZipStream(File.OpenRead(Target.Symbols), System.IO.Compression.CompressionMode.Decompress);
        using var json = JsonDocument.Parse(gz);
        var elf = json.RootElement.GetProperty("symbols").EnumerateArray()
            .Where(s => s.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
            .GroupBy(s => s.GetProperty("name").GetString()!)
            .ToDictionary(g => g.Key, g => g.First().GetProperty("address").GetUInt32());
        foreach (var (name, address) in addresses)
        {
            Assert.Equal((name, elf[name]), (name, address));
        }
    }
}
